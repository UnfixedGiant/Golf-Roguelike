using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Golf Cart's caddie, a walking golf bag. It rides on the back of the cart until the cart's
/// last phase, then hops off and keeps calling in tees:
///   Hop     -> arcs from the cart to a landing spot (can't be hurt in the air)
///   Idle    -> waits out its summon timer
///   Whistle -> the telegraph: it blows its whistle, dust puffs mark where tees will appear
///   Run     -> scurries to a new spot away from the ball, then idles again
/// It never attacks the ball itself: killing it stops the tees. It dies with the cart.
/// </summary>
[RequireComponent(typeof(HealthController))]
public class Caddie : MonoBehaviour
{
    private enum CaddieState { Hop, Idle, Whistle, Run }

    [SerializeField] private float hopTime = 0.6f;
    [SerializeField] private float hopHeight = 1.4f;
    [SerializeField] private float whistleTime = 0.9f;
    [SerializeField] private float spawnTelegraph = 0.45f;
    [SerializeField] private float runSpeed = 2.6f;
    [SerializeField] private float experienceReward = 40f;

    private static readonly RaycastHit2D[] CastHits = new RaycastHit2D[4];
    private static readonly Collider2D[] Overlaps = new Collider2D[4];

    private Rigidbody2D body;
    private Collider2D box;
    private SpriteRenderer sr;
    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private BossArt art;

    private GameObject teePrefab;
    private Sprite[] spawnFrames;
    private Transform enemyParent;
    private RectInt arena;
    private ObstaclePlan obstacles;
    private float teeHealthMultiplier = 1f;
    private float summonEvery;
    private int teesPerSummon;
    private int maxTees;
    private System.Func<Vector2> cartPosition;

    private CaddieState state;
    private float timer;
    private float animTime;
    private Vector2 hopFrom;
    private Vector2 hopTo;
    private Vector2 runTarget;
    private readonly List<Vector2> pendingSpawns = new List<Vector2>();
    private readonly List<HealthController> tees = new List<HealthController>();

    public static Caddie Create(Transform parent, Vector2 from, Vector2 landing, float maxHealth, bool facingLeft,
                                GameObject teePrefab, Sprite[] spawnFrames, float teeHealthMultiplier,
                                RectInt arena, ObstaclePlan obstacles, float summonEvery, int teesPerSummon,
                                int maxTees, System.Func<Vector2> cartPosition)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first (DamageFlash's Awake needs them); Caddie, added last, starts in Init.
        GameObject go = new GameObject("Caddie");
        go.transform.SetParent(parent, false);
        go.transform.position = from;
        go.tag = "Enemy";
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
        {
            go.layer = enemyLayer;
        }

        GameObject spriteGo = new GameObject("Sprite");
        spriteGo.transform.SetParent(go.transform, false);
        SpriteRenderer sr = spriteGo.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Enemy";
        sr.sortingOrder = 2;
        sr.flipX = facingLeft;
        if (art != null && art.flashMaterial != null)
        {
            sr.sharedMaterial = art.flashMaterial;
        }

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.offset = new Vector2(0f, 0.4f);
        box.size = new Vector2(0.55f, 0.7f);
        box.enabled = false; // in the air

        HealthController health = go.AddComponent<HealthController>();
        if (health.OnDeath == null) health.OnDeath = new UnityEngine.Events.UnityEvent();
        if (health.OnDamaged == null) health.OnDamaged = new UnityEngine.Events.UnityEvent();
        health.IncreaseMaximumHealth(maxHealth);
        InvinController invincibility = go.AddComponent<InvinController>();
        health.OnDamaged.AddListener(() => invincibility.StartInvin(0.35f));
        go.AddComponent<DamageFlash>();

        Caddie caddie = go.AddComponent<Caddie>();
        caddie.art = art;
        caddie.body = body;
        caddie.box = box;
        caddie.sr = sr;
        caddie.health = health;
        caddie.teePrefab = teePrefab;
        caddie.spawnFrames = spawnFrames;
        caddie.enemyParent = parent;
        caddie.teeHealthMultiplier = teeHealthMultiplier;
        caddie.arena = arena;
        caddie.obstacles = obstacles;
        caddie.summonEvery = summonEvery;
        caddie.teesPerSummon = teesPerSummon;
        caddie.maxTees = maxTees;
        caddie.cartPosition = cartPosition;
        caddie.hopFrom = from;
        caddie.hopTo = landing;
        caddie.state = CaddieState.Hop;
        caddie.timer = caddie.hopTime;
        caddie.Init();
        return caddie;
    }

    private bool ready;

    private void Init()
    {
        ready = true;
        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        GetComponent<HealthController>().OnDeath.AddListener(HandleDeath);
        // Nothing hurts it mid-hop.
        GetComponent<HealthController>().DamageFilters.Add(damage => state == CaddieState.Hop ? 0f : damage);
    }

    /// <summary>The cart is wrecked: the caddie and every tee it called in go down with it.</summary>
    public void Wipe()
    {
        foreach (HealthController tee in tees)
        {
            if (tee != null && !tee.IsDead && tee.gameObject.activeInHierarchy)
            {
                SpriteFx.Spawn(spawnFrames, tee.transform.position, 12f, "Enemy", 5);
                tee.gameObject.SetActive(false);
            }
        }

        tees.Clear();
        if (!health.IsDead && gameObject.activeInHierarchy)
        {
            SpriteFx.Spawn(art != null ? art.Frames("Caddie_Death") : null, transform.position, 6f, "Enemy", 2, sr.flipX);
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!ready || health.IsDead)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        float dt = Time.deltaTime * speed;
        animTime += dt;

        switch (state)
        {
            case CaddieState.Hop:
            {
                timer -= Time.deltaTime; // a frozen caddie still lands
                float t = 1f - Mathf.Clamp01(timer / hopTime);
                transform.position = Vector2.Lerp(hopFrom, hopTo, t);
                sr.transform.localPosition = new Vector3(0f, Mathf.Sin(t * Mathf.PI) * hopHeight, 0f);
                Show("Caddie_Hop", 1f);
                if (timer <= 0f)
                {
                    sr.transform.localPosition = Vector3.zero;
                    body.position = hopTo;
                    box.enabled = true;
                    SpriteFx.Spawn(art != null ? art.Frames("Dust-Sheet_") : null, hopTo, 16f, "Enemy", 0);
                    state = CaddieState.Idle;
                    timer = summonEvery * 0.4f;
                }

                break;
            }

            case CaddieState.Idle:
                FaceBall();
                Show("Caddie_Idle", 3f);
                timer -= dt;
                if (timer <= 0f && speed > 0f)
                {
                    if (AliveTees() < maxTees)
                    {
                        BeginWhistle();
                    }
                    else
                    {
                        timer = 1f;
                    }
                }

                break;

            case CaddieState.Whistle:
                FaceBall();
                Show("Caddie_Whistle", 8f);
                timer -= dt;
                if (timer <= spawnTelegraph && pendingSpawns.Count == 0)
                {
                    PlanSpawns();
                }

                if (timer <= 0f)
                {
                    SpawnTees();
                    BeginRun();
                }

                break;

            case CaddieState.Run:
                Show("Caddie_Run", 10f);
                timer -= dt;
                if (speed <= 0f)
                {
                    break;
                }

                Vector2 to = runTarget - body.position;
                if (to.sqrMagnitude < 0.04f || timer <= 0f || !Step(to.normalized, runSpeed * dt))
                {
                    state = CaddieState.Idle;
                    timer = summonEvery;
                }
                else if (Mathf.Abs(to.x) > 0.05f)
                {
                    sr.flipX = to.x < 0f;
                }

                break;
        }
    }

    private int AliveTees()
    {
        tees.RemoveAll(t => t == null || t.IsDead || !t.gameObject.activeInHierarchy);
        return tees.Count;
    }

    private void BeginWhistle()
    {
        state = CaddieState.Whistle;
        timer = whistleTime;
        pendingSpawns.Clear();
    }

    private void PlanSpawns()
    {
        int count = Mathf.Min(teesPerSummon, maxTees - AliveTees());
        for (int i = 0; i < count; i++)
        {
            if (TryPickSpot(3f, out Vector2 spot))
            {
                pendingSpawns.Add(spot);
                SpriteFx.Spawn(spawnFrames, spot, 12f, "Enemy", 5);
            }
        }
    }

    private void SpawnTees()
    {
        foreach (Vector2 spot in pendingSpawns)
        {
            if (teePrefab == null)
            {
                break;
            }

            Vector2 d = ball != null ? ball.Body.position - spot : Vector2.down;
            Quaternion facing = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
            GameObject tee = Instantiate(teePrefab, spot, facing, enemyParent);
            tee.SetActive(true);
            HealthController teeHealth = tee.GetComponent<HealthController>();
            if (teeHealth != null)
            {
                if (teeHealthMultiplier > 1f)
                {
                    teeHealth.IncreaseMaximumHealth(teeHealth.MaximumHealth * (teeHealthMultiplier - 1f));
                }

                tees.Add(teeHealth);
            }
        }

        pendingSpawns.Clear();
    }

    private void BeginRun()
    {
        state = CaddieState.Run;
        timer = 2.5f;
        runTarget = TryPickSpot(4f, out Vector2 spot) ? spot : body.position;
    }

    /// <summary>A free floor spot in the arena, away from the ball, the cart and other planned spawns.</summary>
    private bool TryPickSpot(float awayFromBall, out Vector2 spot)
    {
        ContactFilter2D walls = WallFilter();
        Vector2 ballPos = ball != null ? ball.Body.position : arena.center;
        Vector2 cart = cartPosition != null ? cartPosition() : arena.center;

        for (int attempt = 0; attempt < 40; attempt++)
        {
            float relax = attempt < 25 ? 1f : 0.5f;
            Vector2Int cell = new Vector2Int(Random.Range(arena.xMin + 1, arena.xMax - 1),
                                             Random.Range(arena.yMin + 1, arena.yMax - 1));
            Vector2 p = LevelLayout.CellCenter(cell);
            if ((obstacles != null && obstacles.IsNoSpawn(cell))
                || Vector2.Distance(p, ballPos) < awayFromBall * relax
                || Vector2.Distance(p, cart) < 2f * relax
                || Physics2D.OverlapCircle(p, 0.4f, walls, Overlaps) > 0)
            {
                continue;
            }

            bool crowded = false;
            foreach (Vector2 other in pendingSpawns)
            {
                if (Vector2.Distance(p, other) < 1.5f)
                {
                    crowded = true;
                    break;
                }
            }

            if (!crowded)
            {
                spot = p;
                return true;
            }
        }

        spot = default;
        return false;
    }

    private bool Step(Vector2 direction, float distance)
    {
        int count = body.Cast(direction, WallFilter(), CastHits, distance + 0.02f);
        for (int i = 0; i < count; i++)
        {
            if (CastHits[i].distance < distance + 0.02f)
            {
                return false;
            }
        }

        body.MovePosition(body.position + direction * distance);
        return true;
    }

    private void FaceBall()
    {
        if (ball != null)
        {
            float dx = ball.Body.position.x - body.position.x;
            if (Mathf.Abs(dx) > 0.2f)
            {
                sr.flipX = dx < 0f;
            }
        }
    }

    private void Show(string prefix, float fps)
    {
        Sprite[] frames = art != null ? art.Frames(prefix) : null;
        if (frames != null)
        {
            sr.sprite = frames[Mathf.FloorToInt(animTime * fps) % frames.Length];
        }
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(art != null ? art.Frames("Caddie_Death") : null, transform.position, 6f, "Enemy", 2, sr.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.15f);
        gameObject.SetActive(false);
    }

    private static ContactFilter2D WallFilter()
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Wall"));
        return filter;
    }
}
