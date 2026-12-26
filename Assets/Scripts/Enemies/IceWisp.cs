using UnityEngine;

/// <summary>
/// Ice Wisp (Glacier, holes 7+): floats round the ball over walls, water and crevasses, never leaving its room, so it
/// can always be reached. It frosts a ball that's near, and freezes the floor under itself into ice patches. It blinks
/// out of the way of a ball rushing at it, unless it's stopped or the ball is flying; then it's spent for a moment:
/// the time to hit it. It has no contact damage.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D))]
public class IceWisp : MonoBehaviour
{
    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [Tooltip("Shown until it can blink again.")]
    [SerializeField] private Sprite[] spentFrames;
    [SerializeField] private Sprite[] blinkFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private Sprite auraSprite;
    [SerializeField] private Sprite patchSprite;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 25f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.3f;
    private const float Margin = 0.5f;          // how far in from its room's edges it stays
    private const float DriftSpeed = 2f;
    private const float CircleSpeed = 35f;      // degrees a second round the ball
    private const float Orbit = 1.6f;           // tiles from the ball, give or take the swing: in the aura about half the time
    private const float OrbitSwing = 0.6f;
    private const float SwingRate = 1.2f;       // radians a second
    private const float AuraRadius = 1.5f;
    private const float FrostPerSecond = 20f;
    private const float PatchSpacing = 1.1f;
    private const float BlinkCooldown = 3f;
    private const float BlinkDistance = 2f;
    private const float BlinkBallSpeed = 4f;    // slower than this it isn't rushing
    private const float BlinkMiss = 0.7f;       // a path this close counts as coming at it
    private const float BlinkReach = 0.8f;      // plus BlinkWarning seconds of the ball's travel: well short of a hit
    private const float BlinkWarning = 0.08f;

    private static readonly Collider2D[] Solids = new Collider2D[1];
    private static float frostedAt;             // the physics step one last added frost: two wisps don't stack

    private Rigidbody2D rb;
    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private SpriteRenderer aura;
    private float swing;
    private float cooldown;
    private float animTime;
    private Vector2 lastPatch = new Vector2(float.MaxValue, 0f);

    /// <summary>The room it's fighting in (set as it spawns): it stays inside it.</summary>
    public RoomController Room { get; set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);

        // Kinematic already, but that would still shove walking enemies aside.
        rb.excludeLayers = LayerMask.GetMask("Enemy", "Wall");

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the wisp stays upright.
        rb.rotation = 0f;
        transform.rotation = Quaternion.identity;
        swing = Random.value * 2f * Mathf.PI;
        animTime = Random.value;
    }

    // Made here, not in Awake: an elite's marker is placed over whatever is drawn as it spawns.
    private void Start()
    {
        aura = SpriteAnim.NewSprite("Frost Aura", transform, "Ground", 4);
        aura.sprite = auraSprite;
    }

    private void FixedUpdate()
    {
        if (health.IsDead || ball == null)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        aura.enabled = speed > 0f;
        if (speed <= 0f)
        {
            return;
        }

        float dt = Time.fixedDeltaTime;
        cooldown -= dt * Mathf.Min(1f, speed);
        if (cooldown > 0f || !TryBlink())
        {
            Drift(dt, speed * EnemyDifficulty.MoveSpeed);
        }

        if (!ball.IsOutOfReach && frostedAt != Time.fixedTime && Vector2.Distance(rb.position, ball.Body.position) <= AuraRadius)
        {
            frostedAt = Time.fixedTime;
            BallFrost.Add(ball, FrostPerSecond * dt);
        }

        if (Vector2.Distance(rb.position, lastPatch) >= PatchSpacing && IcePatch.Create(transform.parent, rb.position, patchSprite))
        {
            lastPatch = rb.position;
        }
    }

    private void Drift(float dt, float pace)
    {
        // On from where it is, not from a kept angle: that could lead it through a resting ball and shove it.
        Vector2 offset = rb.position - ball.Body.position;
        float angle = Mathf.Atan2(offset.y, offset.x) + CircleSpeed * Mathf.Deg2Rad * pace * dt;
        swing += SwingRate * pace * dt;
        Vector2 goal = ball.Body.position + Geometry.Direction(angle) * (Orbit + OrbitSwing * Mathf.Sin(swing));
        rb.MovePosition(Clamp(Vector2.MoveTowards(rb.position, Clamp(goal), DriftSpeed * pace * dt)));
    }

    private Vector2 Clamp(Vector2 point) => Room == null ? point
        : new Vector2(Mathf.Clamp(point.x, Room.Rect.xMin + Margin, Room.Rect.xMax - Margin),
                      Mathf.Clamp(point.y, Room.Rect.yMin + Margin, Room.Rect.yMax - Margin));

    /// <summary>Out of a rushing ball's way: sideways, to the side with more room first, or else straight on.</summary>
    private bool TryBlink()
    {
        Vector2 velocity = ball.Body.velocity;
        float pace = velocity.magnitude;
        if (ball.IsOutOfReach || pace < BlinkBallSpeed)
        {
            return false;
        }

        Vector2 way = velocity / pace;
        Vector2 toWisp = rb.position - ball.Body.position;
        float along = Vector2.Dot(toWisp, way);
        if (along <= 0f || along > BlinkReach + pace * BlinkWarning || (toWisp - way * along).magnitude > BlinkMiss)
        {
            return false;
        }

        Vector2 side = Vector2.Perpendicular(way) * BlinkDistance;
        if (RoomAt(rb.position - side) > RoomAt(rb.position + side))
        {
            side = -side;
        }

        return TryBlinkTo(rb.position + side) || TryBlinkTo(rb.position - side) || TryBlinkTo(rb.position + way * BlinkDistance);
    }

    /// <summary>How far inside the room's edges a point is (negative: outside).</summary>
    private float RoomAt(Vector2 point) => Room == null ? 0f
        : Mathf.Min(point.x - Room.Rect.xMin, Room.Rect.xMax - point.x, point.y - Room.Rect.yMin, Room.Rect.yMax - point.y);

    private bool TryBlinkTo(Vector2 spot)
    {
        if (Clamp(spot) != spot || Physics2D.OverlapCircle(spot, BodyRadius, Geometry.WallFilter, Solids) > 0)
        {
            return false;
        }

        BlinkFx(rb.position);
        BlinkFx(spot);
        rb.position = spot;
        transform.position = spot;
        cooldown = BlinkCooldown;
        return true;
    }

    private void BlinkFx(Vector2 at) => SpriteFx.Spawn(blinkFrames, at, 16f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder + 1);

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        spriteRenderer.Loop(cooldown > 0f ? spentFrames : idleFrames, animTime, 8f);
        if (ball != null)
        {
            spriteRenderer.flipX = ball.Body.position.x < transform.position.x;
        }
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName,
                       spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.12f);
        gameObject.SetActive(false);
    }
}

/// <summary>A round patch of ice an Ice Wisp leaves on the floor for a few seconds: for the ball, the same as the course's own ice.</summary>
public class IcePatch : MonoBehaviour
{
    private const float Radius = 0.6f;
    private const float Clear = 0.45f; // this much of it has to be on open floor: under its room margin, so edges still freeze
    private const float Lifetime = 8f;
    private const float FadeTime = 1f;
    private static readonly Collider2D[] Under = new Collider2D[16];

    private SpriteRenderer tile;
    private float age;

    /// <summary>False over a wall, anything solid, open water or a crevasse.</summary>
    public static bool Create(Transform parent, Vector2 at, Sprite sprite)
    {
        int count = Physics2D.OverlapCircle(at, Clear, new ContactFilter2D { useTriggers = true }, Under);
        for (int i = 0; i < count; i++)
        {
            bool solid = !Under[i].isTrigger && (Geometry.WallFilter.layerMask & 1 << Under[i].gameObject.layer) != 0;
            if (solid || Under[i].TryGetComponent(out SurfaceZone zone) && zone.IsWater)
            {
                return false;
            }
        }

        SpriteRenderer tile = SpriteAnim.NewSprite("Ice Patch", parent, "Ground", 3);
        tile.transform.position = at;
        tile.sprite = sprite;
        CircleCollider2D circle = tile.gameObject.AddComponent<CircleCollider2D>();
        circle.isTrigger = true;
        circle.radius = Radius;
        tile.gameObject.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Ice, CourseGenerator.IceDrag, 1f, Vector2.zero);
        tile.gameObject.AddComponent<IcePatch>().tile = tile;
        return true;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }

        tile.color = new Color(1f, 1f, 1f, Mathf.Clamp01((Lifetime - age) / FadeTime));
    }
}
