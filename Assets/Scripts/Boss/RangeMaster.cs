using System.Collections;
using UnityEngine;

/// <summary>
/// The Range Master (Phase 8c enemy boss, built from the ball machine): a big range-ball dispenser
/// riding a circular track round the middle of its arena. Between patterns it drifts round the
/// track, away from the ball, then turns its fire on the ball wherever it is: there's nowhere
/// behind it to hide. Its patterns are bullet-hell-lite volleys of range balls (RangeBall).
///   1. Fans of 5 balls and aimed bursts of 3; between them it stops to refill its hopper.
///   2. (below 2/3 HP) Spirals (two arms turning round it) and rings: it runs a lap of the track
///      laying balls with one gap, then the whole ring rolls in through the middle and out the
///      other side, so the gap is a lane across the arena. The balls it fires stay on the floor
///      for 4 s afterwards as rolling obstacles.
///   3. (below 1/3 HP) Red hot: no more refills, its patterns speed up, and every 8 s of firing it
///      overheats: its vents open and it stops for 2.5 s, taking double damage.
/// Openings: ball hits only do half damage while it fires, full while it refills, double while it
/// overheats (blessings hit in full, double too while it overheats). Its cabinet is solid: the ball
/// bounces off it, and a ball in its way on the track gets rammed.
/// BossBase handles phases, freezing and the defeat.
/// </summary>
public class RangeMaster : BossBase
{
    private enum Mode { Intro, Slide, Windup, Fan, Burst, Spiral, RingRun, RingWait, Reload, Overheat, Dying, Dead }
    private enum Pattern { Fan, Burst, Spiral, Ring, Reload }

    public const string BossName = "THE RANGE MASTER";
    /// <summary>The track's radius in tiles (the RangeRing sprite is drawn to match).</summary>
    public const float RingRadius = 4.5f;

    public override string DisplayName => BossName;
    public override string DefeatTitle => "RANGE CLOSED!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "OVERHEATING!" : "SPIRALS!";
        subtitle = phase >= 3 ? "HIT IT WHILE THE VENTS ARE OPEN" : "AND RINGS: FIND THE GAP";
        return phase >= 2;
    }

    private static readonly Pattern[] Phase1Cycle = { Pattern.Fan, Pattern.Burst, Pattern.Reload, Pattern.Burst, Pattern.Fan, Pattern.Reload };
    private static readonly Pattern[] Phase2Cycle = { Pattern.Spiral, Pattern.Fan, Pattern.Reload, Pattern.Ring, Pattern.Burst, Pattern.Reload };
    private static readonly Pattern[] Phase3Cycle = { Pattern.Spiral, Pattern.Ring, Pattern.Fan, Pattern.Burst };

    [Header("Track")]
    [Tooltip("How fast it drifts round the track between patterns (u/s).")]
    [SerializeField] private float slideSpeed = 3.5f;
    [Tooltip("It stops drifting after this long and fires from where it is.")]
    [SerializeField] private float maxSlideTime = 1.2f;
    [Tooltip("It heads for the point of the track opposite the ball, give or take this many degrees.")]
    [SerializeField] private float slideJitter = 40f;

    [Header("Wind-up (the telegraph before each pattern)")]
    [SerializeField] private float windupTime = 0.6f;

    [Header("Fan (phase 1+)")]
    [SerializeField] private int fanBalls = 5;
    [Tooltip("Degrees between neighbouring balls of a fan.")]
    [SerializeField] private float fanSpread = 16f;
    [SerializeField] private int fanVolleys = 2;
    [SerializeField] private float fanGap = 0.4f;
    [SerializeField] private float fanSpeed = 6f;
    [SerializeField] private float fanDamage = 8f;

    [Header("Aimed burst (phase 1+)")]
    [SerializeField] private int burstBalls = 3;
    [SerializeField] private float burstGap = 0.12f;
    [SerializeField] private float burstSpeed = 9f;
    [SerializeField] private float burstDamage = 10f;

    [Header("Spiral (phase 2+)")]
    [Tooltip("Two arms on opposite sides of it, turning this fast (degrees/s).")]
    [SerializeField] private float spiralTurn = 150f;
    [SerializeField] private float spiralTime = 2.4f;
    [SerializeField] private float spiralInterval = 0.15f;
    [SerializeField] private float spiralSpeed = 5f;
    [SerializeField] private float spiralDamage = 7f;

    [Header("Ring (phase 2+)")]
    [Tooltip("It runs a lap of the track this fast, laying the ring.")]
    [SerializeField] private float ringLaySpeed = 9f;
    [Tooltip("Tiles of track between the ring's balls.")]
    [SerializeField] private float ringSpacing = 0.7f;
    [Tooltip("The gap's length along the track (tiles).")]
    [SerializeField] private float ringGap = 2.6f;
    [Tooltip("The whole ring waits this long after its last ball, then rolls in through the middle and out the other side.")]
    [SerializeField] private float ringPause = 0.35f;
    [SerializeField] private float ringSpeed = 3.5f;
    [SerializeField] private float ringDamage = 10f;

    [Header("Range balls")]
    [SerializeField] private float ballLife = 3.2f;
    [SerializeField] private int ballBounces = 1;
    [Tooltip("From phase 2, fired balls stay on the floor this long once their flight is over.")]
    [SerializeField] private float lingerTime = 4f;

    [Header("Openings")]
    [Tooltip("Refilling the hopper (phases 1-2): ball hits land in full.")]
    [SerializeField] private float reloadTime = 1.8f;
    [Tooltip("Ball hits while it fires deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;
    [Tooltip("Phase 3: it overheats after this many seconds of firing...")]
    [SerializeField] private float overheatEvery = 8f;
    [Tooltip("...and stops this long with its vents open...")]
    [SerializeField] private float overheatTime = 2.5f;
    [Tooltip("...taking this much damage from everything.")]
    [SerializeField] private float overheatDamage = 2f;
    [Tooltip("Phase 3 patterns run this much faster (and its balls fly 15% faster).")]
    [SerializeField] private float enragedPace = 1.25f;

    [Header("Body")]
    [SerializeField] private float introTime = 1.2f;
    [Tooltip("A ball in its way on the track is rammed for this much.")]
    [SerializeField] private float ramDamage = 10f;
    [SerializeField] private float ramCooldown = 0.8f;
    [Tooltip("Only a ball slower than this gets rammed (u/s).")]
    [SerializeField] private float ramMaxBallSpeed = 4f;

    private const float PixelsPerUnit = 16f;
    /// <summary>The solid cabinet (with the chute and the hopper's base), relative to the boss's position on the track.</summary>
    private static readonly Vector2 CabinetOffset = new Vector2(0f, -0.05f);
    private static readonly Vector2 CabinetSize = new Vector2(2.3f, 1.8f);
    /// <summary>Where ball hits and blessings land: a little bigger than the cabinet.</summary>
    private static readonly Vector2 HitOffset = new Vector2(0f, -0.05f);
    private static readonly Vector2 HitSize = new Vector2(2.6f, 2.1f);
    /// <summary>Balls leave this far outside the solid cabinet (so they don't hit it).</summary>
    private const float MuzzleClearance = 0.2f;
    private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[4];

    private BossArt art;
    private SpriteRenderer machine;
    private SpriteRenderer aim;
    private BoxCollider2D hitBox;
    private HealthController ballHealth;
    private float ballRadius = 0.2f;

    private Mode mode = Mode.Intro;
    private Pattern[] cycle = Phase1Cycle;
    private int stepIndex = -1;
    private Pattern pattern;
    private float timer;
    private float animTime;
    private float hurtUntil;
    private float lastShotAt = -1f;
    private float rammedAt = -10f;
    private float heat;
    /// <summary>Where it moved this step (for the ram).</summary>
    private Vector2 moved;

    /// <summary>Its place on the track, in degrees round the centre (0 = right, 90 = top).</summary>
    private float trackAngle;
    private float slideTarget;
    private int volleysLeft;
    private int burstLeft;
    private float aimAngle;
    private float spiralClock;
    private float spiralNext;
    private float spiralBase;
    private float ringDirection;
    private float ringTravelled;
    private float ringSinceDrop;
    private float ringGapAt;

    /// <summary>The middle of the track: the arena's middle (its side of the arena in the finale).</summary>
    public static Vector2 RingCentre(BossContext context) => context.Anchor;

    /// <summary>It appears on the right of the track, the far side from the arena's door.</summary>
    public static Vector2 SpawnPoint(Vector2 ringCentre) => ringCentre + Vector2.right * RingRadius;

    public static RangeMaster Create(BossContext context, Vector2 position)
    {
        BossArt art = BossArt.Default;
        BuildTrack(context, art);

        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("The Range Master", context.PropRoot, position);
        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer machine = NewRenderer("Machine", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer aim = NewRenderer("Aim Line", go.transform, "Ability", 4, null);
        aim.enabled = false;

        AddKinematicBody(go);
        BoxCollider2D hitBox = go.AddComponent<BoxCollider2D>();
        hitBox.offset = HitOffset;
        hitBox.size = HitSize;

        // The cabinet is solid (it rides along with the body, and stays after the defeat): the ball
        // bounces off it.
        GameObject cabinet = new GameObject("Cabinet");
        cabinet.transform.SetParent(go.transform, false);
        ObstacleUtil.MakeSolid(cabinet);
        BoxCollider2D solid = cabinet.AddComponent<BoxCollider2D>();
        solid.offset = CabinetOffset;
        solid.size = CabinetSize;

        AddHealthParts(go, context.Health);
        RangeMaster boss = go.AddComponent<RangeMaster>();
        boss.art = art;
        boss.machine = machine;
        boss.aim = aim;
        boss.hitBox = hitBox;
        boss.Init(context, position);
        return boss;
    }

    /// <summary>The circular track round the arena's middle (scenery: it stays after the fight).</summary>
    private static void BuildTrack(BossContext context, BossArt art)
    {
        Sprite sprite = art != null ? art.Find("RangeRing") : null;
        if (sprite == null)
        {
            return;
        }

        GameObject track = new GameObject("Range Track");
        track.transform.SetParent(context.PropRoot, false);
        track.transform.position = RingCentre(context);
        SpriteRenderer sr = track.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, 1);
    }

    private void Init(BossContext context, Vector2 position)
    {
        InitBoss(context);
        Vector2 fromCentre = position - RingCentre(Context);
        trackAngle = fromCentre.sqrMagnitude > 0.01f ? Mathf.Atan2(fromCentre.y, fromCentre.x) * Mathf.Rad2Deg : 0f;
        body.position = TrackPoint(trackAngle);
        transform.position = body.position;

        Health.DamageFilters.Add(damage =>
        {
            if (mode == Mode.Overheat)
            {
                return damage * overheatDamage;
            }

            return Health.TakingBlessingDamage || mode == Mode.Reload ? damage : damage * guardedDamage;
        });
        Health.OnDamaged.AddListener(() =>
        {
            if (!Health.TakingBlessingDamage)
            {
                hurtUntil = Time.time + 0.25f;
            }
        });

        if (ball != null)
        {
            ballHealth = ball.GetComponent<HealthController>();
            Collider2D ballCollider = ball.GetComponent<Collider2D>();
            if (ballCollider != null)
            {
                ballRadius = ballCollider.bounds.extents.x;
            }
        }

        mode = Mode.Intro;
        timer = introTime;
        heat = overheatEvery;
        Animate();
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;
    private float Pace => Enraged ? enragedPace : 1f;
    private float BallSpeedScale => Enraged ? 1.15f : 1f;
    /// <summary>Refilling or overheating: ball hits land in full (or double).</summary>
    public bool IsOpen => mode == Mode.Reload || mode == Mode.Overheat;
    /// <summary>Overheating, vents open (phase 3).</summary>
    public bool IsOverheating => mode == Mode.Overheat;
    private Vector2 Centre => RingCentre(Context);
    private Vector2 CabinetCentre => body.position + CabinetOffset;
    private float LingerFor => Phase >= 2 ? lingerTime : 0f;
    /// <summary>Degrees of track per tile.</summary>
    private static float DegreesPerTile => Mathf.Rad2Deg / RingRadius;

    protected override bool BlocksDamage => mode == Mode.Intro;

    protected override void Tick(float dt)
    {
        timer -= dt;
        if (Enraged && mode != Mode.Overheat && mode != Mode.Intro)
        {
            heat -= dt;
            if (heat <= 0f)
            {
                BeginOverheat();
                return;
            }
        }

        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    NextPattern();
                }

                break;

            case Mode.Slide:
                TickSlide(dt);
                break;

            case Mode.Windup:
                TickWindup();
                break;

            case Mode.Fan:
                if (timer <= 0f)
                {
                    FireFan(fanVolleys - volleysLeft);
                    volleysLeft--;
                    timer = fanGap / Pace;
                    if (volleysLeft <= 0)
                    {
                        NextPattern();
                    }
                }

                break;

            case Mode.Burst:
                if (timer <= 0f)
                {
                    Shoot(aimAngle, burstSpeed, burstDamage);
                    burstLeft--;
                    timer = burstGap / Pace;
                    if (burstLeft <= 0)
                    {
                        aim.enabled = false;
                        NextPattern();
                    }
                }

                break;

            case Mode.Spiral:
                TickSpiral(dt);
                break;

            case Mode.RingRun:
                TickRingRun(dt);
                break;

            case Mode.RingWait:
            case Mode.Reload:
            case Mode.Overheat:
                if (timer <= 0f)
                {
                    if (mode == Mode.Overheat)
                    {
                        heat = overheatEvery;
                    }

                    NextPattern();
                }

                break;
        }
    }

    private void NextPattern()
    {
        aim.enabled = false;
        stepIndex = (stepIndex + 1) % cycle.Length;
        pattern = cycle[stepIndex];
        if (pattern == Pattern.Reload)
        {
            mode = Mode.Reload;
            timer = reloadTime;
            GameFeel.Shake(0.1f);
            return;
        }

        if (pattern == Pattern.Ring)
        {
            BeginWindup(); // the lap starts from wherever it is
            return;
        }

        // Drift round the track towards the far side from the ball, so its volleys cross the arena.
        Vector2 fromCentre = BallPosition - Centre;
        float ballAngle = fromCentre.sqrMagnitude > 0.01f ? Mathf.Atan2(fromCentre.y, fromCentre.x) * Mathf.Rad2Deg : trackAngle + 180f;
        slideTarget = ballAngle + 180f + Random.Range(-slideJitter, slideJitter);
        mode = Mode.Slide;
        timer = maxSlideTime;
    }

    // ------------------------------------------------------------------ the track

    private Vector2 TrackPoint(float angle)
    {
        float a = angle * Mathf.Deg2Rad;
        return Centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * RingRadius;
    }

    /// <summary>Move <paramref name="degrees"/> round the track (positive = anticlockwise).</summary>
    private void MoveAlongTrack(float degrees)
    {
        if (Mathf.Abs(degrees) < 0.0001f)
        {
            return;
        }

        trackAngle += degrees;
        Vector2 next = TrackPoint(trackAngle);
        moved += next - body.position;
        body.MovePosition(next);
    }

    private void TickSlide(float dt)
    {
        float left = Mathf.DeltaAngle(trackAngle, slideTarget);
        float step = slideSpeed * Pace * dt * DegreesPerTile;
        if (Mathf.Abs(left) <= step || timer <= 0f)
        {
            MoveAlongTrack(Mathf.Clamp(left, -step, step));
            BeginWindup();
            return;
        }

        MoveAlongTrack(Mathf.Sign(left) * step);
    }

    private void BeginWindup()
    {
        mode = Mode.Windup;
        timer = windupTime * EnemyDifficulty.Telegraph / Pace;
        GameFeel.Shake(0.06f);
        if (pattern == Pattern.Burst)
        {
            aimAngle = AngleToBall();
        }
    }

    private void TickWindup()
    {
        if (pattern == Pattern.Burst)
        {
            // The aim line follows the ball, then locks for the last third of the wind-up.
            float lockAt = windupTime * EnemyDifficulty.Telegraph / Pace / 3f;
            if (timer > lockAt)
            {
                aimAngle = AngleToBall();
            }

            DrawAim(aimAngle, timer <= lockAt);
        }

        if (timer > 0f)
        {
            return;
        }

        switch (pattern)
        {
            case Pattern.Fan:
                mode = Mode.Fan;
                volleysLeft = fanVolleys;
                timer = 0f;
                break;
            case Pattern.Burst:
                mode = Mode.Burst;
                burstLeft = burstBalls;
                timer = 0f;
                break;
            case Pattern.Spiral:
                mode = Mode.Spiral;
                spiralClock = 0f;
                spiralNext = 0f;
                spiralBase = AngleToBall() + 90f; // the arms start square to the ball
                break;
            case Pattern.Ring:
                BeginRing();
                break;
            default:
                NextPattern();
                break;
        }
    }

    // ------------------------------------------------------------------ patterns

    private void FireFan(int volley)
    {
        float centre = AngleToBall();
        // Every other volley sits half a spread over, so standing still between balls isn't safe.
        float offset = volley % 2 == 1 ? fanSpread * 0.5f : 0f;
        for (int i = 0; i < fanBalls; i++)
        {
            Shoot(centre + offset + (i - (fanBalls - 1) * 0.5f) * fanSpread, fanSpeed, fanDamage);
        }

        GameFeel.Shake(0.08f);
    }

    private void TickSpiral(float dt)
    {
        spiralClock += dt * Pace;
        while (spiralNext <= spiralClock && spiralClock <= spiralTime)
        {
            float angle = spiralBase + spiralNext * spiralTurn;
            Shoot(angle, spiralSpeed, spiralDamage, false);
            Shoot(angle + 180f, spiralSpeed, spiralDamage, false);
            spiralNext += spiralInterval;
        }

        if (spiralClock > spiralTime)
        {
            NextPattern();
        }
    }

    private void BeginRing()
    {
        mode = Mode.RingRun;
        ringDirection = Random.value < 0.5f ? 1f : -1f;
        ringTravelled = 0f;
        ringSinceDrop = 0f;
        // The gap is somewhere round the far half of the lap, never where it starts and stops.
        ringGapAt = Random.Range(0.3f, 0.7f) * 360f;
    }

    /// <summary>
    /// One lap of the track, laying a ball every ringSpacing tiles. It skips the gap, and the spot
    /// where it starts and stops (the machine itself stands there). Every ball waits for the lap to
    /// end, then the whole ring rolls in through the middle and out the other side.
    /// </summary>
    private void TickRingRun(float dt)
    {
        float lapDegrees = 360f;
        float speed = ringLaySpeed * Pace;
        float step = Mathf.Min(lapDegrees - ringTravelled, speed * dt * DegreesPerTile);
        MoveAlongTrack(ringDirection * step);
        ringTravelled += step;
        ringSinceDrop += step / DegreesPerTile;

        if (ringSinceDrop >= ringSpacing)
        {
            ringSinceDrop = 0f;
            // Each ball is laid just behind the machine, on the track, so it's clear of the cabinet.
            // Measure the skips where the ball lands: none within the machine's reach of the spot
            // it starts and stops on, and none in the gap.
            float parkClear = (CabinetSize.x * 0.5f + 0.15f) * DegreesPerTile;
            float laidAt = ringTravelled - parkClear;
            float gapHalf = ringGap * 0.5f * DegreesPerTile;
            bool nearPark = laidAt < parkClear || laidAt > lapDegrees - parkClear;
            bool inGap = Mathf.Abs(laidAt - ringGapAt) < gapHalf;
            if (!nearPark && !inGap)
            {
                float layAngle = trackAngle - ringDirection * parkClear;
                Vector2 spot = TrackPoint(layAngle);
                Vector2 inward = (Centre - spot).normalized;
                float remaining = (lapDegrees - ringTravelled) / DegreesPerTile / Mathf.Max(0.1f, speed * StatusSpeed);
                float travel = RingRadius + 14f; // through the middle and on to the far wall
                RangeBall.Fire(Frames("RangeBall-Sheet_"), spot, inward * ringSpeed * BallSpeedScale, ringDamage,
                    travel / ringSpeed, 0, new RangeBall.Extras { Hold = remaining + ringPause / Pace });
                lastShotAt = Time.time;
            }
        }

        if (ringTravelled >= lapDegrees - 0.001f)
        {
            mode = Mode.RingWait;
            timer = ringPause / Pace + 0.2f;
            GameFeel.Shake(0.15f);
        }
    }

    private void BeginOverheat()
    {
        aim.enabled = false;
        mode = Mode.Overheat;
        timer = overheatTime;
        GameFeel.Shake(0.3f);
        if (flash != null)
        {
            flash.Flash();
        }

        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + new Vector2(-1.3f, 0.3f), 12f, "Enemy", 3);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + new Vector2(1.3f, 0.3f), 12f, "Enemy", 3);
    }

    // ------------------------------------------------------------------ shooting

    /// <summary>
    /// Where a ball fired at <paramref name="angle"/> leaves: just outside the solid cabinet on that
    /// side, so it never starts inside it.
    /// </summary>
    private Vector2 MuzzleFor(Vector2 direction)
    {
        Vector2 half = CabinetSize * 0.5f + Vector2.one * MuzzleClearance;
        float tx = Mathf.Abs(direction.x) > 0.0001f ? half.x / Mathf.Abs(direction.x) : float.MaxValue;
        float ty = Mathf.Abs(direction.y) > 0.0001f ? half.y / Mathf.Abs(direction.y) : float.MaxValue;
        return CabinetCentre + direction * Mathf.Min(tx, ty);
    }

    private static Vector2 Direction(float angle)
    {
        float a = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    /// <summary>One range ball at <paramref name="angle"/> (degrees), fired from its side facing that way.</summary>
    private void Shoot(float angle, float speed, float damage, bool shake = true)
    {
        Vector2 direction = Direction(angle);
        RangeBall.Fire(Frames("RangeBall-Sheet_"), MuzzleFor(direction), direction * speed * BallSpeedScale, damage, ballLife, ballBounces,
            new RangeBall.Extras { Linger = LingerFor });
        lastShotAt = Time.time;
        if (shake)
        {
            GameFeel.Shake(0.05f);
        }
    }

    /// <summary>Aimed shots lead a moving ball like the ball machine's.</summary>
    private float AngleToBall()
    {
        Vector2 target = ball != null ? EnemyDifficulty.LeadTarget(ball) : Centre;
        Vector2 d = target - CabinetCentre;
        return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg : -90f;
    }

    /// <summary>The burst's aim line: the laser flag's line, 2 px wide, blinking, faster once it locks.</summary>
    private void DrawAim(float angle, bool locked)
    {
        Vector2 direction = Direction(angle);
        Vector2 from = MuzzleFor(direction);
        float reach = 24f;
        int count = Physics2D.Raycast(from, direction, WallFilter, RayHits, reach);
        for (int i = 0; i < count; i++)
        {
            reach = Mathf.Min(reach, RayHits[i].distance);
        }

        aim.enabled = true;
        aim.sprite = Find("LaserAim");
        aim.transform.position = from;
        aim.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        aim.transform.localScale = new Vector3(Mathf.Max(1f, reach * PixelsPerUnit), 2f, 1f);
        float blink = locked ? 24f : 10f;
        float alpha = Mathf.FloorToInt(animTime * blink) % 2 == 0 ? 1f : 0.45f;
        aim.color = new Color(1f, 1f, 1f, alpha);
    }

    // ------------------------------------------------------------------ ramming

    protected override void AfterTick()
    {
        Vector2 step = moved;
        moved = Vector2.zero;
        if (step.sqrMagnitude < 0.000001f || Time.time < rammedAt + ramCooldown || !BallInPlay() || ballHealth == null)
        {
            return;
        }

        // A ball sitting in its way on the track (a shot flying past just bounces off).
        if (ball.Body.velocity.sqrMagnitude > ramMaxBallSpeed * ramMaxBallSpeed)
        {
            return;
        }

        Vector2 half = CabinetSize * 0.5f + Vector2.one * (ballRadius + 0.06f);
        Vector2 d = BallPosition - CabinetCentre;
        if (Mathf.Abs(d.x) > half.x || Mathf.Abs(d.y) > half.y || Vector2.Dot(d, step) <= 0f)
        {
            return;
        }

        rammedAt = Time.time;
        if (ballHealth.TakeDamage(ramDamage))
        {
            // Knocked on ahead of it, and off the track.
            Vector2 ahead = step.normalized;
            Vector2 off = (BallPosition - Centre).sqrMagnitude > RingRadius * RingRadius ? (BallPosition - Centre).normalized : (Centre - BallPosition).normalized;
            ball.Body.velocity = (ahead + off).normalized * 5.5f;
            SpriteFx.Spawn(Frames("HitSpark-Sheet_"), BallPosition, 20f, "Ability", 6);
            GameFeel.HitStop(0.04f);
            GameFeel.Shake(0.25f);
        }
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        aim.enabled = false;
        mode = Mode.RingWait; // stops where it is (BossBase makes it immune meanwhile)
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        cycle = phase >= 3 ? Phase3Cycle : Phase2Cycle;
        stepIndex = -1;
        heat = overheatEvery;
        NextPattern();
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        hitBox.enabled = false;
        aim.enabled = false;
        RangeBall.ClearAll();

        // The hopper cracks twice, then bursts: range balls spill out over the turf and stay.
        for (int k = 0; k < 2; k++)
        {
            machine.sprite = Find("RangeMaster_Crack" + k);
            if (flash != null)
            {
                flash.Flash();
            }

            GameFeel.Shake(0.3f);
            SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + new Vector2(Random.Range(-1f, 1f), Random.Range(-0.6f, 0.9f)), 14f, "Enemy", 3);
            yield return new WaitForSeconds(0.4f);
        }

        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.08f);
        machine.sprite = Find("RangeMaster_Broken");
        yield return StartCoroutine(SpillBalls());
        mode = Mode.Dead;
        gameObject.tag = "Untagged";
        CompleteDefeat();
    }

    /// <summary>Range balls pour out all round it and roll to a stop (scenery, harmless).</summary>
    private IEnumerator SpillBalls()
    {
        Sprite sprite = Find("RangeBall-Sheet_0");
        if (sprite == null)
        {
            yield break;
        }

        const int count = 12;
        Transform[] balls = new Transform[count];
        Vector2[] velocities = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float angle = (i + Random.Range(-0.3f, 0.3f)) * 360f / count;
            Vector2 direction = Direction(angle);
            GameObject go = new GameObject("Spilt Range Ball");
            go.transform.SetParent(Context.PropRoot, false);
            go.transform.position = MuzzleFor(direction);
            go.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            ObstacleUtil.SortOnGround(sr, 2);
            balls[i] = go.transform;
            velocities[i] = direction * Random.Range(2f, 5f);
        }

        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                balls[i].position += (Vector3)(velocities[i] * Time.deltaTime);
                velocities[i] *= 1f - Mathf.Min(1f, 4f * Time.deltaTime);
            }

            yield return null;
        }

        yield return new WaitForSeconds(0.3f);
    }

    private void OnDestroy()
    {
        RangeBall.ClearAll(); // the hole was cleared mid-fight
    }

    // ------------------------------------------------------------------ visuals

    private void Update()
    {
        if (!Ready || mode == Mode.Dead || mode == Mode.Dying)
        {
            return;
        }

        animTime += Time.deltaTime * StatusSpeed;
        Animate();
    }

    private void Animate()
    {
        string prefix = Enraged ? "RangeMasterRage_" : "RangeMaster_";
        Sprite sprite;
        if (mode == Mode.Overheat)
        {
            sprite = Frame("RangeMasterRage_Overheat", 8f);
        }
        else if (Transitioning || Time.time < hurtUntil)
        {
            sprite = Find(prefix + "Hurt");
        }
        else if (Time.time - lastShotAt < 0.12f)
        {
            sprite = Frame(prefix + "Fire", 16f);
        }
        else
        {
            switch (mode)
            {
                case Mode.Intro:
                    sprite = timer > introTime * 0.5f ? Frame("RangeMaster_Reload", 6f) : Frame(prefix + "Windup", 12f);
                    break;
                case Mode.Windup:
                    sprite = Frame(prefix + "Windup", 12f);
                    break;
                case Mode.Reload:
                    sprite = Frame("RangeMaster_Reload", 6f);
                    break;
                default:
                    sprite = Frame(prefix + "Idle", 4f);
                    break;
            }
        }

        if (sprite != null)
        {
            machine.sprite = sprite;
        }
    }

    private Sprite Frame(string prefix, float fps)
    {
        Sprite[] frames = Frames(prefix);
        return frames != null ? frames[Mathf.FloorToInt(animTime * fps) % frames.Length] : null;
    }

    private Sprite Find(string name)
    {
        return art != null ? art.Find(name) : null;
    }

    private Sprite[] Frames(string prefix)
    {
        return art != null ? art.Frames(prefix) : null;
    }
}
