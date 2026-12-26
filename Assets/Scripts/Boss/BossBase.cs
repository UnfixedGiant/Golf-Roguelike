using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What every boss shares (the Golf Cart, Tee Rex, ...). BossRoom builds one through BossCatalog
/// and listens to its events.
///  - Health and three phases: 100-67%, 67-33% and below 33% (the notches on BossBar).
///  - A phase change pauses the boss for transitionTime, and it can't be hurt meanwhile.
///  - Winter blessings slow it to no less than minStatusSpeed: bosses can't be frozen solid.
///  - Death runs the subclass's DeathSequence, which ends with CompleteDefeat (experience, OnDefeated).
/// Subclasses do their own moving and attacking in Tick, which only runs while the boss is active
/// (not changing phase, not dying).
/// </summary>
[RequireComponent(typeof(HealthController))]
public abstract class BossBase : MonoBehaviour
{
    [Header("Phases")]
    [SerializeField, Range(0f, 1f)] protected float phase2At = 2f / 3f;
    [SerializeField, Range(0f, 1f)] protected float phase3At = 1f / 3f;
    [Tooltip("Pause (and can't be hurt) while it changes phase.")]
    [SerializeField] protected float transitionTime = 1.1f;
    [Tooltip("Winter blessings slow it to no less than this (bosses can't be frozen solid).")]
    [SerializeField] protected float minStatusSpeed = 0.35f;
    [Tooltip("Invincibility after a hit from the ball (blessing damage ignores it).")]
    [SerializeField] protected float hitInvincibility = 0.3f;

    [Header("Contact")]
    [SerializeField] protected float contactCooldown = 0.6f;
    [Tooltip("How far outside its body the ball's centre still counts as touching it (about the ball's radius).")]
    [SerializeField] protected float contactReach = 0.3f;

    private static readonly RaycastHit2D[] SweepHits = new RaycastHit2D[8];

    /// <summary>Raised when it enters phase 2 or 3.</summary>
    public event Action<int> OnPhaseChanged;
    /// <summary>Raised once the defeat sequence has finished.</summary>
    public event Action OnDefeated;

    public HealthController Health { get; private set; }
    public int Phase { get; private set; } = 1;
    public bool Hard { get; private set; }
    public bool Transitioning { get; private set; }
    public bool IsDying { get; private set; }
    public bool IsDefeated { get; private set; }
    public virtual Vector2 Position => body != null ? body.position : (Vector2)transform.position;

    /// <summary>Its name on the boss bar and banners.</summary>
    public abstract string DisplayName { get; }
    public virtual string DefeatTitle => "BOSS BEATEN!";

    /// <summary>The banner for entering <paramref name="phase"/> (false: none).</summary>
    public virtual bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = subtitle = null;
        return false;
    }

    protected BossContext Context { get; private set; }
    protected RectInt Arena => Context.Arena;
    protected bool Ready { get; private set; }
    protected Ball ball;
    protected Rigidbody2D body;
    protected DamageFlash flash;
    /// <summary>Seconds of animation shown so far (each boss advances it, slower while chilled).</summary>
    protected float animTime;
    private SpriteRenderer[] bodyParts;

    private ExperienceController experience;
    private float transitionTimer;
    private int pendingPhase;
    private SpriteRenderer openingStars;
    private Vector3 openingStarsScale;
    private bool openingShown;
    private float openedAt;
    private float contactReadyAt;
    private float noBallDamageUntil;

    // ------------------------------------------------------------------ building

    /// <summary>An empty boss object on the Enemy layer, tagged Enemy.</summary>
    protected static GameObject NewBossObject(string name, Transform parent, Vector2 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.tag = "Enemy";
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0)
        {
            go.layer = enemyLayer;
        }

        return go;
    }

    protected static SpriteRenderer NewRenderer(string name, Transform parent, string layer, int order, Material material)
    {
        SpriteRenderer renderer = SpriteAnim.NewSprite(name, parent, layer, order);
        if (material != null)
        {
            renderer.sharedMaterial = material;
        }

        return renderer;
    }

    /// <summary>A hidden sprite that belongs to the arena, not to the boss's body.</summary>
    protected SpriteRenderer NewProp(string name, string layer, int order)
    {
        SpriteRenderer renderer = NewRenderer(name, Context.PropRoot, layer, order, null);
        renderer.enabled = false;
        return renderer;
    }

    protected static Sprite Find(string name) => BossArt.Default.Find(name);
    protected static Sprite[] Frames(string prefix) => BossArt.Default.Frames(prefix);

    /// <summary>The frame of a looping animation to show now, or null if there's no such animation.</summary>
    protected Sprite Frame(string prefix, float fps)
    {
        Sprite[] frames = Frames(prefix);
        return frames != null ? frames[Mathf.FloorToInt(animTime * fps) % frames.Length] : null;
    }

    /// <summary>The sprites that are the boss itself (not its effects, such as the cart's ram lane), for <see cref="TryGetBodyBounds"/>.</summary>
    protected void SetBodyParts(params SpriteRenderer[] parts)
    {
        bodyParts = parts;
    }

    /// <summary>
    /// The world bounds of the boss's visible body sprites (the HUD fades the scorecard while it
    /// covers them). False while nothing of it is drawn, such as the Gopher Queen underground.
    /// </summary>
    public bool TryGetBodyBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        if (bodyParts == null)
        {
            return false;
        }

        foreach (SpriteRenderer part in bodyParts)
        {
            if (part == null || !part.enabled || part.sprite == null || !part.gameObject.activeInHierarchy)
            {
                continue;
            }

            if (any)
            {
                bounds.Encapsulate(part.bounds);
            }
            else
            {
                bounds = part.bounds;
                any = true;
            }
        }

        return any;
    }

    protected static Rigidbody2D AddKinematicBody(GameObject go)
    {
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        return rb;
    }

    /// <summary>
    /// Health, invincibility and the hit flash. Add these after the renderers (DamageFlash's Awake
    /// collects them) and before the boss script itself.
    /// </summary>
    protected static void AddHealthParts(GameObject go, float maxHealth)
    {
        HealthController health = go.AddComponent<HealthController>();
        if (health.OnDeath == null) health.OnDeath = new UnityEngine.Events.UnityEvent();
        if (health.OnDamaged == null) health.OnDamaged = new UnityEngine.Events.UnityEvent();
        health.IncreaseMaximumHealth(maxHealth);
        go.AddComponent<InvinController>();
        go.AddComponent<DamageFlash>();
    }

    /// <summary>Start the boss: call once its own fields are set (it's built active, so Awake has already run).</summary>
    protected void InitBoss(BossContext context)
    {
        Context = context;
        Hard = context.Hard;
        Health = GetComponent<HealthController>();
        body = GetComponent<Rigidbody2D>();
        flash = GetComponent<DamageFlash>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();

        Health.OnDamaged.AddListener(HandleDamaged);
        Health.OnDeath.AddListener(HandleDeath);
        if (TryGetComponent(out InvinController invincibility))
        {
            Health.OnDamaged.AddListener(() => invincibility.StartInvin(hitInvincibility));
        }

        Health.DamageFilters.Add(damage => Transitioning || IsDying || IsDefeated || BlocksDamage ? 0f : damage);
        Ready = true;
    }

    // ------------------------------------------------------------------ openings

    /// <summary>
    /// Dizzy stars over the boss while <see cref="ShowsOpening"/> is true: the same stars Tee Rex and
    /// the Golf Cart show when stunned, so across every boss "stars = hit it now". They pop in a
    /// little big when the opening starts, so the moment reads. Call it again to move them.
    /// </summary>
    protected void AddOpeningStars(Vector2 localPosition, float scale)
    {
        if (openingStars == null)
        {
            openingStars = NewRenderer("Opening Stars", transform, "Ability", 1, null);
        }

        openingStars.transform.localPosition = localPosition;
        openingStarsScale = Vector3.one * scale;
        openingStars.transform.localScale = openingStarsScale;
        openingStars.enabled = false;
    }

    /// <summary>Its opening: ball hits land in full (see AddOpeningStars). Never shown while changing phase or dying.</summary>
    protected virtual bool ShowsOpening => false;

    protected virtual void LateUpdate()
    {
        if (openingStars == null)
        {
            return;
        }

        bool show = Ready && ShowsOpening && !Transitioning && !IsDying && !IsDefeated;
        if (show && !openingShown)
        {
            openedAt = Time.time;
        }

        openingShown = show;
        openingStars.enabled = show;
        if (!show)
        {
            return;
        }

        openingStars.Loop(Frames("Stars"), Time.time, 10f);

        float pop = Mathf.Clamp01((Time.time - openedAt) / 0.18f);
        openingStars.transform.localScale = openingStarsScale * Mathf.Lerp(1.5f, 1f, pop);
    }

    // ------------------------------------------------------------------ loop

    /// <summary>Extra moments it can't be hurt (its intro, just after knocking the ball away, mid-air...).</summary>
    protected virtual bool BlocksDamage => false;

    /// <summary>1, or slower while chilled, never below minStatusSpeed.</summary>
    protected float StatusSpeed => Mathf.Max(minStatusSpeed, EnemyStatus.SpeedOf(this));

    /// <summary>One physics step of behaviour, already scaled by StatusSpeed. Not called while changing phase or dying.</summary>
    protected abstract void Tick(float dt);

    /// <summary>After every physics step, phase changes included (contact checks go here).</summary>
    protected virtual void AfterTick() { }

    protected virtual void FixedUpdate()
    {
        if (!Ready || IsDying || IsDefeated)
        {
            return;
        }

        float dt = Time.fixedDeltaTime * StatusSpeed;
        if (Transitioning)
        {
            transitionTimer -= dt;
            if (transitionTimer <= 0f)
            {
                FinishTransition();
            }
        }
        else
        {
            Tick(dt);
        }

        AfterTick();
    }

    protected bool BallInPlay()
    {
        return ball != null && !ball.IsFrozen && ball.isActiveAndEnabled;
    }

    /// <summary>In play and on the ground: something the boss can hit.</summary>
    protected bool BallInReach() => BallInPlay() && !ball.IsAirborne;

    protected Vector2 BallPosition => ball != null ? ball.Body.position : Arena.center;

    protected Vector2 ClampToArena(Vector2 point, float margin)
    {
        return new Vector2(Mathf.Clamp(point.x, Arena.xMin + margin, Arena.xMax - margin),
                           Mathf.Clamp(point.y, Arena.yMin + margin, Arena.yMax - margin));
    }

    /// <summary>
    /// How far the body can move along <paramref name="direction"/> (up to <paramref name="distance"/>)
    /// before its colliders meet a wall, gate or solid prop.
    /// </summary>
    protected float FreeDistance(Vector2 direction, float distance)
    {
        const float skin = 0.03f;
        float allowed = distance;
        int count = body.Cast(direction, Geometry.WallFilter, SweepHits, distance + skin);
        for (int i = 0; i < count; i++)
        {
            allowed = Mathf.Min(allowed, SweepHits[i].distance - skin);
        }

        return Mathf.Max(0f, allowed);
    }

    /// <summary>Move the body, stopping short of walls. False if it was blocked.</summary>
    protected bool Sweep(Vector2 direction, float distance)
    {
        if (direction.sqrMagnitude < 0.0001f || distance <= 0f)
        {
            return true;
        }

        direction.Normalize();
        float allowed = FreeDistance(direction, distance);
        body.MovePosition(body.position + direction * allowed);
        return allowed >= distance - 0.001f;
    }

    // ------------------------------------------------------------------ touching the ball

    /// <summary>The middle of its body.</summary>
    protected virtual Vector2 Centre => body.position;

    /// <summary>It could knock the ball now: not frozen, and not for a moment after the last time.</summary>
    protected bool CanTouchBall => BallInReach() && Time.time >= contactReadyAt && !EnemyStatus.IsFrozenNow(this);

    /// <summary>The ball it has just knocked away can't hurt it: the knock is fast enough to count as a hit while they still touch.</summary>
    protected bool JustKnockedBall => Time.time < noBallDamageUntil;

    /// <summary>The ball is fast enough to bowl through a bump unhurt.</summary>
    protected bool BallOverpowers()
    {
        PlayerDamage attacker = ball.GetComponentInChildren<PlayerDamage>();
        return attacker != null && attacker.Overpowers(Health);
    }

    /// <summary>The way from it to the ball, or to the side of <paramref name="forward"/> if it was hit head-on, or it just gets run over again.</summary>
    protected Vector2 AsideFrom(Vector2 forward)
    {
        Vector2 away = ball.Body.position - Centre;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : forward;
        if (Vector2.Dot(away, forward) <= 0.5f)
        {
            return away;
        }

        Vector2 side = Vector2.Perpendicular(forward);
        float sign = Vector2.Dot(away, side);
        if (Mathf.Abs(sign) < 0.05f)
        {
            sign = UnityEngine.Random.value < 0.5f ? -1f : 1f;
        }

        return (forward + side * Mathf.Sign(sign) * 1.6f).normalized;
    }

    protected void KnockBall(Vector2 velocity, float damage, bool heavy)
    {
        contactReadyAt = Time.time + contactCooldown;
        noBallDamageUntil = Time.time + 0.3f;
        ball.Body.velocity = velocity;
        if (ball.TryGetComponent(out HealthController ballHealth) && ballHealth.TakeDamage(damage))
        {
            GameFeel.HitStop(heavy ? 0.07f : 0.04f);
        }

        GameFeel.Shake(heavy ? 0.4f : 0.2f);
    }

    // ------------------------------------------------------------------ the lane it will charge down

    protected SpriteRenderer NewLane()
    {
        SpriteRenderer lane = NewRenderer("Lane", transform, "Ground", 7, null);
        lane.sprite = Find("CartLane");
        lane.enabled = false;
        return lane;
    }

    /// <summary>From <paramref name="from"/> to the wall it will hit along <paramref name="aim"/>.</summary>
    protected void PlaceLane(SpriteRenderer lane, Vector2 from, Vector2 aim, float width)
    {
        Transform t = lane.transform;
        t.SetPositionAndRotation(from, Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, aim)));
        t.localScale = new Vector3(FreeDistance(aim, 30f) * 16f, width, 1f);
    }

    /// <summary>Pulse the warning, brighter once the aim has locked.</summary>
    protected void PulseLane(SpriteRenderer lane, bool locked)
    {
        lane.color = new Color(1f, 1f, 1f, (locked ? 1f : 0.75f) * (0.85f + 0.15f * Mathf.Sin(animTime * 30f)));
    }

    // ------------------------------------------------------------------ phases

    private void HandleDamaged()
    {
        if (IsDying || IsDefeated)
        {
            return;
        }

        float left = Health.RemainingHealthPercentage;
        int target = left <= phase3At ? 3 : (left <= phase2At ? 2 : 1);
        if (target > Phase && !Transitioning)
        {
            BeginTransition(target);
        }
    }

    /// <summary>
    /// The finale's survivor: its partner has fallen, so it jumps straight to phase 3 (with the
    /// usual pause, unhurt, and no healing). False if it's already there, or going there, or done.
    /// </summary>
    public bool Enrage()
    {
        if (!Ready || IsDying || IsDefeated || Phase >= 3 || (Transitioning && pendingPhase >= 3))
        {
            return false;
        }

        BeginTransition(3);
        return true;
    }

    private void BeginTransition(int target)
    {
        pendingPhase = target;
        Transitioning = true;
        transitionTimer = transitionTime;
        GameFeel.Shake(0.35f);
        flash.Flash();

        OnTransitionStarted(target);
    }

    /// <summary>It has started changing to <paramref name="phase"/>: drop whatever it was doing.</summary>
    protected virtual void OnTransitionStarted(int phase) { }

    /// <summary>It is now in <paramref name="phase"/> (coming from <paramref name="previous"/>).</summary>
    protected abstract void OnPhaseEntered(int phase, int previous);

    private void FinishTransition()
    {
        int previous = Phase;
        Phase = pendingPhase;
        Transitioning = false;
        OnPhaseEntered(Phase, previous);
        OnPhaseChanged?.Invoke(Phase);
    }

    // ------------------------------------------------------------------ defeat

    private void HandleDeath()
    {
        if (IsDying || IsDefeated)
        {
            return;
        }

        IsDying = true;
        Transitioning = false;
        StartCoroutine(DeathSequence());
    }

    /// <summary>Its death animation. Must end by calling CompleteDefeat.</summary>
    protected abstract IEnumerator DeathSequence();

    /// <summary>The start of a defeat: it shudders and flashes, on its <paramref name="dying"/> sprite.</summary>
    protected IEnumerator Shudder(SpriteRenderer sr, Sprite dying)
    {
        sr.sprite = dying;
        for (int i = 0; i < 6; i++)
        {
            sr.transform.localPosition = new Vector3(i % 2 == 0 ? -0.06f : 0.06f, 0f, 0f);
            flash.Flash();
            GameFeel.Shake(0.12f);
            yield return new WaitForSeconds(0.12f);
        }

        sr.transform.localPosition = Vector3.zero;
    }

    /// <summary>A piece knocked off in the defeat flies in an arc, spinning, and lands at <paramref name="to"/>, where it stays.</summary>
    protected static IEnumerator Toss(SpriteRenderer piece, Vector2 from, Vector2 to, float seconds, float height, float spin, float restAngle)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            piece.transform.SetPositionAndRotation(Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * height, Quaternion.Euler(0f, 0f, k * spin));
            yield return null;
        }

        piece.transform.SetPositionAndRotation(to, Quaternion.Euler(0f, 0f, restAngle));
    }

    /// <summary>The enemies it called go down with it.</summary>
    protected void WipeMinions(List<HealthController> minions)
    {
        foreach (HealthController minion in minions)
        {
            if (minion != null && !minion.IsDead && minion.gameObject.activeInHierarchy)
            {
                SpriteFx.Spawn(Context.SpawnFrames, minion.transform.position, 12f, "Enemy", 5);
                minion.gameObject.SetActive(false);
            }
        }

        minions.Clear();
    }

    /// <summary>Give the experience and tell the arena it's over.</summary>
    protected void CompleteDefeat()
    {
        IsDefeated = true;
        if (experience != null)
        {
            experience.AddExperience(Context != null ? Context.Experience : 100f);
        }

        OnDefeated?.Invoke();
    }
}
