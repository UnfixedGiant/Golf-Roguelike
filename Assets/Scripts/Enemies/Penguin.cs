using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Penguin (Glacier, holes 2+): waddles after the ball until it has a clear lane, then drops onto its belly and
/// slides in straight lines, bouncing off walls like a ball. Dots show the whole path before it goes, and it keeps
/// to it. It only hurts the ball while sliding, once per slide. After its last bounce it stands up dizzy (stars):
/// the moment to hit it. It passes through other enemies, and like any charge it doesn't look out for water.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D))]
public class Penguin : MonoBehaviour
{
    private enum PenguinState { Waddling, WindingUp, Sliding, Dizzy }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] waddleFrames;
    [SerializeField] private Sprite[] windupFrames;
    [Tooltip("Seen from above, so it can be turned any way.")]
    [SerializeField] private Sprite[] slideFrames;
    [SerializeField] private Sprite[] dizzyFrames;
    [SerializeField] private Sprite[] deathFrames;
    [Tooltip("Snow kicked up at each bounce.")]
    [SerializeField] private Sprite[] dustFrames;

    [Header("Waddle")]
    [SerializeField] private float waddleSpeed = 1.2f;
    [Tooltip("Seconds of waddling between slides (random in this range).")]
    [SerializeField] private Vector2 waddleTime = new Vector2(1.2f, 1.8f);

    [Header("Slide")]
    [Tooltip("The EnemyDamage trigger: only on while sliding, until it hits.")]
    [SerializeField] private Collider2D damageTrigger;
    [SerializeField] private float windupTime = 0.7f;
    [SerializeField] private float slideSpeed = 8f;
    [SerializeField] private int bounces = 3;
    [Tooltip("The longest a slide gets, in tiles.")]
    [SerializeField] private float slideDistance = 24f;
    [SerializeField] private float dizzyTime = 1.2f;
    [SerializeField] private Sprite dotSprite;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 30f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.32f; // a touch wider than its collider, so it never scrapes along a wall
    private const float DotSpacing = 0.5f;
    private const float BlockedTime = 0.1f;
    private static readonly Color DotColour = new Color32(0xd9, 0x57, 0x63, 0xff);
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[4];

    private readonly List<Vector2> path = new List<Vector2>();
    private readonly List<SpriteRenderer> dots = new List<SpriteRenderer>(); // DotSpacing apart along the path
    private Rigidbody2D rb;
    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private Transform dotRoot;
    private SpriteRenderer stars;
    private PenguinState state;
    private float timer;
    private float animTime;
    private int next;           // the path point it's sliding to
    private float travelled;
    private float blockedFor;
    private Vector2 lastPosition;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);
        damageTrigger.GetComponent<EnemyDamage>().Dealt += () => damageTrigger.enabled = false;

        // Not a child: it stays put while the penguin slides and turns.
        dotRoot = new GameObject("Penguin Path").transform;
        dotRoot.SetParent(transform.parent, false);
        stars = SpriteAnim.NewSprite("Dizzy Stars", transform, "Ability", 1);
        stars.transform.localPosition = new Vector3(0f, 0.75f, 0f);
    }

    private void OnEnable()
    {
        animTime = Random.value;
        SetState(PenguinState.Waddling, Random.Range(0.5f, 1f));
    }

    private void OnDestroy()
    {
        if (dotRoot != null)
        {
            Destroy(dotRoot.gameObject);
        }
    }

    private void FixedUpdate()
    {
        rb.velocity = Vector2.zero;
        if (health.IsDead || ball == null)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            // Stopping it cancels the slide, as with the goose's charge.
            if (state == PenguinState.WindingUp || state == PenguinState.Sliding)
            {
                Waddle();
            }

            return;
        }

        float pace = speed * EnemyDifficulty.MoveSpeed;
        timer -= Time.fixedDeltaTime * Mathf.Min(1f, speed); // a chill drags it out; Swift is already in TelegraphFor
        switch (state)
        {
            case PenguinState.Waddling:
                Vector2 way = EnemyNav.Toward(rb.position, ball.Body.position, BodyRadius);
                rb.velocity = way * (waddleSpeed * pace);
                Face(way.x);
                if (timer <= 0f && !ball.IsOutOfReach && EnemyNav.IsClear(rb.position, ball.Body.position, 0f))
                {
                    WindUp();
                }

                break;

            case PenguinState.WindingUp:
                if (timer <= 0f)
                {
                    next = 1;
                    travelled = 0f;
                    blockedFor = 0f;
                    lastPosition = rb.position;
                    SetState(PenguinState.Sliding, 0f);
                    TurnToPath();
                }

                break;

            case PenguinState.Sliding:
                Slide(slideSpeed * pace);
                break;

            case PenguinState.Dizzy:
                if (timer <= 0f)
                {
                    Waddle();
                }

                break;
        }
    }

    /// <summary>The path locks as the wind-up starts, so what the dots show is what it does.</summary>
    private void WindUp()
    {
        Vector2 aim = EnemyDifficulty.LeadTarget(ball) - rb.position;
        TracePath(aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.right);
        ShowDots();
        Face(aim.x);
        SetState(PenguinState.WindingUp, windupTime * EnemyDifficulty.TelegraphFor(this));
    }

    /// <summary>Straight lines off the walls, up to the one after its last bounce.</summary>
    private void TracePath(Vector2 direction)
    {
        Vector2 at = rb.position;
        float left = slideDistance;
        path.Clear();
        path.Add(at);
        for (int leg = 0; leg <= bounces && left > 0f; leg++)
        {
            int count = Physics2D.CircleCast(at, BodyRadius, direction, Geometry.WallFilter, Hits, left);
            int wall = 0;
            while (wall < count && Vector2.Dot(Hits[wall].normal, direction) >= 0f)
            {
                wall++; // one it's already moving away from
            }

            float distance = wall < count ? Mathf.Max(0f, Hits[wall].distance - 0.02f) : left;
            at += direction * distance;
            left -= distance;
            path.Add(at);
            if (wall >= count)
            {
                return;
            }

            direction = Vector2.Reflect(direction, Hits[wall].normal);
        }
    }

    private void Slide(float pace)
    {
        // Something new in the way (windmill blades, a push): that ends it too.
        float step = pace * Time.fixedDeltaTime;
        blockedFor = Vector2.Distance(rb.position, lastPosition) < step * 0.25f ? blockedFor + Time.fixedDeltaTime : 0f;
        lastPosition = rb.position;

        while (next < path.Count && Vector2.Distance(rb.position, path[next]) < 0.02f)
        {
            SpriteFx.Spawn(dustFrames, rb.position, 14f, "Player", -1);
            next++;
            TurnToPath();
        }

        if (next >= path.Count || blockedFor > BlockedTime)
        {
            SetState(PenguinState.Dizzy, dizzyTime);
            return;
        }

        Vector2 way = path[next] - rb.position;
        rb.velocity = Vector2.ClampMagnitude(way / Time.fixedDeltaTime, pace);
        travelled += Mathf.Min(step, way.magnitude);
        for (int i = 0; i < dots.Count && (i + 1) * DotSpacing <= travelled; i++)
        {
            dots[i].enabled = false;
        }
    }

    private void TurnToPath()
    {
        if (next < path.Count)
        {
            rb.rotation = Vector2.SignedAngle(Vector2.right, path[next] - path[next - 1]);
        }
    }

    private void Waddle() => SetState(PenguinState.Waddling, Random.Range(waddleTime.x, waddleTime.y));

    private void SetState(PenguinState to, float duration)
    {
        state = to;
        timer = duration;
        bool sliding = to == PenguinState.Sliding;
        damageTrigger.enabled = sliding;
        rb.excludeLayers = sliding ? 1 << gameObject.layer : 0; // through other enemies, or the dots would be wrong
        stars.enabled = to == PenguinState.Dizzy;
        if (sliding)
        {
            spriteRenderer.flipX = false;
            return;
        }

        // Rooms also spawn enemies turned to face the ball (that's how tees aim); off its belly it's upright.
        rb.rotation = 0f;
        transform.rotation = Quaternion.identity;
        if (to != PenguinState.WindingUp)
        {
            HideDots();
        }
    }

    private void ShowDots()
    {
        int used = 0;
        float along = DotSpacing;
        for (int i = 1; i < path.Count; i++)
        {
            float leg = Vector2.Distance(path[i - 1], path[i]);
            for (; along <= leg; along += DotSpacing)
            {
                if (used == dots.Count)
                {
                    SpriteRenderer dot = SpriteAnim.NewSprite("Dot", dotRoot, "Ground", 7);
                    dot.sprite = dotSprite;
                    dot.color = DotColour;
                    dots.Add(dot);
                }

                dots[used].transform.position = Vector2.Lerp(path[i - 1], path[i], along / leg);
                dots[used++].enabled = true;
            }

            along -= leg;
        }
    }

    private void HideDots()
    {
        foreach (SpriteRenderer dot in dots)
        {
            dot.enabled = false;
        }
    }

    private void Face(float x)
    {
        if (Mathf.Abs(x) > 0.1f)
        {
            spriteRenderer.flipX = x < 0f;
        }
    }

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        switch (state)
        {
            case PenguinState.WindingUp: spriteRenderer.Loop(windupFrames, animTime, 8f); break;
            case PenguinState.Sliding: spriteRenderer.Loop(slideFrames, animTime, 12f); break;
            case PenguinState.Dizzy: spriteRenderer.Loop(dizzyFrames, animTime, 4f); break;
            default: spriteRenderer.Loop(waddleFrames, animTime, 5f); break;
        }

        if (stars.enabled)
        {
            stars.Loop(BossArt.Default.Frames("Stars"), Time.time, 10f);
        }
    }

    private void HandleDeath()
    {
        HideDots();
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.14f);
        gameObject.SetActive(false);
    }
}
