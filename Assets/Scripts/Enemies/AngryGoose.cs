using UnityEngine;

/// <summary>
/// Angry Goose: comes in pairs. It honks (the telegraph), charges in a straight line, keeps
/// flapping after the ball for a while, then waddles to get its breath back and honks again. It only
/// hurts the ball while charging or flapping, once per attack, so the waddle is the moment to hit it. When one goose
/// of a pair dies, the other gets angry: faster, with a shorter honk.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D))]
public class AngryGoose : MonoBehaviour
{
    private enum GooseState { Waddling, Honking, Charging, Flapping }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] waddleFrames;
    [SerializeField] private Sprite[] honkFrames;
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField] private Sprite[] flapFrames;
    [SerializeField] private Sprite[] deathFrames;
    [Tooltip("Shown over its head once its mate is gone.")]
    [SerializeField] private Sprite angerSprite;

    [Header("Attack")]
    [Tooltip("The EnemyDamage trigger: only on while charging or flapping, until it hits.")]
    [SerializeField] private Collider2D damageTrigger;
    [SerializeField] private float honkTime = 0.5f;
    [SerializeField] private float chargeSpeed = 9f;
    [SerializeField] private float chargeDistance = 5f;
    [SerializeField] private float flapSpeed = 4f;
    [SerializeField] private float flapTime = 2f;
    [SerializeField] private float waddleSpeed = 1f;
    [SerializeField] private float waddleTime = 1f;

    [Header("Angry (its mate died)")]
    [SerializeField] private float angrySpeed = 1.3f;
    [SerializeField] private float angryHonk = 0.6f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 20f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.28f;
    private static readonly RaycastHit2D[] CastHits = new RaycastHit2D[4];

    private Rigidbody2D rb;
    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private ContactFilter2D solidFilter;
    private AngryGoose mate;
    private GooseState state;
    private float timer;       // seconds left in the state; tiles left while charging
    private float animTime;
    private Vector2 chargeDirection;

    public bool IsAngry { get; private set; }

    /// <summary>Make two geese a pair: when either dies, the other gets angry.</summary>
    public static void Pair(AngryGoose a, AngryGoose b)
    {
        a.mate = b;
        b.mate = a;
        if (a.health.IsDead) b.GetAngry(); // beaten before its mate arrived
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);
        // One hit per attack: otherwise it sits on a resting ball and hurts it every second.
        damageTrigger.GetComponent<EnemyDamage>().Dealt += () => damageTrigger.enabled = false;

        solidFilter = new ContactFilter2D { useTriggers = false };
        solidFilter.SetLayerMask(LayerMask.GetMask("Wall"));

        // Rooms spawn enemies turned to face the ball (that's how tees aim); a goose stays upright.
        transform.rotation = Quaternion.identity;
    }

    private void OnEnable()
    {
        animTime = Random.value;
        SetState(GooseState.Waddling, Random.Range(0.3f, 0.7f));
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
            // Freezing it cancels the attack, as with the tee's dash.
            if (state != GooseState.Waddling)
            {
                SetState(GooseState.Waddling, waddleTime);
            }

            return;
        }

        float dt = Time.fixedDeltaTime;
        float pace = speed * EnemyDifficulty.MoveSpeed * (IsAngry ? angrySpeed : 1f);
        switch (state)
        {
            case GooseState.Waddling:
                timer -= dt;
                Chase(waddleSpeed * pace);
                if (timer <= 0f)
                {
                    if (IsClear(ball.Body.position, 0f))
                    {
                        Honk();
                    }
                    else
                    {
                        SetState(GooseState.Flapping, flapTime); // no lane: fly round to find one
                    }
                }

                break;

            case GooseState.Honking:
                timer -= dt * Mathf.Min(1f, speed); // a chill drags the honk out; Swift is already in TelegraphFor
                if (timer <= 0f)
                {
                    SetState(GooseState.Charging, chargeDistance);
                }

                break;

            case GooseState.Charging:
                timer -= chargeSpeed * pace * dt;
                rb.velocity = chargeDirection * (chargeSpeed * pace);
                if (timer <= 0f || !IsClear(rb.position + chargeDirection * 0.1f, BodyRadius))
                {
                    SetState(GooseState.Flapping, flapTime);
                }

                break;

            case GooseState.Flapping:
                timer -= dt;
                Chase(flapSpeed * pace);
                if (timer <= 0f)
                {
                    SetState(GooseState.Waddling, waddleTime);
                }

                break;
        }
    }

    /// <summary>The charge's direction locks as the honk starts, so there's time to side-step it.</summary>
    private void Honk()
    {
        Vector2 aim = EnemyDifficulty.LeadTarget(ball) - rb.position;
        chargeDirection = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.right;
        Face(chargeDirection.x);
        SetState(GooseState.Honking, honkTime * EnemyDifficulty.TelegraphFor(this) * (IsAngry ? angryHonk : 1f));
    }

    private void SetState(GooseState next, float duration)
    {
        // Flapping on after a charge is the same attack, so a charge that hit stays harmless.
        damageTrigger.enabled = next == GooseState.Charging
            || (next == GooseState.Flapping && (state != GooseState.Charging || damageTrigger.enabled));
        state = next;
        timer = duration;
    }

    /// <summary>Towards the ball: straight if the way is clear, otherwise by the shared pathfinding grid.</summary>
    private void Chase(float speed)
    {
        Vector2 goal = ball.Body.position;
        Vector2 direction = (goal - rb.position).normalized;
        if (!IsClear(goal, BodyRadius) && EnemyNav.TryGetDirection(rb.position, goal, out Vector2 route))
        {
            direction = route;
        }

        rb.velocity = direction * speed;
        Face(direction.x);
    }

    /// <summary>Nothing solid between here and <paramref name="point"/> for something this wide (things it's already moving away from don't count).</summary>
    private bool IsClear(Vector2 point, float radius)
    {
        Vector2 path = point - rb.position;
        int count = radius > 0f
            ? Physics2D.CircleCast(rb.position, radius, path, solidFilter, CastHits, path.magnitude)
            : Physics2D.Raycast(rb.position, path, solidFilter, CastHits, path.magnitude);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(CastHits[i].normal, path) < 0f)
            {
                return false;
            }
        }

        return true;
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
            case GooseState.Honking: Show(honkFrames, 12f); break;
            case GooseState.Charging: Show(chargeFrames, 12f); break;
            case GooseState.Flapping: Show(flapFrames, 8f); break;
            default: Show(waddleFrames, 5f); break;
        }
    }

    private void Show(Sprite[] frames, float fps)
    {
        spriteRenderer.sprite = frames[Mathf.FloorToInt(animTime * fps) % frames.Length];
    }

    private void GetAngry()
    {
        if (IsAngry || health.IsDead)
        {
            return;
        }

        IsAngry = true;
        SpriteRenderer angerMark = new GameObject("Anger").AddComponent<SpriteRenderer>();
        angerMark.transform.SetParent(transform, false);
        angerMark.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        angerMark.sprite = angerSprite;
        angerMark.sortingLayerID = spriteRenderer.sortingLayerID;
        angerMark.sortingOrder = spriteRenderer.sortingOrder + 1;
    }

    private void HandleDeath()
    {
        if (mate != null)
        {
            mate.GetAngry();
        }

        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.12f);
        gameObject.SetActive(false);
    }
}
