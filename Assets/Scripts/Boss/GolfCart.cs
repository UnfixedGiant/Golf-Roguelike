using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The Golf Cart boss (holes 9 and 18; built by BossRoom). Three phases by HP:
///   1. Laps    -> drives a loop round the arena dropping golf-ball mines (CartMine); every few
///                 seconds it swerves to chase the ball for a moment
///   2. Rams    -> (below 2/3 HP) between laps it stops, revs (a red lane shows where it will go),
///                 then charges until it hits a wall, which leaves it stunned (dizzy stars)
///   3. Caddie  -> (below 1/3 HP) the caddie riding on the back hops off and calls in tees
///                 (Caddie) while the cart keeps ramming, faster
/// The hard version (hole 18) has more HP, drives faster, revs and recovers quicker, drops more
/// mines, and rams from the start.
/// Any fast ball hit hurts it, like every other enemy. Touching it hurts the ball, and a ram
/// always does (it's the telegraphed attack), even when the ball is fast.
/// Winter blessings only slow it down: bosses can't be frozen solid.
/// </summary>
[RequireComponent(typeof(HealthController))]
public class GolfCart : MonoBehaviour
{
    private enum Mode { Intro, Drive, Chase, Rev, Ram, Stunned, Recover, Transition, Dying, Dead }
    private enum View { Side, Up, Down }

    public const string DisplayName = "THE GOLF CART";

    [Header("Driving")]
    [SerializeField] private float driveSpeed = 3.4f;
    [Tooltip("How fast the heading turns towards the next corner (degrees/s).")]
    [SerializeField] private float turnRate = 320f;
    [Tooltip("The lap runs this far in from the arena walls.")]
    [SerializeField] private float lapInset = 2.6f;
    [SerializeField] private float introTime = 1.1f;

    [Header("Chase (phase 1)")]
    [SerializeField] private Vector2 chaseEvery = new Vector2(4.5f, 6.5f);
    [SerializeField] private float chaseTime = 1.4f;
    [SerializeField] private float chaseSpeed = 4.6f;

    [Header("Mines")]
    [SerializeField] private float mineInterval = 1.5f;
    [SerializeField] private int maxMines = 5;
    [SerializeField] private float mineArmTime = 0.7f;
    [SerializeField] private float mineFuse = 0.45f;
    [SerializeField] private float mineTriggerRadius = 0.9f;
    [SerializeField] private float mineBlastRadius = 1.3f;
    [SerializeField] private float mineDamage = 14f;
    [Tooltip("The ball rolling this close to an armed mine sets it off at once (no fuse).")]
    [SerializeField] private float mineContactRadius = 0.5f;
    [SerializeField] private float mineLife = 10f;

    [Header("Ram (phase 2+)")]
    [Tooltip("Time on laps between rams (random in this range).")]
    [SerializeField] private Vector2 lapsBetweenRams = new Vector2(2.2f, 3.4f);
    [SerializeField] private float revTime = 0.95f;
    [Tooltip("The aim stops tracking the ball for this last part of the rev.")]
    [SerializeField] private float aimLockTime = 0.3f;
    [SerializeField] private float ramSpeed = 12f;
    [SerializeField] private float ramDamage = 22f;
    [SerializeField] private float ramKnockback = 10f;
    [SerializeField] private float stunTime = 1.7f;
    [SerializeField] private float recoverTime = 0.35f;
    [SerializeField] private float recoverSpeed = 3f;

    [Header("Contact")]
    [SerializeField] private float contactDamage = 10f;
    [SerializeField] private float contactKnockback = 6f;
    [SerializeField] private float contactCooldown = 0.6f;
    [Tooltip("How far outside the cart's box the ball's centre still counts as touching it (about the ball's radius).")]
    [SerializeField] private float contactReach = 0.3f;

    [Header("Phases")]
    [SerializeField, Range(0f, 1f)] private float phase2At = 2f / 3f;
    [SerializeField, Range(0f, 1f)] private float phase3At = 1f / 3f;
    [Tooltip("Pause (and can't be hurt) while it changes phase.")]
    [SerializeField] private float transitionTime = 1.1f;
    [Tooltip("Phase 3 is this much faster again.")]
    [SerializeField] private float phase3SpeedUp = 1.15f;
    [Tooltip("Winter blessings slow it to no less than this (bosses can't be frozen solid).")]
    [SerializeField] private float minStatusSpeed = 0.35f;

    [Header("Caddie (phase 3)")]
    [SerializeField] private float caddieHealth = 60f;
    [SerializeField] private float summonEvery = 6f;
    [SerializeField] private int teesPerSummon = 2;
    [SerializeField] private int maxTees = 3;

    [Header("Reward")]
    [SerializeField] private float experienceReward = 150f;

    private static readonly RaycastHit2D[] CastHits = new RaycastHit2D[8];
    private static readonly Collider2D[] Overlaps = new Collider2D[4];
    private static ContactFilter2D wallFilter;
    private static bool wallFilterReady;

    /// <summary>Raised when it enters phase 2 or 3.</summary>
    public event Action<int> OnPhaseChanged;
    /// <summary>Raised once the wreck has stopped exploding.</summary>
    public event Action OnDefeated;

    public HealthController Health { get; private set; }
    public int Phase { get; private set; } = 1;
    public bool Hard { get; private set; }
    public bool IsDefeated => mode == Mode.Dead;
    public Vector2 Position => body != null ? body.position : (Vector2)transform.position;

    private BossArt art;
    private Rigidbody2D body;
    private BoxCollider2D box;
    private SpriteRenderer sr;
    private SpriteRenderer rider;
    private SpriteRenderer lane;
    private SpriteRenderer stars;
    private DamageFlash flash;
    private Ball ball;
    private ExperienceController experience;

    private RectInt arena;
    private ObstaclePlan obstacles;
    private Transform propRoot;
    private GameObject teePrefab;
    private Sprite[] spawnFrames;
    private float teeHealthMultiplier = 1f;
    private Caddie caddie;

    private Mode mode = Mode.Intro;
    private View view = View.Side;
    private int facing = 1;
    private float timer;
    private float animTime;
    private float mineTimer;
    private float chaseTimer;
    private float lapTimer;
    private float contactReadyAt;
    private float noBallDamageUntil;
    private int pendingPhase;
    private Vector2 heading = Vector2.left;
    private Vector2 moveDir = Vector2.left;
    private Vector2 aim = Vector2.left;
    private Vector2[] lap;
    private int lapIndex;
    private int lapStep = 1;

    /// <summary>
    /// Build the cart at <paramref name="position"/> inside <paramref name="arenaRect"/>. The hard
    /// version (hole 18) is faster, rams from the start and has its caddie hop off sooner.
    /// </summary>
    public static GolfCart Create(Transform parent, Vector2 position, RectInt arenaRect, bool hard, float maxHealth,
                                  GameObject teePrefab, Sprite[] spawnFrames, float teeHealthMultiplier,
                                  ObstaclePlan obstacles)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first: DamageFlash's Awake needs the health and renderers in place,
        // and GolfCart (added last) starts in Init once its fields are set.
        GameObject go = new GameObject(hard ? "Golf Cart (hard)" : "Golf Cart");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.tag = "Enemy";
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
        {
            go.layer = enemyLayer;
        }

        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer rider = NewRenderer("Caddie (riding)", sr.transform, "Enemy", 2, flashMaterial);
        SpriteRenderer lane = NewRenderer("Ram Lane", go.transform, "Ground", 7, null);
        lane.sprite = art != null ? art.Find("CartLane") : null;
        lane.enabled = false;
        SpriteRenderer stars = NewRenderer("Dizzy Stars", go.transform, "Ability", 1, null);
        stars.transform.localPosition = new Vector3(0f, 2.25f, 0f);
        stars.transform.localScale = Vector3.one * 1.75f;
        stars.enabled = false;

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.8f, 1.05f);

        HealthController health = go.AddComponent<HealthController>();
        if (health.OnDeath == null) health.OnDeath = new UnityEngine.Events.UnityEvent();
        if (health.OnDamaged == null) health.OnDamaged = new UnityEngine.Events.UnityEvent();
        health.IncreaseMaximumHealth(maxHealth);
        go.AddComponent<InvinController>();
        DamageFlash flash = go.AddComponent<DamageFlash>();

        GolfCart cart = go.AddComponent<GolfCart>();
        cart.art = art;
        cart.Hard = hard;
        cart.arena = arenaRect;
        cart.obstacles = obstacles;
        cart.propRoot = parent;
        cart.teePrefab = teePrefab;
        cart.spawnFrames = spawnFrames;
        cart.teeHealthMultiplier = teeHealthMultiplier;
        cart.sr = sr;
        cart.rider = rider;
        cart.lane = lane;
        cart.stars = stars;
        cart.body = body;
        cart.box = box;
        cart.flash = flash;
        if (hard)
        {
            cart.ApplyHardMode();
        }

        cart.Init();
        return cart;
    }

    private static SpriteRenderer NewRenderer(string name, Transform parent, string layer, int order, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = layer;
        renderer.sortingOrder = order;
        if (material != null)
        {
            renderer.sharedMaterial = material;
        }

        return renderer;
    }

    private void ApplyHardMode()
    {
        driveSpeed *= 1.15f;
        chaseSpeed *= 1.15f;
        ramSpeed *= 1.15f;
        revTime *= 0.8f;
        stunTime *= 0.8f;
        mineInterval *= 0.8f;
        maxMines = 7;
        ramDamage = 24f;
        contactDamage = 11f;
        mineDamage = 15f;
        caddieHealth = 90f;
        maxTees = 4;
        summonEvery = 5f;
        experienceReward = 220f;
    }

    private bool ready;

    private void Init()
    {
        ready = true;
        Health = GetComponent<HealthController>();
        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();

        Health.OnDamaged.AddListener(HandleDamaged);
        Health.OnDeath.AddListener(HandleDeath);
        InvinController invincibility = GetComponent<InvinController>();
        Health.OnDamaged.AddListener(() => invincibility.StartInvin(0.3f));
        // Can't be hurt while changing phase, or by the ball it has just knocked away (the knock is
        // fast enough to count as a hit while the ball is still touching it).
        Health.DamageFilters.Add(damage =>
            mode == Mode.Transition || mode == Mode.Intro || Time.time < noBallDamageUntil ? 0f : damage);

        if (!wallFilterReady)
        {
            wallFilter = new ContactFilter2D { useTriggers = false };
            wallFilter.SetLayerMask(LayerMask.GetMask("Wall"));
            wallFilterReady = true;
        }

        BuildLap();
        heading = ball != null && ball.Body.position.x < body.position.x ? Vector2.left : Vector2.right;
        moveDir = heading;
        facing = heading.x < 0f ? -1 : 1;
        mode = Mode.Intro;
        timer = introTime;
        mineTimer = mineInterval;
        chaseTimer = UnityEngine.Random.Range(chaseEvery.x, chaseEvery.y);
        lapTimer = RandomLapTime() * 1.5f;
        Animate();
    }

    private void BuildLap()
    {
        float x0 = arena.xMin + lapInset, x1 = arena.xMax - lapInset;
        float y0 = arena.yMin + lapInset, y1 = arena.yMax - lapInset;
        lap = new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
        lapStep = UnityEngine.Random.value < 0.5f ? 1 : -1;
        lapIndex = NearestCorner();
    }

    private int NearestCorner()
    {
        int best = 0;
        for (int i = 1; i < lap.Length; i++)
        {
            if ((lap[i] - body.position).sqrMagnitude < (lap[best] - body.position).sqrMagnitude)
            {
                best = i;
            }
        }

        return best;
    }

    // ------------------------------------------------------------------ behaviour

    private float StatusSpeed => Mathf.Max(minStatusSpeed, EnemyStatus.SpeedOf(this));
    private float PhaseSpeed => Phase >= 3 ? phase3SpeedUp : 1f;
    private bool Rams => Phase >= 2 || Hard;

    private void FixedUpdate()
    {
        if (!ready || mode == Mode.Dying || mode == Mode.Dead)
        {
            return;
        }

        float dt = Time.fixedDeltaTime * StatusSpeed;
        timer -= dt;

        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    mode = Mode.Drive;
                }

                break;

            case Mode.Drive:
                DriveLap(dt);
                DropMines(dt);
                if (Rams)
                {
                    lapTimer -= dt;
                    if (lapTimer <= 0f && BallInPlay())
                    {
                        BeginRev();
                    }
                }
                else
                {
                    chaseTimer -= dt;
                    if (chaseTimer <= 0f && BallInPlay())
                    {
                        mode = Mode.Chase;
                        timer = chaseTime;
                    }
                }

                break;

            case Mode.Chase:
            {
                Vector2 toBall = BallPosition - body.position;
                Steer(toBall, dt);
                bool moved = Move(heading, chaseSpeed * PhaseSpeed * dt);
                if (!moved || timer <= 0f || toBall.sqrMagnitude < 0.25f)
                {
                    ResumeLaps();
                }

                break;
            }

            case Mode.Rev:
                if (timer > aimLockTime)
                {
                    Vector2 toBall = BallPosition - body.position;
                    if (toBall.sqrMagnitude > 0.01f)
                    {
                        aim = toBall.normalized;
                    }
                }

                moveDir = aim;
                UpdateLane();
                if (timer <= 0f)
                {
                    mode = Mode.Ram;
                    timer = 3f; // safety: a ram always ends
                    lane.enabled = false;
                    GameFeel.Shake(0.15f);
                }

                break;

            case Mode.Ram:
                if (!Move(aim, ramSpeed * PhaseSpeed * dt) || timer <= 0f)
                {
                    Crash();
                }

                break;

            case Mode.Stunned:
                if (timer <= 0f)
                {
                    stars.enabled = false;
                    mode = Mode.Recover;
                    timer = recoverTime;
                }

                break;

            case Mode.Recover:
                // Back off the wall a little (the view keeps facing the wall it hit).
                Move(-aim, recoverSpeed * dt, false);
                if (timer <= 0f)
                {
                    ResumeLaps();
                }

                break;

            case Mode.Transition:
                if (timer <= 0f)
                {
                    FinishTransition();
                }

                break;
        }

        CheckBallContact();
    }

    private void Update()
    {
        if (!ready || mode == Mode.Dead)
        {
            return;
        }

        animTime += Time.deltaTime * StatusSpeed;
        if (lane.enabled)
        {
            // Pulse the warning, brighter once the aim has locked.
            float locked = timer <= aimLockTime ? 1f : 0.75f;
            lane.color = new Color(1f, 1f, 1f, locked * (0.85f + 0.15f * Mathf.Sin(animTime * 30f)));
        }

        if (stars.enabled)
        {
            Sprite[] frames = Frames("Stars");
            if (frames != null)
            {
                stars.sprite = frames[Mathf.FloorToInt(animTime * 10f) % frames.Length];
            }
        }

        Animate();
    }

    private bool BallInPlay()
    {
        return ball != null && !ball.IsFrozen && ball.isActiveAndEnabled;
    }

    private Vector2 BallPosition => ball != null ? ball.Body.position : arena.center;

    private void DriveLap(float dt)
    {
        Vector2 target = lap[lapIndex];
        Vector2 to = target - body.position;
        if (to.sqrMagnitude < 0.36f)
        {
            lapIndex = (lapIndex + lapStep + lap.Length) % lap.Length;
            to = lap[lapIndex] - body.position;
        }

        Steer(to, dt);
        if (!Move(heading, driveSpeed * PhaseSpeed * dt))
        {
            // Something in the way (a gate, or it got pushed off its line): head for the next corner.
            lapIndex = (lapIndex + lapStep + lap.Length) % lap.Length;
            heading = (lap[lapIndex] - body.position).normalized;
        }
    }

    private void ResumeLaps()
    {
        mode = Mode.Drive;
        lapIndex = NearestCorner();
        if (UnityEngine.Random.value < 0.3f)
        {
            lapStep = -lapStep;
        }

        chaseTimer = UnityEngine.Random.Range(chaseEvery.x, chaseEvery.y);
        lapTimer = RandomLapTime();
    }

    private float RandomLapTime()
    {
        float t = UnityEngine.Random.Range(lapsBetweenRams.x, lapsBetweenRams.y);
        return Phase < 2 ? t * 1.6f : t; // the hard cart's phase-1 rams come less often
    }

    private void Steer(Vector2 desired, float dt)
    {
        if (desired.sqrMagnitude < 0.0001f)
        {
            return;
        }

        heading = Vector3.RotateTowards(heading, desired.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
        heading = heading.sqrMagnitude > 0.0001f ? heading.normalized : desired.normalized;
    }

    /// <summary>
    /// Sweep the cart's box <paramref name="distance"/> along <paramref name="direction"/>, stopping
    /// short of walls, gates and props. Returns false if it was blocked.
    /// </summary>
    private bool Move(Vector2 direction, float distance, bool turnView = true)
    {
        if (direction.sqrMagnitude < 0.0001f || distance <= 0f)
        {
            return true;
        }

        direction.Normalize();
        const float skin = 0.03f;
        float allowed = distance;
        int count = body.Cast(direction, wallFilter, CastHits, distance + skin);
        for (int i = 0; i < count; i++)
        {
            allowed = Mathf.Min(allowed, CastHits[i].distance - skin);
        }

        allowed = Mathf.Max(0f, allowed);
        body.MovePosition(body.position + direction * allowed);
        if (turnView)
        {
            moveDir = direction;
        }

        return allowed >= distance - 0.001f;
    }

    private void DropMines(float dt)
    {
        mineTimer -= dt;
        if (mineTimer > 0f)
        {
            return;
        }

        mineTimer = mineInterval;
        if (CartMine.Count >= maxMines)
        {
            return;
        }

        Vector2 spot = body.position - heading * 1.15f;
        if (Physics2D.OverlapCircle(spot, 0.25f, wallFilter, Overlaps) > 0
            || (ball != null && (ball.Body.position - spot).sqrMagnitude < 1.5f))
        {
            return;
        }

        CartMine.Drop(propRoot, spot, new CartMine.Settings
        {
            ArmTime = mineArmTime,
            Fuse = mineFuse,
            TriggerRadius = mineTriggerRadius,
            BlastRadius = mineBlastRadius,
            Damage = mineDamage,
            Knockback = 6f,
            Life = mineLife,
            ContactRadius = mineContactRadius,
        }, ball);
    }

    private void BeginRev()
    {
        mode = Mode.Rev;
        timer = revTime * (Phase >= 3 ? 0.85f : 1f);
        Vector2 toBall = BallPosition - body.position;
        aim = toBall.sqrMagnitude > 0.01f ? toBall.normalized : heading;
        lane.enabled = true;
        UpdateLane();
    }

    /// <summary>The red lane from the cart to the wall it will hit, as wide as the cart.</summary>
    private void UpdateLane()
    {
        float length = 30f;
        int count = body.Cast(aim, wallFilter, CastHits, length);
        for (int i = 0; i < count; i++)
        {
            length = Mathf.Min(length, CastHits[i].distance);
        }

        float width = Mathf.Abs(aim.x) * box.size.y + Mathf.Abs(aim.y) * box.size.x;
        Vector2 extent = box.size * 0.5f;
        float halfDepth = Mathf.Abs(aim.x) * extent.x + Mathf.Abs(aim.y) * extent.y;
        Transform t = lane.transform;
        t.position = body.position + aim * halfDepth;
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
        t.localScale = new Vector3(Mathf.Max(0f, length) * 16f, width, 1f);
    }

    private void Crash()
    {
        mode = Mode.Stunned;
        timer = stunTime;
        stars.enabled = true;
        GameFeel.Shake(0.45f);
        GameFeel.HitStop(0.05f);
        Vector2 front = body.position + aim * 1.1f;
        SpriteFx.Spawn(Frames("Dust-Sheet_"), front, 16f, "Enemy", 3);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), front + new Vector2(aim.y, -aim.x) * 0.5f, 14f, "Enemy", 3);
    }

    // ------------------------------------------------------------------ damage and phases

    /// <summary>
    /// The Enemy and Player layers don't collide (the ball rolls through enemies and hurts them with
    /// its trigger), so the cart never gets collision callbacks from the ball. Instead, every physics
    /// step, test the ball's centre against the cart's box grown by about the ball's radius. While
    /// ramming, the box is also stretched over this step's travel so a fast ram can't skip the ball.
    /// </summary>
    private void CheckBallContact()
    {
        if (!BallInPlay() || Time.time < contactReadyAt)
        {
            return;
        }

        Vector2 centre = body.position + box.offset;
        Vector2 half = box.size * 0.5f + Vector2.one * contactReach;
        Vector2 local = ball.Body.position - centre;
        if (mode == Mode.Ram)
        {
            // Sweep: the ball may be up to one step ahead along the lane.
            float step = ramSpeed * PhaseSpeed * StatusSpeed * Time.fixedDeltaTime;
            float along = Vector2.Dot(local, aim);
            local -= aim * Mathf.Clamp(along, 0f, step);
        }

        if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y)
        {
            TouchBall(ball);
        }
    }

    private void TouchBall(Ball hit)
    {
        if (mode == Mode.Intro || mode == Mode.Stunned || mode == Mode.Transition || mode == Mode.Dying
            || mode == Mode.Dead || Time.time < contactReadyAt)
        {
            return;
        }

        if (EnemyStatus.IsFrozenNow(this))
        {
            return;
        }

        if (hit == null || hit.IsFrozen)
        {
            return;
        }

        // A ram always hurts (it's the telegraphed attack), head-on or not. Otherwise the ball only
        // escapes the bump by hitting the cart fast enough to bowl through.
        bool ramming = mode == Mode.Ram;
        PlayerDamage attacker = hit.GetComponentInChildren<PlayerDamage>();
        if (!ramming && attacker != null && attacker.Overpowers(Health))
        {
            return;
        }

        contactReadyAt = Time.time + contactCooldown;
        noBallDamageUntil = Time.time + 0.3f;

        Vector2 away = hit.Body.position - body.position;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : -heading;
        if (ramming && Vector2.Dot(away, aim) > 0.5f)
        {
            // Hit head-on: knock the ball off to the side of the lane, or it just gets run over again.
            Vector2 side = new Vector2(-aim.y, aim.x);
            float sign = Vector2.Dot(away, side);
            if (Mathf.Abs(sign) < 0.05f)
            {
                sign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
            }

            away = (aim + side * Mathf.Sign(sign) * 1.6f).normalized;
        }

        hit.Body.velocity = away * (ramming ? ramKnockback : contactKnockback);
        HealthController ballHealth = hit.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(ramming ? ramDamage : contactDamage))
        {
            GameFeel.HitStop(ramming ? 0.07f : 0.04f);
        }

        GameFeel.Shake(ramming ? 0.4f : 0.2f);
    }

    private void HandleDamaged()
    {
        float left = Health.RemainingHealthPercentage;
        int target = left <= phase3At ? 3 : (left <= phase2At ? 2 : 1);
        if (target > Phase && mode != Mode.Transition)
        {
            BeginTransition(target);
        }
    }

    private void BeginTransition(int phase)
    {
        pendingPhase = phase;
        mode = Mode.Transition;
        timer = transitionTime;
        lane.enabled = false;
        stars.enabled = false;
        GameFeel.Shake(0.35f);
        flash.Flash();
    }

    private void FinishTransition()
    {
        bool caddieHops = pendingPhase >= 3 && Phase < 3;
        Phase = pendingPhase;
        if (caddieHops)
        {
            ReleaseCaddie();
        }

        OnPhaseChanged?.Invoke(Phase);
        ResumeLaps();
        lapTimer = 0.6f; // straight into its first ram of the new phase
    }

    private void ReleaseCaddie()
    {
        rider.enabled = false;
        Vector2 from = rider.transform.position;
        Vector2 landing = from + (from - body.position).normalized * 1.5f;
        landing.x = Mathf.Clamp(landing.x, arena.xMin + 1.5f, arena.xMax - 1.5f);
        landing.y = Mathf.Clamp(landing.y, arena.yMin + 1.5f, arena.yMax - 1.5f);
        caddie = Caddie.Create(propRoot, from, landing, caddieHealth, facing < 0, teePrefab, spawnFrames,
                               teeHealthMultiplier, arena, obstacles, summonEvery, teesPerSummon, maxTees,
                               () => Position);
    }

    private void HandleDeath()
    {
        mode = Mode.Dying;
        lane.enabled = false;
        stars.enabled = false;
        if (caddie != null)
        {
            caddie.Wipe();
        }

        CartMine.DefuseAll(Frames("Dust-Sheet_"));
        StartCoroutine(Explode());
    }

    private IEnumerator Explode()
    {
        // A string of small blasts over the bodywork, then one big one.
        Sprite[] boom = Frames("Boom");
        for (int i = 0; i < 7; i++)
        {
            Vector2 at = body.position + new Vector2(UnityEngine.Random.Range(-1.1f, 1.1f), UnityEngine.Random.Range(0f, 1.6f));
            AbilityUtil.SpawnSized(boom, at, 1.2f, 18f);
            sr.transform.localPosition = new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), 0f, 0f);
            flash.Flash();
            GameFeel.Shake(0.15f);
            yield return new WaitForSeconds(0.18f);
        }

        sr.transform.localPosition = Vector3.zero;
        AbilityUtil.SpawnSized(boom, body.position + Vector2.up * 0.6f, 4f, 14f);
        GameFeel.Shake(0.7f);
        GameFeel.HitStop(0.12f);

        // Leave the wreck behind as scenery the ball rolls over (it might be sitting on the cup).
        mode = Mode.Dead;
        box.enabled = false;
        gameObject.tag = "Untagged";
        rider.enabled = false;
        sr.sprite = art != null ? art.Find("Cart_Wreck0") : null;
        sr.flipX = facing < 0;
        sr.sortingLayerName = ObstacleUtil.SortingLayer;
        sr.sortingOrder = ObstacleUtil.SortingOrder - 2;

        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        OnDefeated?.Invoke();
    }

    // ------------------------------------------------------------------ visuals

    private void Animate()
    {
        if (mode == Mode.Dead)
        {
            return;
        }

        UpdateView();

        string pose;
        float fps;
        switch (mode)
        {
            case Mode.Intro:
            case Mode.Rev:
            case Mode.Transition:
                pose = "Rev";
                fps = 16f;
                break;
            case Mode.Stunned:
            case Mode.Dying:
                pose = "Stun";
                fps = 6f;
                break;
            case Mode.Ram:
                pose = "Drive";
                fps = 18f;
                break;
            default:
                pose = "Drive";
                fps = 9f;
                break;
        }

        Sprite[] frames = Frames("Cart_" + view + pose);
        if (frames != null)
        {
            sr.sprite = frames[Mathf.FloorToInt(animTime * fps) % frames.Length];
        }

        sr.flipX = view == View.Side && facing < 0;

        if (rider.enabled)
        {
            Sprite[] riding = Frames("Caddie_Idle");
            if (riding != null)
            {
                rider.sprite = riding[Mathf.FloorToInt(animTime * 3f) % riding.Length];
            }

            // Stands on the back step: beside the bag (side), in front of it (back), behind the cart (front).
            switch (view)
            {
                case View.Side:
                    rider.transform.localPosition = new Vector3(-0.78f * facing, 0.5f, 0f);
                    rider.sortingOrder = 2;
                    rider.flipX = facing < 0;
                    break;
                case View.Up:
                    rider.transform.localPosition = new Vector3(0.62f, -0.05f, 0f);
                    rider.sortingOrder = 2;
                    break;
                default:
                    rider.transform.localPosition = new Vector3(-0.62f, 1.25f, 0f);
                    rider.sortingOrder = 0;
                    break;
            }
        }
    }

    /// <summary>Side, back or front view from the way it's going, with a little hysteresis so it doesn't flicker.</summary>
    private void UpdateView()
    {
        Vector2 d = moveDir;
        float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y);
        if (view == View.Side ? ay > ax * 1.3f : ax > ay * 1.3f)
        {
            view = ay > ax ? (d.y > 0f ? View.Up : View.Down) : View.Side;
        }
        else if (view != View.Side && ay > ax)
        {
            view = d.y > 0f ? View.Up : View.Down;
        }

        if (ax > 0.2f)
        {
            facing = d.x < 0f ? -1 : 1;
        }
    }

    private Sprite[] Frames(string prefix)
    {
        return art != null ? art.Frames(prefix) : null;
    }
}
