using UnityEngine;

/// <summary>
/// Magpie (in waves from hole 4, and anywhere on a hole when the ball sits still): circles the ball high up, over walls and hazards, where the ball can't reach
/// it (blessings can), and dips low every few seconds. If the ball sits still it swoops (its shadow
/// grows), grabs the ball and drops it a few tiles away, in sand or among enemies if it can. It
/// flies low and takes double damage while it carries the ball and just after, or after a miss.
/// Bump and Stop break the ball free (Ball.Drop), as does freezing or killing the bird.
/// One called by a resting ball (Hole is set) makes a single swoop, leaves if the ball moves on first,
/// and gives no XP, so waiting for them is never worth it.
/// </summary>
[RequireComponent(typeof(HealthController))]
public class Magpie : MonoBehaviour
{
    private enum MagpieState { Circling, Swooping, Carrying, Low, Leaving }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] flyFrames;
    [SerializeField] private Sprite[] swoopFrames;
    [SerializeField] private Sprite[] carryFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private Sprite shadowSprite;

    [Header("Circling")]
    [SerializeField] private float circleRadius = 2.5f;
    [Tooltip("Degrees per second round the ball.")]
    [SerializeField] private float circleSpeed = 70f;
    [SerializeField] private float flySpeed = 5f;
    [SerializeField] private float dipInterval = 4f;
    [Tooltip("How long each dip within the ball's reach lasts.")]
    [SerializeField] private float dipTime = 0.9f;

    [Header("Grab")]
    [Tooltip("The ball is fair game once it has sat still this long.")]
    [SerializeField] private float stillTime = 1f;
    [SerializeField] private float swoopTime = 0.6f;
    [SerializeField] private float carryTime = 1f;
    [Tooltip("How long it stays low after a drop or a miss.")]
    [SerializeField] private float lowTime = 1f;
    [SerializeField] private float lowSpeed = 1f;
    [Tooltip("Damage taken is multiplied by this while it carries the ball or is low after it.")]
    [SerializeField] private float lowDamageTaken = 2f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 30f;
    public float ExperienceReward => Hole == null ? experienceReward : 0f;

    private static readonly Color FlyShadow = new Color32(40, 30, 50, 130);
    private static readonly Color SwoopShadow = new Color32(235, 40, 45, 200);

    private const float HighHeight = 1.4f;
    private const float LowHeight = 0.4f;
    private const float ReachableHeight = 0.8f;
    private const float ClimbSpeed = 5f;
    private const float GrabRadius = 0.5f;
    private const float StillSpeed = 0.3f;
    private const float LeaveSpeed = 8f;
    private const float LeaveTime = 1.6f;

    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private SpriteRenderer shadow;
    private MagpieState state;
    private Vector2 ground;      // the spot it's flying over; the bird is drawn (and hit) height above it
    private float height = HighHeight;
    private Vector2 from;        // where this swoop or carry began, and where it ends
    private Vector2 to;
    private float fromHeight;
    private float progress;      // 0-1 through the state
    private float circleAngle;
    private float dipClock;
    private float stillFor;
    private float animTime;

    /// <summary>The room it's fighting in (set as it spawns): it only drops the ball in there.</summary>
    public RoomController Room { get; set; }

    /// <summary>Set on one called by a resting ball (CourseGenerator.SummonMagpie): it belongs to no room.</summary>
    public CourseGenerator Hole { get; set; }

    /// <summary>Too high for the ball to hit (PlayerDamage).</summary>
    public bool IsHigh => height > ReachableHeight;

    private void Awake()
    {
        health = GetComponent<HealthController>();
        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the magpie stays upright.
        transform.rotation = Quaternion.identity;
        ground = transform.position;
        if (ball != null)
        {
            Vector2 offset = ground - ball.Body.position;
            circleAngle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
        }

        shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
        shadow.transform.SetParent(transform, false);
        shadow.sprite = shadowSprite;
        shadow.sortingLayerName = "Ground"; // on the grass, under the ball and enemies
        shadow.sortingOrder = 11;
        Place(ground);
    }

    private void OnDisable()
    {
        LetGo();
    }

    // The bird is moved in Update, not FixedUpdate, so the ball it carries (and the camera) glide.
    private void Update()
    {
        if (health.IsDead || ball == null || Time.timeScale == 0f)
        {
            return;
        }

        float dt = Time.deltaTime * EnemyStatus.SpeedOf(this);
        if (dt <= 0f)
        {
            if (state == MagpieState.Carrying)
            {
                LetGo(); // frozen
                Enter(MagpieState.Low);
            }

            return;
        }

        animTime += dt;
        switch (state)
        {
            case MagpieState.Circling: Circle(dt); break;
            case MagpieState.Swooping: Swoop(dt); break;
            case MagpieState.Carrying: Carry(dt); break;
            case MagpieState.Low: StayLow(dt); break;
            case MagpieState.Leaving: Leave(dt); break;
        }

        Animate();
    }

    private void Circle(float dt)
    {
        circleAngle += circleSpeed * dt;
        dipClock = Mathf.Repeat(dipClock + dt, dipInterval);
        bool dipping = dipClock > dipInterval - dipTime;
        height = Mathf.MoveTowards(height, dipping ? LowHeight : HighHeight, ClimbSpeed * dt);

        float r = circleAngle * Mathf.Deg2Rad;
        Vector2 goal = ball.Body.position + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * circleRadius;
        if (Room != null)
        {
            goal = new Vector2(Mathf.Clamp(goal.x, Room.Rect.xMin + 0.5f, Room.Rect.xMax - 0.5f),
                               Mathf.Clamp(goal.y, Room.Rect.yMin + 0.5f, Room.Rect.yMax - 0.5f));
        }

        Place(Vector2.MoveTowards(ground, goal, flySpeed * EnemyDifficulty.MoveSpeed * dt));

        bool still = !ball.IsFrozen && ball.Body.velocity.magnitude < StillSpeed;
        if (!still && Hole != null)
        {
            Enter(MagpieState.Leaving);
            return;
        }

        stillFor = still ? stillFor + dt : 0f;
        if (stillFor < stillTime || Vector2.Distance(ground, ball.Body.position) > circleRadius + 1f)
        {
            return; // a called one is still on its way in
        }

        stillFor = 0f;
        if (TryPickDropPoint(out _))
        {
            to = ball.Body.position;
            Enter(MagpieState.Swooping);
        }
    }

    /// <summary>The telegraph: over the ball first, shadow growing, then down on it. A ball that has moved off is missed.</summary>
    private void Swoop(float dt)
    {
        progress += dt / (swoopTime * EnemyDifficulty.TelegraphFor(this));
        height = Mathf.Lerp(fromHeight, LowHeight, Mathf.InverseLerp(0.5f, 1f, progress));
        Place(Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress / 0.6f)));
        if (progress < 1f)
        {
            return;
        }

        if (Vector2.Distance(ball.Body.position, ground) <= GrabRadius
            && TryPickDropPoint(out Vector2 drop) && ball.StartCarry())
        {
            to = drop;
            GameFeel.Shake(0.15f);
            Enter(MagpieState.Carrying);
        }
        else
        {
            Enter(MagpieState.Low);
        }
    }

    private void Carry(float dt)
    {
        if (!ball.IsCarried)
        {
            Enter(MagpieState.Low); // Bump or Stop broke it free
            return;
        }

        progress += dt / carryTime;
        Place(Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, progress)));
        ball.CarryTo(ground);
        if (progress >= 1f)
        {
            LetGo();
            Enter(MagpieState.Low);
        }
    }

    private void StayLow(float dt)
    {
        progress += dt / lowTime;
        Vector2 away = (ground - ball.Body.position).normalized;
        Place(ground + away * (lowSpeed * dt));
        if (progress >= 1f)
        {
            dipClock = 0f;
            Enter(Hole != null ? MagpieState.Leaving : MagpieState.Circling);
        }
    }

    /// <summary>Up and away from the ball, out of its reach, then gone.</summary>
    private void Leave(float dt)
    {
        progress += dt / LeaveTime;
        height = Mathf.MoveTowards(height, HighHeight, ClimbSpeed * dt);
        Vector2 away = ground - ball.Body.position;
        Place(ground + (away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up) * (LeaveSpeed * dt));
        if (progress >= 1f)
        {
            Destroy(gameObject);
        }
    }

    private bool TryPickDropPoint(out Vector2 point)
    {
        if (Room != null)
        {
            return Room.TryPickDropPoint(ball.Body.position, health, out point);
        }

        point = default;
        return Hole != null && Hole.TryPickDropPoint(ball.Body.position, health, out point);
    }

    private void Enter(MagpieState next)
    {
        state = next;
        progress = 0f;
        from = ground;
        fromHeight = height;
        health.DamageTakenMultiplier = next == MagpieState.Carrying || next == MagpieState.Low ? lowDamageTaken : 1f;
    }

    private void LetGo()
    {
        if (state == MagpieState.Carrying && ball != null)
        {
            ball.Drop();
        }
    }

    private void Place(Vector2 spot)
    {
        if (Mathf.Abs(spot.x - ground.x) > 0.001f)
        {
            spriteRenderer.flipX = spot.x < ground.x;
        }

        ground = spot;
        transform.position = spot + Vector2.up * height;
        shadow.transform.localPosition = Vector2.down * (height + 0.15f);
    }

    private void Animate()
    {
        Sprite[] frames = state == MagpieState.Swooping ? swoopFrames : state == MagpieState.Carrying ? carryFrames : flyFrames;
        spriteRenderer.sprite = frames[(int)(animTime * 10f) % frames.Length];

        bool swooping = state == MagpieState.Swooping;
        float size = swooping ? Mathf.Lerp(0.7f, 1.8f, progress) : Mathf.Lerp(1f, 0.7f, Mathf.InverseLerp(LowHeight, HighHeight, height));
        shadow.transform.localScale = Vector3.one * size;
        shadow.color = swooping ? SwoopShadow : FlyShadow;
    }

    private void HandleDeath()
    {
        LetGo();
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName,
                       spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(ExperienceReward);
        }

        GameFeel.Shake(0.12f);
        gameObject.SetActive(false);
    }
}
