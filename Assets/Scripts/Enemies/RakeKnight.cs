using UnityEngine;

/// <summary>
/// Rake Knight (holes 4+): a groundskeeper in a bucket helmet who holds his rake like a shield.
/// Ball hits from the front bounce off (<see cref="FrontGuard"/>). He walks at the ball but turns
/// slowly, and sweeps the rake through the guarded cone when the ball is close. He can't turn while
/// sweeping, so bank a shot into his back or roll past him. Only the sweep hurts.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D), typeof(FrontGuard))]
public class RakeKnight : MonoBehaviour
{
    private enum KnightState { Walking, WindingUp, Sweeping }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] deathFrames;
    [Tooltip("Pivot in the knight's hands, head to the right.")]
    [SerializeField] private Sprite rakeSprite;
    [Tooltip("The sweep's cone on the grass, pointing right.")]
    [SerializeField] private Sprite coneSprite;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1.5f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float turnSpeed = 90f;
    [Tooltip("Stops walking this close to the ball.")]
    [SerializeField] private float stopDistance = 0.8f;

    [Header("Sweep")]
    [SerializeField] private float sweepInterval = 2f;
    [SerializeField] private float windUpTime = 0.5f;
    [SerializeField] private float sweepTime = 0.2f;
    [Tooltip("Reach in tiles, to the ball's edge.")]
    [SerializeField] private float reach = 1.2f;
    [SerializeField] private float damage = 12f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 40f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.28f;
    private const float BallRadius = 0.24f;
    private const float SwingAngle = 70f;

    private Rigidbody2D rb;
    private HealthController health;
    private FrontGuard guard;
    private Ball ball;
    private HealthController ballHealth;
    private ExperienceController experience;
    private SpriteRenderer rake;
    private SpriteRenderer cone;
    private KnightState state;
    private float timer;     // seconds left in the state (while walking: until it can sweep again)
    private float windUp;    // this sweep's whole wind-up
    private float animTime;
    private bool hasHit;

    private bool BallInCone => guard.Covers(ball.Body.position)
        && Vector2.Distance(ball.Body.position, rb.position) <= reach + BallRadius
        && EnemyNav.IsClear(rb.position, ball.Body.position, 0f);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        guard = GetComponent<FrontGuard>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the knight stands upright.
        transform.rotation = Quaternion.identity;
        if (ball != null)
        {
            ballHealth = ball.GetComponent<HealthController>();
            guard.Facing = (ball.Body.position - (Vector2)transform.position).normalized;
        }

        rake = MakePart("Rake", rakeSprite);
        cone = MakePart("Sweep Cone", coneSprite);
        cone.sortingLayerName = "Ground"; // on the grass, under the ball and enemies
        cone.sortingOrder = 5;
        cone.enabled = false;
        timer = sweepInterval * 0.5f;
        ShowRake();
    }

    private SpriteRenderer MakePart(string partName, Sprite sprite)
    {
        SpriteRenderer part = new GameObject(partName).AddComponent<SpriteRenderer>();
        part.transform.SetParent(transform, false);
        part.sprite = sprite;
        part.sortingLayerID = spriteRenderer.sortingLayerID;
        return part;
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
            if (state != KnightState.Walking)
            {
                EndSweep(); // freezing him cancels the sweep, but not his guard
            }

            return;
        }

        // A chill drags the wind-up out; Swift is already in TelegraphFor.
        timer -= Time.fixedDeltaTime * Mathf.Min(1f, speed);
        switch (state)
        {
            case KnightState.Walking:
                Walk(speed);
                if (timer <= 0f && BallInCone)
                {
                    state = KnightState.WindingUp;
                    timer = windUp = windUpTime * EnemyDifficulty.TelegraphFor(this);
                }

                break;

            case KnightState.WindingUp:
                if (timer <= 0f)
                {
                    state = KnightState.Sweeping;
                    timer = sweepTime;
                    hasHit = false;
                }

                break;

            case KnightState.Sweeping:
                if (!hasHit && !ball.IsOutOfReach && BallInCone && ballHealth.TakeDamage(damage))
                {
                    hasHit = true;
                    EliteEnemy.Leech(this, damage);
                    GameFeel.Shake(0.25f);
                }

                if (timer <= 0f)
                {
                    EndSweep();
                }

                break;
        }
    }

    private void Walk(float speed)
    {
        Vector2 toBall = ball.Body.position - rb.position;
        float angle = Vector2.SignedAngle(guard.Facing, toBall);
        float turn = turnSpeed * speed * Time.fixedDeltaTime;
        guard.Facing = Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -turn, turn)) * guard.Facing;

        if (toBall.magnitude > stopDistance)
        {
            rb.velocity = EnemyNav.Toward(rb.position, ball.Body.position, BodyRadius)
                          * (walkSpeed * EnemyDifficulty.MoveSpeed * speed);
        }
    }

    private void EndSweep()
    {
        state = KnightState.Walking;
        timer = sweepInterval;
    }

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        bool walking = rb.velocity.sqrMagnitude > 0.01f;
        Sprite[] frames = walking ? walkFrames : idleFrames;
        spriteRenderer.sprite = frames[(int)(animTime * (walking ? 6f : 3f)) % frames.Length];
        if (Mathf.Abs(guard.Facing.x) > 0.15f)
        {
            spriteRenderer.flipX = guard.Facing.x < 0f;
        }

        ShowRake();
    }

    /// <summary>The rake points where the guard faces; a sweep pulls it back, then swings it across the cone.</summary>
    private void ShowRake()
    {
        float swing = 0f;
        float thrust = 0f;
        if (state == KnightState.WindingUp)
        {
            swing = SwingAngle * Mathf.Clamp01((1f - timer / windUp) * 2f);
        }
        else if (state == KnightState.Sweeping)
        {
            swing = Mathf.Lerp(-SwingAngle, SwingAngle, timer / sweepTime);
            thrust = 0.35f;
        }

        Quaternion facing = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, guard.Facing));
        Quaternion aim = facing * Quaternion.Euler(0f, 0f, swing);
        rake.transform.localRotation = aim;
        rake.transform.localPosition = aim * new Vector3(thrust, 0f);
        rake.sortingOrder = spriteRenderer.sortingOrder + (guard.Facing.y > 0.5f ? -1 : 1);

        cone.transform.localRotation = facing;
        cone.enabled = state != KnightState.Walking;
        cone.color = new Color(1f, 1f, 1f, state == KnightState.Sweeping ? 1f : 0.6f);
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName,
                       spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.15f);
        gameObject.SetActive(false);
    }
}
