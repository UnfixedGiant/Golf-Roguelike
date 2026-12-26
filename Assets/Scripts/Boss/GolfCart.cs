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
/// Winter blessings only slow it down: bosses can't be frozen solid (BossBase).
/// </summary>
public class GolfCart : DrivingBoss
{
    private enum Mode { Intro, Drive, Chase, Rev, Ram, Stunned, Recover, Dying, Dead }

    public const string CartName = "THE GOLF CART";

    public override string DisplayName => CartName;
    public override string DefeatTitle => "CART WRECKED!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "THE CADDIE HOPS OFF!" : "IT'S REVVING UP!";
        subtitle = phase >= 3 ? "IT CALLS IN TEES" : "WATCH FOR THE RED LANE";
        return phase >= 2;
    }

    [Header("Laps")]
    [Tooltip("The lap runs this far in from the arena walls.")]
    [SerializeField] private float lapInset = 2.6f;
    [SerializeField] private float introTime = 1.1f;

    [Header("Chase (phase 1)")]
    [SerializeField] private Vector2 chaseEvery = new Vector2(4.5f, 6.5f);
    [SerializeField] private float chaseTime = 1.4f;
    [SerializeField] private float chaseSpeed = 6f;

    [Header("Mines")]
    [SerializeField] private float mineInterval = 1.15f;
    [SerializeField] private int maxMines = 6;
    [SerializeField] private float mineArmTime = 0.7f;
    [SerializeField] private float mineFuse = 0.45f;
    [SerializeField] private float mineTriggerRadius = 0.9f;
    [SerializeField] private float mineBlastRadius = 1.3f;
    [SerializeField] private float mineDamage = 10f;
    [Tooltip("The ball rolling this close to an armed mine sets it off at once (no fuse).")]
    [SerializeField] private float mineContactRadius = 0.5f;
    [SerializeField] private float mineLife = 10f;

    [Header("Ram (phase 2+)")]
    [Tooltip("Time on laps between rams (random in this range).")]
    [SerializeField] private Vector2 lapsBetweenRams = new Vector2(2.2f, 3.4f);
    [SerializeField] private float revTime = 0.95f;
    [Tooltip("The aim stops tracking the ball for this last part of the rev.")]
    [SerializeField] private float aimLockTime = 0.3f;
    [SerializeField] private float ramSpeed = 20f;
    [SerializeField] private float ramDamage = 22f;
    [SerializeField] private float ramKnockback = 10f;
    [SerializeField] private float stunTime = 2.5f;
    [SerializeField] private float recoverTime = 0.35f;
    [SerializeField] private float recoverSpeed = 3f;

    [Header("Contact")]
    [SerializeField] private float contactDamage = 10f;
    [SerializeField] private float contactKnockback = 6f;

    [Header("Phase 3")]
    [Tooltip("Phase 3 is this much faster again.")]
    [SerializeField] private float phase3SpeedUp = 1.15f;

    [Header("Caddie (phase 3)")]
    [SerializeField] private float caddieHealth = 60f;
    [SerializeField] private float summonEvery = 6f;
    [SerializeField] private int teesPerSummon = 2;
    [SerializeField] private int maxTees = 3;

    private static readonly Collider2D[] Overlaps = new Collider2D[4];

    private SpriteRenderer rider;
    private SpriteRenderer stars;

    private RectInt arena;
    private ObstaclePlan obstacles;
    private Transform propRoot;
    private GameObject teePrefab;
    private Sprite[] spawnFrames;
    private float teeHealthMultiplier = 1f;
    private float caddieHealthScale = 1f;
    private Caddie caddie;

    private Mode mode = Mode.Intro;
    private float timer;
    private float mineTimer;
    private float chaseTimer;
    private float lapTimer;

    /// <summary>
    /// Build the cart at <paramref name="position"/> inside the context's arena. The hard version
    /// (hole 18) is faster, rams from the start and has its caddie hop off sooner.
    /// </summary>
    public static GolfCart Create(BossContext context, Vector2 position)
    {
        bool hard = context.Hard;
        // Built active, parts first: DamageFlash's Awake needs the health and renderers in place,
        // and GolfCart (added last) starts in Init once its fields are set.
        GameObject go = NewBossObject(hard ? "Golf Cart (hard)" : "Golf Cart", context.PropRoot, position);

        Material flashMaterial = BossArt.Default.flashMaterial;
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer rider = NewRenderer("Caddie (riding)", sr.transform, "Enemy", 2, flashMaterial);
        SpriteRenderer stars = NewRenderer("Dizzy Stars", go.transform, "Ability", 1, null);
        stars.transform.localPosition = new Vector3(0f, 2.25f, 0f);
        stars.transform.localScale = Vector3.one * 1.75f;
        stars.enabled = false;

        AddKinematicBody(go);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(1.8f, 1.05f);
        AddHealthParts(go, context.Health);

        GolfCart cart = go.AddComponent<GolfCart>();
        cart.arena = context.Arena;
        cart.obstacles = context.Obstacles;
        cart.propRoot = context.PropRoot;
        cart.teePrefab = context.TeePrefab;
        cart.spawnFrames = context.SpawnFrames;
        cart.teeHealthMultiplier = context.TeeHealthMultiplier;
        cart.caddieHealthScale = context.BossHealthScale;
        cart.rider = rider;
        cart.stars = stars;
        if (hard)
        {
            cart.ApplyHardMode();
        }

        cart.SetBodyParts(sr, rider);
        cart.Init(context, sr, box);
        return cart;
    }

    private void ApplyHardMode()
    {
        driveSpeed *= 1.3f;
        chaseSpeed *= 1.3f;
        ramSpeed *= 1.3f;
        turnRate *= 1.3f;
        revTime *= 0.8f;
        stunTime *= 0.8f;
        mineInterval *= 0.7f;
        maxMines = 13;
        ramDamage = 24f;
        contactDamage = 11f;
        mineDamage = 15f;
        caddieHealth = 90f;
        maxTees = 4;
        summonEvery = 5f;
    }

    private void Init(BossContext context, SpriteRenderer bodySprite, BoxCollider2D bodyBox)
    {
        InitDriving(context, bodySprite, bodyBox);
        mode = Mode.Intro;
        timer = introTime;
        mineTimer = mineInterval;
        chaseTimer = UnityEngine.Random.Range(chaseEvery.x, chaseEvery.y);
        lapTimer = RandomLapTime() * 1.5f;
        Animate();
    }

    protected override Vector2[] BuildLap()
    {
        float x0 = arena.xMin + lapInset, x1 = arena.xMax - lapInset;
        float y0 = arena.yMin + lapInset, y1 = arena.yMax - lapInset;
        return new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
    }

    // ------------------------------------------------------------------ behaviour

    /// <summary>Can't be hurt during its intro, or by the ball it has just knocked away. Phase changes: BossBase.</summary>
    protected override bool BlocksDamage => mode == Mode.Intro || JustKnockedBall;

    private float PhaseSpeed => Phase >= 3 ? phase3SpeedUp : 1f;
    private bool Rams => Phase >= 2 || Hard;

    protected override void Tick(float dt)
    {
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
                DriveLap(driveSpeed * PhaseSpeed, dt);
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
                    DropMines(dt);
                    if (!moved || timer <= 0f || toBall.sqrMagnitude < 0.25f)
                    {
                        ResumeLaps();
                    }

                    break;
                }

            case Mode.Rev:
                if (timer > aimLockTime)
                {
                    AimAtBall();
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
        }
    }

    protected override void AfterTick()
    {
        CheckBallContact();
    }

    private void Update()
    {
        if (!Ready || mode == Mode.Dead)
        {
            return;
        }

        animTime += Time.deltaTime * StatusSpeed;
        if (lane.enabled)
        {
            PulseLane(lane, timer <= aimLockTime);
        }

        if (stars.enabled)
        {
            stars.Loop(Frames("Stars"), animTime, 10f);
        }

        Animate();
    }

    private void ResumeLaps()
    {
        mode = Mode.Drive;
        RejoinLap();
        chaseTimer = UnityEngine.Random.Range(chaseEvery.x, chaseEvery.y);
        lapTimer = RandomLapTime();
    }

    private float RandomLapTime()
    {
        float t = UnityEngine.Random.Range(lapsBetweenRams.x, lapsBetweenRams.y);
        return Phase < 2 ? t * 1.6f : t; // the hard cart's phase-1 rams come less often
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
        if (Physics2D.OverlapCircle(spot, 0.25f, Geometry.WallFilter, Overlaps) > 0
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
        aim = heading;
        AimAtBall();
        lane.enabled = true;
        UpdateLane();
    }

    private void Crash()
    {
        mode = Mode.Stunned;
        timer = stunTime;
        stars.enabled = true;
        CrashFx();
    }

    // ------------------------------------------------------------------ damage and phases

    private void CheckBallContact()
    {
        bool ramming = mode == Mode.Ram;
        if (mode == Mode.Intro || mode == Mode.Stunned || Transitioning
            || !TouchesBall(ramming ? aim * (ramSpeed * PhaseSpeed * StatusSpeed * Time.fixedDeltaTime) : Vector2.zero))
        {
            return;
        }

        // A ram always hurts (it's the telegraphed attack), head-on or not. Otherwise the ball only
        // escapes the bump by hitting the cart fast enough to bowl through.
        if (ramming)
        {
            KnockBall(AsideFrom(aim) * ramKnockback, ramDamage, true);
        }
        else if (!BallOverpowers())
        {
            Vector2 away = (ball.Body.position - body.position).normalized;
            KnockBall((away != Vector2.zero ? away : -heading) * contactKnockback, contactDamage, false);
        }
    }

    protected override void OnTransitionStarted(int phase)
    {
        lane.enabled = false;
        stars.enabled = false;
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        if (phase >= 3 && previous < 3)
        {
            ReleaseCaddie(); // the caddie hops off
        }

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
        caddie = Caddie.Create(propRoot, from, landing, caddieHealth * caddieHealthScale, facing < 0, teePrefab, spawnFrames,
                               teeHealthMultiplier, arena, obstacles, summonEvery, teesPerSummon, maxTees,
                               () => Position);
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        lane.enabled = false;
        stars.enabled = false;
        if (caddie != null)
        {
            caddie.Wipe();
        }

        CartMine.DefuseAll(Frames("Dust-Sheet_"));

        yield return Blasts();

        mode = Mode.Dead;
        rider.enabled = false;
        LeaveWreck("Cart_Wreck0");
    }

    // ------------------------------------------------------------------ visuals

    private void Animate()
    {
        if (mode == Mode.Dead)
        {
            return;
        }

        string pose;
        float fps;
        switch (Transitioning ? Mode.Intro : mode)
        {
            case Mode.Intro:
            case Mode.Rev:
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

        ShowPose("Cart_", pose, fps);

        if (rider.enabled)
        {
            Sprite[] riding = Frames("Caddie_Idle");
            rider.Loop(riding, animTime, 3f);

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
}
