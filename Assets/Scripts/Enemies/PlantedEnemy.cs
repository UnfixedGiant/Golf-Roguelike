using UnityEngine;

/// <summary>
/// Shared behaviour of the flag enemies (WindFlag, LaserFlag). A flag is planted where it spawns
/// and attacks from range on a loop:
///   Idle    -> waits out its cooldown, turning its cloth to face the ball
///   Windup  -> the telegraph (puffing up / eye charging); still turning to face the ball
///   Attack  -> the subclass's attack runs until it reports it is done; subclasses turn to face
///              each shot with FaceTowards, so nothing ever fires out of its back
/// The ball kills it like any enemy (PlayerDamage on a solid, kinematic body), and Winter
/// blessings work as on tees: a frozen flag cancels its attack, a chilled one runs slower.
/// </summary>
[RequireComponent(typeof(HealthController))]
public abstract class PlantedEnemy : MonoBehaviour
{
    protected enum FlagState { Idle, Windup, Attack }

    [Header("Frames (cloth flying to the right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] windupFrames;
    [SerializeField] private Sprite[] attackFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private float idleFps = 6f;
    [SerializeField] private float windupFps = 14f;
    [SerializeField] private float attackFps = 10f;
    [SerializeField] private float deathFps = 10f;

    [Header("Timing")]
    [Tooltip("Pause after spawning before the first attack (random in this range).")]
    [SerializeField] private Vector2 firstAttackDelay = new Vector2(0.9f, 1.6f);
    [Tooltip("Pause between attacks (random in this range).")]
    [SerializeField] private Vector2 cooldown = new Vector2(2.2f, 3.2f);
    [Tooltip("How long the telegraph lasts.")]
    [SerializeField] private float windupDuration = 0.8f;
    [Tooltip("Attacks only start while the ball is this close.")]
    [SerializeField] private float attackRange = 14f;

    [Header("Muzzle")]
    [Tooltip("Where gusts and beams come from, relative to the pole's foot, with the cloth facing right.")]
    [SerializeField] private Vector2 muzzleOffset = new Vector2(0.34f, 1.25f);

    [Header("Experience")]
    [SerializeField] private float experienceReward = 30f;
    public float ExperienceReward => experienceReward;
    [SerializeField] private float deathShake = 0.14f;

    private static readonly RaycastHit2D[] LineHits = new RaycastHit2D[1];
    private static ContactFilter2D wallFilter;
    private static bool wallFilterReady;

    protected Ball Ball { get; private set; }
    protected HealthController Health { get; private set; }
    protected FlagState State { get; private set; } = FlagState.Idle;
    /// <summary>+1 with the cloth flying right, -1 flipped to the left.</summary>
    protected int Facing { get; private set; } = 1;
    /// <summary>0..1 through the current wind-up.</summary>
    protected float WindupProgress => currentWindup > 0f ? 1f - Mathf.Clamp01(timer / currentWindup) : 1f;
    /// <summary>This attack's telegraph length: the prefab's, scaled by the hole (EnemyDifficulty.Telegraph).</summary>
    protected float WindupDuration => currentWindup;
    public virtual Vector2 Muzzle => (Vector2)transform.position + new Vector2(muzzleOffset.x * Facing, muzzleOffset.y);

    private float timer;
    private float animTime;
    private float currentWindup;
    private ExperienceController experience;

    protected virtual void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        Health = GetComponent<HealthController>();
        Ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        Health.OnDeath.AddListener(HandleDeath);

        // Rooms spawn enemies turned to face the ball (that's how tees aim); flags stand upright.
        transform.rotation = Quaternion.identity;
    }

    protected virtual void OnEnable()
    {
        State = FlagState.Idle;
        timer = Random.Range(firstAttackDelay.x, firstAttackDelay.y);
        animTime = Random.value * 2f;
    }

    protected virtual void OnDisable()
    {
        if (State != FlagState.Idle)
        {
            Cancel();
        }
    }

    private void Update()
    {
        if (Health.IsDead)
        {
            return;
        }

        // Winter blessings: a frozen flag drops whatever it was doing and holds still.
        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            if (State != FlagState.Idle)
            {
                Cancel();
                State = FlagState.Idle;
                timer = Random.Range(cooldown.x, cooldown.y) * 0.5f;
            }

            return;
        }

        float dt = Time.deltaTime * speed;
        animTime += dt;

        switch (State)
        {
            case FlagState.Idle:
                FaceBall();
                timer -= dt;
                if (timer <= 0f && CanStartAttack())
                {
                    State = FlagState.Windup;
                    currentWindup = windupDuration * EnemyDifficulty.TelegraphFor(this);
                    timer = currentWindup;
                    BeginWindup();
                }

                break;

            case FlagState.Windup:
                if (FacesBallDuringWindup)
                {
                    FaceBall();
                }

                timer -= dt;
                UpdateWindup(dt);
                if (timer <= 0f)
                {
                    State = FlagState.Attack;
                    animTime = 0f;
                    BeginAttack();
                }

                break;

            case FlagState.Attack:
                if (!UpdateAttack(dt))
                {
                    EndAttack();
                    State = FlagState.Idle;
                    timer = Random.Range(cooldown.x, cooldown.y);
                }

                break;
        }

        Animate();
    }

    private bool CanStartAttack()
    {
        if (Ball == null || Ball.IsFrozen || !Ball.isActiveAndEnabled)
        {
            return false;
        }

        return ((Vector2)Ball.transform.position - Muzzle).sqrMagnitude <= attackRange * attackRange;
    }

    protected virtual void FaceBall()
    {
        if (Ball == null)
        {
            return;
        }

        float dx = Ball.transform.position.x - transform.position.x;
        if (Mathf.Abs(dx) > 0.2f)
        {
            SetFacing(dx > 0f ? 1 : -1);
        }
    }

    /// <summary>
    /// Turn to face a shot going this way. Shots close to straight up or down keep the current
    /// facing (below <paramref name="deadZone"/> of horizontal), so the sprite doesn't flicker.
    /// </summary>
    protected void FaceTowards(Vector2 direction, float deadZone = 0.05f)
    {
        float x = direction.sqrMagnitude > 0.0001f ? direction.normalized.x : 0f;
        if (Mathf.Abs(x) > deadZone)
        {
            SetFacing(x > 0f ? 1 : -1);
        }
    }

    private void SetFacing(int facing)
    {
        Facing = facing;
        if (spriteRenderer != null)
        {
            spriteRenderer.flipX = Facing < 0;
        }
    }

    /// <summary>Frames to use instead of the default set for this state (null = the default).</summary>
    protected virtual Sprite[] FramesFor(FlagState state) => null;

    /// <summary>Keep turning to the ball during the telegraph (subclasses that lock their aim early turn themselves).</summary>
    protected virtual bool FacesBallDuringWindup => true;

    private void Animate()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        Sprite[] frames = idleFrames;
        float fps = idleFps;
        if (State == FlagState.Windup)
        {
            frames = windupFrames;
            fps = windupFps;
        }
        else if (State == FlagState.Attack)
        {
            frames = attackFrames;
            fps = attackFps;
        }

        frames = FramesFor(State) ?? frames;
        if (frames != null && frames.Length > 0)
        {
            spriteRenderer.sprite = frames[Mathf.FloorToInt(animTime * fps) % frames.Length];
        }
    }

    private void HandleDeath()
    {
        if (State != FlagState.Idle)
        {
            Cancel();
            State = FlagState.Idle;
        }

        if (deathFrames != null && deathFrames.Length > 0 && spriteRenderer != null)
        {
            SpriteFx.Spawn(deathFrames, transform.position, deathFps,
                           spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder, Facing < 0);
        }

        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(deathShake);
        gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ for subclasses

    protected virtual void BeginWindup() { }
    protected virtual void UpdateWindup(float dt) { }
    protected abstract void BeginAttack();
    /// <summary>Runs every frame of the attack; return false once it is over.</summary>
    protected abstract bool UpdateAttack(float dt);
    protected virtual void EndAttack() { }
    /// <summary>The attack was interrupted (frozen, killed or disabled): hide anything it shows.</summary>
    protected virtual void Cancel() { EndAttack(); }

    /// <summary>Solid scenery the attacks stop at: walls, rake gates, trees, windmills, bumpers.</summary>
    protected static ContactFilter2D WallFilter
    {
        get
        {
            if (!wallFilterReady)
            {
                wallFilter = new ContactFilter2D { useTriggers = false };
                wallFilter.SetLayerMask(LayerMask.GetMask("Wall"));
                wallFilterReady = true;
            }

            return wallFilter;
        }
    }

    /// <summary>Distance along <paramref name="direction"/> to the first wall, or <paramref name="max"/>.</summary>
    protected static float WallDistance(Vector2 from, Vector2 direction, float max)
    {
        int count = Physics2D.Raycast(from, direction, WallFilter, LineHits, max);
        return count > 0 ? LineHits[0].distance : max;
    }

    protected static bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        return distance < 0.001f || WallDistance(from, delta / distance, distance) >= distance;
    }

    protected Vector2 BallPosition => Ball != null ? Ball.Body.position : (Vector2)transform.position;

    /// <summary>Where to aim a shot: where the ball will be a moment from now (EnemyDifficulty.AimLead).</summary>
    protected Vector2 LeadBallPosition => Ball != null ? EnemyDifficulty.LeadTarget(Ball) : (Vector2)transform.position;

    protected float BallRadius
    {
        get
        {
            Collider2D c = Ball != null ? Ball.GetComponent<Collider2D>() : null;
            return c != null ? c.bounds.extents.x : 0.2f;
        }
    }
}
