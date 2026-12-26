using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Snowplow (the Glacier's boss on holes 9 and 18; built by BossRoom), on the Rink, which is all ice. Three phases by HP:
///   1. Clearing the Lot -> laps round the rink, blade first, which hurts the ball and shoves it aside. It
///                 leaves a strip of polished ice behind it and pushes a snowdrift up at every corner
///   2. Gritter  -> (below 2/3 HP) it also throws salt out behind it, which melts ice to slush for a while,
///                 and lobs volleys of snowballs at where the ball will stop
///   3. Whiteout -> (below 1/3 HP) between laps it stops, raises its blade and aims (red lane, headlights),
///                 then charges until it hits the boards. That stalls it (dizzy stars: hits deal more) and
///                 shakes icicles loose along that side
/// The blade turns the ball away from the front (FrontGuard), but only while it's down: from the moment it's raised
/// until the stall is over, the ball can hit it from every side.
/// The hard version (hole 18) is a little faster, polishes two lanes, throws more snowballs and stalls for less.
/// Everything it leaves on the ice goes with it.
/// </summary>
public class Snowplow : DrivingBoss
{
    private enum Mode { Intro, Drive, Aim, Charge, Stalled, Recover, Dying, Dead }

    public const string BossName = "THE SNOWPLOW";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "SNOWED UNDER!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "WHITEOUT!" : "IT'S SPREADING SALT!";
        subtitle = phase >= 3 ? "BAIT IT INTO THE BOARDS" : "SLUSH SLOWS THE BALL";
        return phase >= 2;
    }

    [Header("Laps")]
    [Tooltip("The lap runs this far in from the boards (half tiles keep it in the middle of a row of tiles).")]
    [SerializeField] private float lapInset = 2.5f;
    [SerializeField] private float cornerRadius = 1.5f;
    [SerializeField] private float introTime = 1.1f;

    [Header("Blade")]
    [SerializeField] private float bladeDamage = 12f;
    [SerializeField] private float bladeShove = 10f;

    [Header("Polished ice")]
    [Tooltip("The ball's rolling drag on it, instead of the ice's own.")]
    [SerializeField] private float polishDrag = 0.1f;
    [SerializeField] private float polishTime = 6f;

    [Header("Drifts")]
    [SerializeField] private int maxDrifts = 4;

    [Header("Salt (phase 2+)")]
    [SerializeField] private float saltEvery = 0.4f;
    [SerializeField] private float saltFlight = 0.45f;
    [SerializeField] private float slushTime = 8f;

    [Header("Snowballs (phase 2+)")]
    [SerializeField] private float volleyEvery = 5f;
    [SerializeField] private int volleySize = 3;
    [SerializeField] private float throwGap = 0.45f;
    [Tooltip("Seconds in the air: the time to get off the ring.")]
    [SerializeField] private float snowballFlight = 1f;
    [SerializeField] private float snowballDamage = 8f;
    [SerializeField] private float snowballFrost = 30f;
    [SerializeField] private float splatRadius = 0.75f;

    [Header("Charge (phase 3)")]
    [Tooltip("Time on laps between charges (random in this range).")]
    [SerializeField] private Vector2 lapsBetweenCharges = new Vector2(2.8f, 4f);
    [SerializeField] private float aimTime = 1f;
    [Tooltip("The aim stops tracking the ball for this last part of it.")]
    [SerializeField] private float aimLockTime = 0.3f;
    [SerializeField] private float chargeSpeed = 18f;
    [SerializeField] private float chargeDamage = 20f;
    [SerializeField] private float chargeShove = 12f;
    [SerializeField] private float stallTime = 2.5f;
    [Tooltip("Everything hits it this much harder while it's stalled.")]
    [SerializeField] private float stallDamageTaken = 1.5f;
    [Tooltip("Icicles come down along the boards this many tiles either side of the crash.")]
    [SerializeField] private int icicleReach = 4;
    [SerializeField] private float recoverTime = 0.35f;
    [SerializeField] private float recoverSpeed = 3f;

    private const int CornerPoints = 4; // lap points per rounded corner

    private readonly Dictionary<Vector2Int, GroundPatch> patches = new Dictionary<Vector2Int, GroundPatch>(); // one per tile at most
    private readonly List<List<Vector2Int>> drifts = new List<List<Vector2Int>>(); // oldest first
    private readonly SpriteRenderer[] grains = new SpriteRenderer[4]; // salt in the air
    private float[] lanes = { 0f }; // polished lanes, tiles to the side of its middle
    private CourseGenerator course;
    private FrontGuard guard;
    private SpriteRenderer headlights;
    private Icicles icicles;
    private Sprite polish;
    private Sprite[] slush;
    private Mode mode = Mode.Intro;
    private float timer;
    private float chargeTimer;
    private float saltTimer;
    private float volleyTimer;
    private int thrown;
    private int grain;

    public static Snowplow Create(BossContext context, Vector2 position)
    {
        // Built active, parts first: DamageFlash's Awake needs the health and renderers in place.
        GameObject go = NewBossObject(context.Hard ? "Snowplow (hard)" : "Snowplow", context.PropRoot, position);
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, BossArt.Default.flashMaterial);
        AddKinematicBody(go);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(2.2f, 1.3f);
        AddHealthParts(go, context.Health);

        Snowplow plow = go.AddComponent<Snowplow>();
        if (context.Hard)
        {
            plow.ApplyHardMode();
        }

        plow.SetBodyParts(sr);
        plow.Init(context, sr, box);
        return plow;
    }

    private void ApplyHardMode()
    {
        driveSpeed *= 1.15f;
        turnRate *= 1.15f;
        chargeSpeed *= 1.15f;
        aimTime *= 0.85f;
        stallTime = 1.8f;
        volleySize = 5;
        lanes = new[] { -1f, 1f };
    }

    private void Init(BossContext context, SpriteRenderer bodySprite, BoxCollider2D bodyBox)
    {
        course = FindAnyObjectByType<CourseGenerator>();
        polish = Find("PolishedIce0");
        slush = Frames("Slush");
        headlights = NewRenderer("Headlights", transform, "Ground", 8, null);
        headlights.sprite = Find("PlowLight0");
        headlights.enabled = false;
        AddOpeningStars(new Vector2(0f, 2.25f), 1.75f);
        guard = gameObject.AddComponent<FrontGuard>();
        guard.SetBox(bodyBox.size);

        InitDriving(context, bodySprite, bodyBox);
        Health.DamageFilters.Add(damage => mode == Mode.Stalled ? damage * stallDamageTaken : damage);
        Sprite[] salt = Frames("Salt");
        for (int i = 0; i < grains.Length; i++)
        {
            grains[i] = NewProp("Salt", "Enemy", 0);
            grains[i].sprite = salt?[i % salt.Length];
        }

        timer = introTime;
        AimGuard();
        Animate();
    }

    /// <summary>A rounded rectangle.</summary>
    protected override Vector2[] BuildLap()
    {
        float inset = lapInset + cornerRadius;
        float x0 = Arena.xMin + inset, x1 = Arena.xMax - inset;
        float y0 = Arena.yMin + inset, y1 = Arena.yMax - inset;
        Vector2[] centres = { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };
        Vector2[] points = new Vector2[centres.Length * CornerPoints];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = 180f + 90f * (i / CornerPoints) + 90f * (i % CornerPoints) / (CornerPoints - 1);
            points[i] = centres[i / CornerPoints] + Geometry.Direction(angle * Mathf.Deg2Rad) * cornerRadius;
        }

        return points;
    }

    // ------------------------------------------------------------------ behaviour

    /// <summary>Can't be hurt during its intro, or by the ball it has just knocked away. Phase changes: BossBase.</summary>
    protected override bool BlocksDamage => mode == Mode.Intro || JustKnockedBall;

    protected override bool ShowsOpening => mode == Mode.Stalled;

    private bool BladeDown => (mode == Mode.Drive || mode == Mode.Recover) && !Transitioning;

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
                DriveLap(driveSpeed, dt);
                Polish();
                if (Phase >= 2)
                {
                    SprayGrit(dt);
                    LobSnowballs(dt);
                }

                chargeTimer -= dt;
                if (Phase >= 3 && chargeTimer <= 0f && BallInPlay())
                {
                    mode = Mode.Aim;
                    timer = aimTime;
                    aim = heading;
                    AimAtBall();
                }

                break;

            case Mode.Aim:
                if (timer > aimLockTime)
                {
                    AimAtBall();
                }

                moveDir = aim;
                UpdateLane();
                headlights.transform.SetPositionAndRotation(body.position + Vector2.up * 0.5f + aim * 0.7f, lane.transform.rotation);
                lane.enabled = headlights.enabled = true;
                if (timer <= 0f)
                {
                    mode = Mode.Charge;
                    timer = 3f; // safety: a charge always ends
                    lane.enabled = false;
                    GameFeel.Shake(0.15f);
                }

                break;

            case Mode.Charge:
                if (!Move(aim, chargeSpeed * dt) || timer <= 0f)
                {
                    Crash();
                }

                break;

            case Mode.Stalled:
                if (timer <= 0f)
                {
                    mode = Mode.Recover;
                    timer = recoverTime;
                }

                break;

            case Mode.Recover:
                // Back off the boards a little (the view keeps facing them).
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
        AimGuard();
        CheckBlade();
    }

    private void AimGuard()
    {
        guard.Facing = mode == Mode.Aim || mode == Mode.Charge ? aim : heading;
        guard.Soft = !BladeDown;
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

        Animate();
    }

    private void ResumeLaps()
    {
        mode = Mode.Drive;
        RejoinLap();
        chargeTimer = Random.Range(lapsBetweenCharges.x, lapsBetweenCharges.y);
    }

    private void Crash()
    {
        mode = Mode.Stalled;
        timer = stallTime;
        heading = aim;
        headlights.enabled = false;
        CrashFx();
        icicles = course.DropIcicles(TilesAlongBoards());
    }

    /// <summary>The row of tiles in front of the boards it's up against, icicleReach either side of it.</summary>
    private RectInt TilesAlongBoards()
    {
        Vector2 half = box.size * 0.5f;
        float left = body.position.x - half.x - Arena.xMin, right = Arena.xMax - body.position.x - half.x;
        float bottom = body.position.y - half.y - Arena.yMin, top = Arena.yMax - body.position.y - half.y;
        Vector2Int cell = Vector2Int.FloorToInt(body.position);
        int length = icicleReach * 2 + 1;
        RectInt tiles = Mathf.Min(left, right) < Mathf.Min(bottom, top)
            ? new RectInt(left < right ? Arena.xMin : Arena.xMax - 1, cell.y - icicleReach, 1, length)
            : new RectInt(cell.x - icicleReach, bottom < top ? Arena.yMin : Arena.yMax - 1, length, 1);
        tiles.ClampToBounds(Arena);
        return tiles;
    }

    // ------------------------------------------------------------------ what it leaves on the ice

    /// <summary>Polish the ice behind it.</summary>
    private void Polish()
    {
        Vector2 behind = body.position - heading * HalfDepth(heading);
        foreach (float side in lanes)
        {
            Lay(Vector2Int.FloorToInt(behind + Vector2.Perpendicular(heading) * side), polish, SurfaceZone.SurfaceKind.Ice, polishDrag, polishTime);
        }
    }

    /// <summary>Change a tile's ice for a while, whatever it had been changed to. Snow and walls stay.</summary>
    private void Lay(Vector2Int cell, Sprite sprite, SurfaceZone.SurfaceKind kind, float drag, float seconds)
    {
        if (!Arena.Contains(cell) || course.Obstacles.Sand.Contains(cell))
        {
            return;
        }

        if (patches.TryGetValue(cell, out GroundPatch patch) && patch != null)
        {
            patch.Lay(sprite, kind, drag, seconds);
        }
        else
        {
            patches[cell] = GroundPatch.Create(Context.PropRoot, LevelLayout.CellCenter(cell), sprite, kind, drag, seconds);
        }
    }

    /// <summary>Going into a corner, it leaves the snow on its blade against the boards straight ahead.</summary>
    protected override void OnCorner(int index)
    {
        if (index % CornerPoints != (lapStep > 0 ? 0 : CornerPoints - 1))
        {
            return; // round the corner already
        }

        Vector2 ahead = Geometry.Direction((180f + 90f * (index / CornerPoints + (lapStep > 0 ? 1 : 0))) * Mathf.Deg2Rad);
        Vector2Int cell = Vector2Int.FloorToInt(lap[index] + ahead * (lapInset + cornerRadius - 0.5f)); // by the boards
        Vector2Int back = -Vector2Int.RoundToInt(ahead);
        Vector2Int outward = back.x != 0 ? new Vector2Int(0, cell.y < Arena.center.y ? -1 : 1) : new Vector2Int(cell.x < Arena.center.x ? -1 : 1, 0);
        List<Vector2Int> drift = new List<Vector2Int> { cell, cell + back, cell + outward, cell + back + outward };
        drift.RemoveAll(course.Obstacles.Sand.Contains);
        if (drift.Count == 0)
        {
            return; // the last one is still there
        }

        drift.ForEach(course.AddDrift);
        drifts.Add(drift);
        if (drifts.Count > maxDrifts)
        {
            drifts[0].ForEach(course.MeltDrift);
            drifts.RemoveAt(0);
        }
    }

    /// <summary>Throw salt out behind it, left and right in turn.</summary>
    private void SprayGrit(float dt)
    {
        saltTimer -= dt;
        if (saltTimer > 0f)
        {
            return;
        }

        saltTimer = saltEvery;
        float side = (++grain % 2 == 0 ? 1f : -1f) * Random.Range(1.5f, 2.6f);
        Vector2 at = ClampToArena(body.position - heading * Random.Range(1.5f, 2.8f) + Vector2.Perpendicular(heading) * side, 0.5f);
        StartCoroutine(Salt(grains[grain % grains.Length], Vector2Int.FloorToInt(at)));
    }

    private IEnumerator Salt(SpriteRenderer sprite, Vector2Int cell)
    {
        sprite.enabled = true;
        yield return Toss(sprite, body.position - heading * HalfDepth(heading) + Vector2.up * 0.6f, LevelLayout.CellCenter(cell), saltFlight, 0.5f, 360f, 0f);
        sprite.enabled = false;
        if (!IsDying && slush != null)
        {
            Lay(cell, slush[(cell.x + cell.y & 1) % slush.Length], SurfaceZone.SurfaceKind.Sand, course.SandDrag, slushTime);
        }
    }

    private void LobSnowballs(float dt)
    {
        volleyTimer -= dt;
        if (volleyTimer > 0f || !BallInPlay())
        {
            return;
        }

        thrown++;
        volleyTimer = thrown < volleySize ? throwGap : volleyEvery;
        thrown %= volleySize;
        LobbedSnowball.Throw(Context.PropRoot, body.position + Vector2.up * 1.45f, LobbedSnowball.TargetFor(ball), snowballFlight,
                             splatRadius, course.ArtFrames("Snowball"), Splat);
    }

    private void Splat(Vector2 at)
    {
        SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 14f, "Player", 3);
        if (!IsDying)
        {
            LobbedSnowball.Hit(ball, at, splatRadius, snowballDamage, snowballFrost);
        }
    }

    /// <summary>Everything it left behind.</summary>
    private void ClearRink()
    {
        foreach (GroundPatch patch in patches.Values)
        {
            if (patch != null)
            {
                Destroy(patch.gameObject);
            }
        }

        patches.Clear();
        foreach (List<Vector2Int> drift in drifts)
        {
            drift.ForEach(course.MeltDrift);
        }

        drifts.Clear();
        if (icicles != null)
        {
            Destroy(icicles.gameObject);
        }
    }

    // ------------------------------------------------------------------ damage and phases

    /// <summary>Only its front hurts the ball. A shot hard enough bounces off the lowered blade instead, but nothing stops a charge.</summary>
    private void CheckBlade()
    {
        bool charging = mode == Mode.Charge;
        if (Transitioning || (!charging && mode != Mode.Drive))
        {
            return;
        }

        float speed = (charging ? chargeSpeed : driveSpeed) * StatusSpeed;
        if (!TouchesBall(charging ? aim * (speed * Time.fixedDeltaTime) : Vector2.zero) || !guard.Covers(ball.Body.position)
            || Vector2.Dot(ball.Body.velocity, guard.Facing) > speed // it's getting away
            || (!charging && BallOverpowers()))
        {
            return;
        }

        KnockBall(AsideFrom(guard.Facing) * (charging ? chargeShove : bladeShove), charging ? chargeDamage : bladeDamage, charging);
    }

    protected override void OnTransitionStarted(int phase)
    {
        lane.enabled = headlights.enabled = false;
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        ResumeLaps();
        volleyTimer = 1.5f;
        chargeTimer = 0.6f; // phase 3: straight into its first charge
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        lane.enabled = headlights.enabled = false;
        ClearRink();
        yield return Blasts();
        mode = Mode.Dead;
        LeaveWreck("Plow_Wreck0");
    }

    // ------------------------------------------------------------------ visuals

    private void Animate()
    {
        if (mode == Mode.Stalled || mode == Mode.Dying)
        {
            ShowPose("Plow_", "Stun", 6f);
        }
        else if (BladeDown)
        {
            ShowPose("Plow_", "Drive", 9f);
        }
        else
        {
            ShowPose("Plow_", "Rev", mode == Mode.Charge ? 18f : 12f);
        }
    }
}
