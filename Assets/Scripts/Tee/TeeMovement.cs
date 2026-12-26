using System.Collections;
using UnityEngine;

public class TeeEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float rotationSpeed = 200f;
    [SerializeField] private float dashSpeed = 12f;
    [SerializeField] private float dashDuration = 0.2f;
    [SerializeField] private float dashCooldown = 1.5f;
    [Tooltip("Telegraph: the tee stops, squashes and shakes for this long before dashing.")]
    [SerializeField] private float windupDuration = 0.25f;

    [Header("Steering")]
    [Tooltip("How far ahead a chasing tee looks for trees, bushes, walls and other solid props.")]
    [SerializeField] private float lookAhead = 1.2f;
    [Tooltip("Radius of the look-ahead cast: a little wider than the tee so it doesn't clip corners.")]
    [SerializeField] private float avoidRadius = 0.28f;
    [Tooltip("Turn rate multiplier while steering round something.")]
    [SerializeField] private float avoidTurnBoost = 1.75f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 25f;
    public float ExperienceReward => experienceReward;
    private ExperienceController playerXPController;

    private Rigidbody2D rb;
    private InDashRange inDashRange;
    private Vector2 targetDirection;

    private bool isDashing; // the whole attack, wind-up included
    private bool dashOnCooldown;
    private bool dashInterrupted;
    private Ball ball;
    private CourseGenerator course;

    /// <summary>A follow-up dash (hole 10+) winds up for this fraction of the first one's telegraph.</summary>
    private const float FollowUpWindup = 0.6f;
    /// <summary>How much slower than usual a ball can be and still bowl through a sliding tee.</summary>
    public const float SlideBowlDiscount = 2f;
    private const float SlideBrake = 30f;    // speed lost per second: about 3 tiles from a full dash
    private const float SlideStop = 3f;      // below this it finds its feet again
    private const float SlideStun = 0.8f;    // after hitting a wall
    private static readonly WaitForFixedUpdate NextStep = new WaitForFixedUpdate();

    // Steering round solid props (everything on the Wall layer: walls, trees, bushes, windmills, bumpers).
    private static readonly float[] DetourAngles = { 30f, 55f, 80f, 105f, 130f, 155f };
    private static readonly RaycastHit2D[] CastHits = new RaycastHit2D[8];
    private const float SideMemory = 0.5f;      // keep going round the same side for this long
    private const float StuckInterval = 0.5f;   // how often a chasing tee checks it is getting anywhere
    private const float StuckDistance = 0.15f;  // moved less than this in StuckInterval = stuck
    private const float DetourTime = 0.8f;      // after getting stuck, take a forced detour this long
    private int avoidSide = 1;                   // +1 = go round anticlockwise, -1 = clockwise
    private float avoidingUntil;
    private float detourUntil;
    private Vector2 stuckCheckPosition;
    private float stuckCheckAt;

    /// <summary>True only while moving fast (after the wind-up).</summary>
    public bool IsDashing { get; private set; }
    /// <summary>True while a dash carries it on over ice: it can't stop or turn, and it's easier to bowl through.</summary>
    public bool IsSliding { get; private set; }
    /// <summary>A dash began: from where, and which way.</summary>
    public event System.Action<Vector2, Vector2> Dashed;
    /// <summary>True during the telegraph before a dash.</summary>
    public bool IsWindingUp { get; private set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        inDashRange = GetComponent<InDashRange>();
        playerXPController = FindAnyObjectByType<ExperienceController>();
        ball = FindAnyObjectByType<Ball>();
        course = FindAnyObjectByType<CourseGenerator>();
    }

    private void FixedUpdate()
    {
        targetDirection = inDashRange.DirectionToPlayer;

        if (isDashing) return; // wind-up + dash: direction and facing are locked

        // Winter blessings: frozen tees stand still, chilled ones move and turn slower.
        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            return;
        }

        // Only dash with a clear line to the ball; otherwise keep walking round whatever is in the way.
        bool canDash = inDashRange.DashRange && HasClearLine(targetDirection, inDashRange.DistanceToPlayer);

        if (canDash && !dashOnCooldown)
        {
            RotateTowardsTarget(targetDirection, speed);
            rb.velocity = Vector2.zero;
            StartCoroutine(Dash());
            ResetStuckCheck();
        }
        else if (!canDash) // chase: out of range, or in range but blocked
        {
            Vector2 heading = Steer(ChaseDirection(), inDashRange.DistanceToPlayer);
            bool detouring = Vector2.Dot(heading, targetDirection) < 0.98f;
            RotateTowardsTarget(heading, speed * (detouring ? avoidTurnBoost : 1f));

            // Walk where we face, unless that runs straight into something while we're still turning.
            Vector2 facing = -transform.up;
            Vector2 move = IsClear(facing, avoidRadius) ? facing : heading;
            if (EnemyNav.CrossesPit(rb.position, rb.position + move * 0.4f, avoidRadius))
            {
                move = Vector2.zero; // boxed in by water or a crevasse
            }

            rb.velocity = move * moveSpeed * EnemyDifficulty.MoveSpeed * speed;
            CheckStuck();
        }
        else
        {
            // in dash range but on cooldown — stop and wait
            RotateTowardsTarget(targetDirection, speed);
            rb.velocity = Vector2.zero;
            ResetStuckCheck();
        }
    }

    /// <summary>
    /// Straight at the ball when nothing solid is in the way; otherwise the route the shared
    /// pathfinding grid gives (round rows of trees, out of pockets between props and walls).
    /// </summary>
    private Vector2 ChaseDirection()
    {
        float distance = inDashRange.DistanceToPlayer;
        if (IsClear(targetDirection, Mathf.Max(0f, distance - avoidRadius)))
        {
            return targetDirection;
        }

        Vector2 goal = rb.position + targetDirection * distance;
        return EnemyNav.TryGetDirection(rb.position, goal, out Vector2 route) ? route : targetDirection;
    }

    /// <summary>
    /// The direction to walk in to reach the ball: straight at it if the way is clear, otherwise
    /// the smallest turn (sticking to one side) that clears the props ahead.
    /// </summary>
    private Vector2 Steer(Vector2 desired, float distance)
    {
        if (desired == Vector2.zero)
        {
            return desired;
        }

        bool forcedDetour = Time.time < detourUntil;
        if (!forcedDetour && IsClear(desired, Mathf.Min(lookAhead, distance)))
        {
            return desired;
        }

        // Just got blocked: go round on the side away from what we hit.
        if (Time.time >= avoidingUntil && !forcedDetour)
        {
            avoidSide = SideAwayFromObstacle(desired);
        }

        avoidingUntil = Time.time + SideMemory;
        for (int i = forcedDetour ? 1 : 0; i < DetourAngles.Length; i++)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                int side = pass == 0 ? avoidSide : -avoidSide;
                Vector2 candidate = Rotate(desired, DetourAngles[i] * side);
                if (IsClear(candidate, lookAhead))
                {
                    avoidSide = side;
                    return candidate;
                }
            }
        }

        return Rotate(desired, 90f * avoidSide); // boxed in: slide along whatever it is
    }

    /// <summary>+1 or -1: the side to go round so we turn away from the nearest thing ahead.</summary>
    private int SideAwayFromObstacle(Vector2 desired)
    {
        int count = Physics2D.CircleCast(rb.position, avoidRadius, desired, Geometry.WallFilter, CastHits, lookAhead);
        if (count == 0)
        {
            return avoidSide;
        }

        Vector2 toHit = (Vector2)CastHits[0].collider.bounds.center - rb.position;
        float cross = desired.x * toHit.y - desired.y * toHit.x; // > 0: obstacle is on our left
        return cross > 0f ? -1 : 1;
    }

    /// <summary>Can a tee-sized circle travel <paramref name="distance"/> this way without hitting anything solid, or falling in?</summary>
    private bool IsClear(Vector2 direction, float distance)
    {
        Vector2 origin = rb.position;
        if (EnemyNav.CrossesPit(origin, origin + direction * distance, avoidRadius))
        {
            return false;
        }

        int count = Physics2D.CircleCast(origin, avoidRadius, direction, Geometry.WallFilter, CastHits, distance);
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = CastHits[i];
            if (hit.distance > 0f)
            {
                return false;
            }

            // Started already touching it (casts report that in every direction): only
            // count it if this direction heads further in.
            Vector2 toObstacle = hit.collider.ClosestPoint(origin) - origin;
            if (toObstacle.sqrMagnitude < 0.0001f)
            {
                toObstacle = (Vector2)hit.collider.bounds.center - origin;
            }

            if (Vector2.Dot(direction, toObstacle) > 0f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Nothing solid between us and the ball (thin line, the dash only needs a lane).</summary>
    private bool HasClearLine(Vector2 direction, float distance)
    {
        return Physics2D.Raycast(rb.position, direction, Geometry.WallFilter, CastHits, distance) == 0;
    }

    /// <summary>If a chasing tee hasn't got anywhere lately, swap sides and take a forced detour.</summary>
    private void CheckStuck()
    {
        if (Time.time < stuckCheckAt)
        {
            return;
        }

        if ((rb.position - stuckCheckPosition).magnitude < StuckDistance)
        {
            avoidSide = -avoidSide;
            detourUntil = Time.time + DetourTime;
            avoidingUntil = detourUntil + SideMemory;
        }

        ResetStuckCheck();
    }

    private void ResetStuckCheck()
    {
        stuckCheckPosition = rb.position;
        stuckCheckAt = Time.time + StuckInterval;
    }

    private static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        float c = Mathf.Cos(r);
        float s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    private void RotateTowardsTarget(Vector2 direction, float speedMultiplier)
    {
        if (direction == Vector2.zero) return;

        Quaternion targetRotation = Quaternion.LookRotation(transform.forward, direction);
        Quaternion flipped = targetRotation * Quaternion.Euler(0, 0, 180f);
        Quaternion rotation = Quaternion.RotateTowards(transform.rotation, flipped, rotationSpeed * speedMultiplier * Time.deltaTime);
        rb.SetRotation(rotation);
    }

    private IEnumerator Dash()
    {
        isDashing = true;
        dashOnCooldown = true;

        // Later holes: shorter telegraphs, and from hole 10 a second dash straight after the
        // first (shorter wind-up, re-aimed at the ball) - see EnemyDifficulty.
        int dashes = EnemyDifficulty.TeeDashes;
        for (int dash = 0; dash < dashes; dash++)
        {
            float windup = windupDuration * EnemyDifficulty.TelegraphFor(this) * (dash == 0 ? 1f : FollowUpWindup);
            yield return DashOnce(windup);
            if (dashInterrupted || EnemyStatus.SpeedOf(this) <= 0f)
            {
                break;
            }
        }

        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        IsDashing = false;
        isDashing = false;

        yield return new WaitForSeconds(dashCooldown);
        dashOnCooldown = false;
    }

    /// <summary>
    /// One wind-up and dash. The direction locks at the start of the wind-up, aimed where the ball
    /// will be a moment later, and the tee faces it, so the telegraph shows exactly where the dash
    /// will go (and gives the player time to move). Chilled tees wind up and dash slower; freezing
    /// one cancels its attack (dashInterrupted).
    /// </summary>
    private IEnumerator DashOnce(float windup)
    {
        dashInterrupted = false;
        Vector2 dashDirection = targetDirection;
        if (ball != null)
        {
            Vector2 toLead = EnemyDifficulty.LeadTarget(ball) - rb.position;
            if (toLead.sqrMagnitude > 0.01f)
            {
                dashDirection = toLead.normalized;
            }
        }

        if (dashDirection != Vector2.zero)
        {
            rb.SetRotation(Mathf.Atan2(dashDirection.y, dashDirection.x) * Mathf.Rad2Deg + 90f);
        }

        IsWindingUp = true;
        float elapsed = 0f;
        while (elapsed < windup)
        {
            float speed = EnemyStatus.SpeedOf(this);
            if (speed <= 0f)
            {
                dashInterrupted = true;
                break;
            }

            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            elapsed += Time.fixedDeltaTime * speed;
            yield return NextStep;
        }
        IsWindingUp = false;

        IsDashing = !dashInterrupted;
        elapsed = 0f;
        Vector2 start = rb.position;
        if (IsDashing)
        {
            Dashed?.Invoke(start, dashDirection);
        }

        // Faster but no longer: the dash covers the same distance in less time.
        float dashTime = dashDuration / EnemyDifficulty.MoveSpeed;
        while (!dashInterrupted && elapsed < dashTime)
        {
            float speed = EnemyStatus.SpeedOf(this);
            if (speed <= 0f)
            {
                dashInterrupted = true;
                break;
            }

            rb.velocity = dashDirection * dashSpeed * EnemyDifficulty.MoveSpeed * speed;
            elapsed += Time.fixedDeltaTime;
            yield return NextStep;
        }

        if (!dashInterrupted)
        {
            yield return SlideOut(dashDirection, Vector2.Distance(start, rb.position));
        }

        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        IsSliding = false;
        IsDashing = false;
    }

    private bool OnIce
    {
        get
        {
            Vector2Int cell = Vector2Int.FloorToInt(rb.position);
            return course != null && course.Obstacles != null
                && (course.Obstacles.Ice.Contains(cell) || course.Obstacles.ThinIce.Contains(cell));
        }
    }

    /// <summary>A dash that ends on ice carries straight on until it slows down or leaves the ice. A wall stuns it.
    /// A Curling Sweeper's lane carries it as far again as the dash.</summary>
    private IEnumerator SlideOut(Vector2 direction, float dashed)
    {
        float pace = dashSpeed * EnemyDifficulty.MoveSpeed;
        float slid = 0f;
        while (pace > SlideStop && (OnIce || (slid < dashed && FrostStreak.IsLane(rb.position))))
        {
            IsSliding = true;
            float speed = EnemyStatus.SpeedOf(this);
            if (speed <= 0f)
            {
                yield break;
            }

            if (!EnemyNav.IsClear(rb.position, rb.position + direction * (pace * Time.fixedDeltaTime + 0.05f), avoidRadius))
            {
                Stun();
                yield break;
            }

            rb.velocity = direction * (pace * speed);
            slid += pace * speed * Time.fixedDeltaTime;
            pace -= SlideBrake * Time.fixedDeltaTime;
            yield return NextStep;
        }
    }

    private void Stun()
    {
        EnemyStatus.Of(this).Daze(SlideStun);
        GameFeel.Shake(0.1f);
        SpriteRenderer stars = SpriteAnim.NewSprite("Dizzy Stars", transform, "Ability", 1);
        stars.transform.SetPositionAndRotation(rb.position + Vector2.up * 0.6f, Quaternion.identity);
        stars.gameObject.AddComponent<SpriteLoop>().Setup(BossArt.Default.Frames("Stars"), 10f);
        Destroy(stars.gameObject, SlideStun);
    }

    private void OnDisable()
    {
        // Coroutines stop when the tee is disabled; don't come back stuck mid-attack.
        StopAllCoroutines();
        isDashing = false;
        dashOnCooldown = false;
        IsDashing = false;
        IsSliding = false;
        IsWindingUp = false;
    }

    public void AddXP()
    {
        playerXPController.AddExperience(experienceReward);
    }
}
