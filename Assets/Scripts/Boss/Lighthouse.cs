using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Lighthouse (Phase 8c enemy boss, built from the laser flag): a red and white lighthouse on a
/// rock in the middle of the arena (BossArenas.Pillars), its lamp a great eye. It never moves. Four
/// stone pillars (ArenaPillar) stop its beams, so the fight is about getting into their shadow.
///   1. Sweep     -> a beam sweeps all the way round; between sweeps it charges a locked aim shot
///                   at the ball (the laser flag's aim line).
///   2. Twin beams-> (below 2/3 HP) two beams pointing opposite ways, and two aim shots. Every beam
///                   that hits a pillar wears it down: cracked after 3 hits, rubble after 6.
///   3. Grid      -> (below 1/3 HP) a lattice of aim lines across the arena, then they all fire at
///                   once: the squares between them are safe. Three grids come back to back, each
///                   shifted from the last so the ball has to move, then it's stunned (a long opening).
/// After each attack its lamp goes dark to cool down: that's its opening. Ball hits only do half
/// damage otherwise (blessings always hit in full). The ball bounces off its rock.
/// BossBase handles phases, freezing and the defeat.
/// </summary>
public class Lighthouse : BossBase
{
    private enum Mode { Intro, Sweep, Aim, Shot, Grid, Cool, Dying, Dead }
    private enum Step { Sweep, Aim, Grid, Cool, Stun }

    public const string BossName = "THE LIGHTHOUSE";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "LIGHTS OUT!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "LIGHT GRID!" : "TWIN BEAMS!";
        subtitle = phase >= 3 ? "FIND A DARK SQUARE" : "THE PILLARS WON'T LAST";
        return phase >= 2;
    }

    private static readonly Step[] Phase1Cycle = { Step.Sweep, Step.Cool, Step.Aim, Step.Cool };
    private static readonly Step[] Phase2Cycle = { Step.Sweep, Step.Cool, Step.Aim, Step.Aim, Step.Cool };
    private static readonly Step[] Phase3Cycle = { Step.Grid, Step.Grid, Step.Grid, Step.Stun };

    [Header("Sweep")]
    [Tooltip("How fast the beams turn (degrees/s).")]
    [SerializeField] private float sweepSpeed = 35f;
    [SerializeField] private float enragedSweepSpeed = 55f;
    [Tooltip("How far a sweep turns in each phase (degrees).")]
    [SerializeField] private float phase1Arc = 360f;
    [SerializeField] private float phase2Arc = 270f;
    [SerializeField] private float phase3Arc = 180f;
    [Tooltip("Aim lines show where the beams will start this long before they fire.")]
    [SerializeField] private float sweepWarning = 0.6f;
    [SerializeField] private float beamDamage = 10f;

    [Header("Aim shot")]
    [Tooltip("The aim line follows the ball (aiming ahead) this long...")]
    [SerializeField] private float aimTrackTime = 0.5f;
    [Tooltip("...then locks this long before it fires.")]
    [SerializeField] private float aimLockTime = 0.7f;
    [SerializeField] private float shotTime = 0.45f;
    [SerializeField] private float shotDamage = 12f;

    [Header("Grid (phase 3)")]
    [Tooltip("Tiles between the grid's lines.")]
    [SerializeField] private float gridSpacing = 3f;
    [Tooltip("The first line is at least this far from a wall.")]
    [SerializeField] private float gridMargin = 1f;
    [SerializeField] private float gridWarning = 0.9f;
    [Tooltip("Warning for the second and third grid of a salvo (they come straight after the last one fires).")]
    [SerializeField] private float chainedGridWarning = 0.75f;
    [Tooltip("Each grid of a salvo shifts its lines at least this far (tiles) from the last one's, so the old safe squares aren't safe.")]
    [SerializeField] private float gridMinShift = 1f;
    [SerializeField] private float gridFireTime = 0.5f;
    [SerializeField] private float gridDamage = 12f;
    [Tooltip("The grid's aim lines are drawn this many pixels wide (the aim shot's is 1), so the lattice reads at a glance.")]
    [SerializeField] private float gridWarningThickness = 3f;

    [Header("Cooling (its opening)")]
    [SerializeField] private float coolTime = 2.2f;
    [SerializeField] private float enragedCoolTime = 1.3f;
    [Tooltip("Phase 3: stunned (dark, full damage) this long after its three grids.")]
    [SerializeField] private float stunTime = 3f;
    [Tooltip("Ball hits while the lamp is lit deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;

    [Header("Beams")]
    [SerializeField] private float maxLength = 26f;
    [Tooltip("Half the beam's hurting width (the laser flag's hot core).")]
    [SerializeField] private float beamHalfWidth = 2.5f / 16f;
    [Tooltip("Seconds before a beam can hurt the ball again (any beam: crossing grid lines hit once).")]
    [SerializeField] private float hitCooldown = 0.5f;
    [SerializeField] private float beamFps = 20f;

    [Header("Body")]
    [SerializeField] private float introTime = 1.2f;
    [Tooltip("The solid rock the ball bounces off.")]
    [SerializeField] private float rockRadius = 0.8f;
    [Tooltip("Where ball hits and blessings land: a little wider than the rock, so a ball touching the rock reaches it.")]
    [SerializeField] private float bodyRadius = 0.95f;

    private const float PixelsPerUnit = 16f;
    /// <summary>The lamp (its eye), above the boss's position (the middle of its rock).</summary>
    private static readonly Vector2 LampOffset = new Vector2(0f, 2.03f);
    private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[8];

    private BossArt art;
    private SpriteRenderer tower;
    private SpriteRenderer glow;
    private CircleCollider2D circle;
    private Collider2D rock;
    private HealthController ballHealth;
    private float ballRadius = 0.2f;
    private readonly Dictionary<Collider2D, ArenaPillar> pillarsByCollider = new Dictionary<Collider2D, ArenaPillar>();

    private Mode mode = Mode.Intro;
    private float timer;
    private float animTime;
    private float hurtUntil;
    private float hurtReadyAt;
    private Step[] cycle = Phase1Cycle;
    private int stepIndex = -1;

    private float sweepAngle;
    private float sweepDirection = 1f;
    private float swept;
    private int sweepBeams = 1;
    private bool sweepLive;

    private float aimAngle;
    private bool aimLocked;

    private struct GridLine
    {
        public Vector2 Start;
        public float Angle;
        public float Length;
    }

    private readonly List<GridLine> grid = new List<GridLine>();
    private bool gridLive;
    /// <summary>The last grid's line offsets from the arena's corner (x for vertical lines, y for horizontal), or negative for none.</summary>
    private Vector2 lastGridOffset = new Vector2(-1f, -1f);

    private class Beam
    {
        public SpriteRenderer Strip;
        public SpriteRenderer Impact;
        /// <summary>The pillar this beam was stopped by on its last live step (a new one counts as a hit).</summary>
        public ArenaPillar Touching;
    }

    private readonly List<Beam> beams = new List<Beam>();
    private int beamsUsed;
    private bool anyLive;

    public static Lighthouse Create(BossContext context, Vector2 position)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("The Lighthouse", context.PropRoot, position);
        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer tower = NewRenderer("Tower", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer glow = NewRenderer("Lamp Glow", go.transform, "Ability", 6, null);
        glow.transform.localPosition = LampOffset;
        glow.transform.localScale = Vector3.one * 1.6f;
        glow.enabled = false;

        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.95f;
        AddHealthParts(go, context.Health);

        // The rock is solid scenery (it stays after the defeat): the ball bounces off it.
        GameObject rockObject = new GameObject("Lighthouse Rock");
        rockObject.transform.SetParent(context.PropRoot, false);
        rockObject.transform.position = position;
        ObstacleUtil.MakeSolid(rockObject);
        CircleCollider2D rock = rockObject.AddComponent<CircleCollider2D>();

        Lighthouse lighthouse = go.AddComponent<Lighthouse>();
        lighthouse.art = art;
        lighthouse.tower = tower;
        lighthouse.glow = glow;
        lighthouse.circle = circle;
        lighthouse.rock = rock;
        rock.radius = lighthouse.rockRadius;
        lighthouse.SetBodyParts(tower);
        lighthouse.Init(context);
        return lighthouse;
    }

    private void Init(BossContext context)
    {
        InitBoss(context);
        AddOpeningStars(LampOffset + new Vector2(0f, 0.85f), 1.75f);
        circle.radius = bodyRadius;
        Health.DamageFilters.Add(damage => Health.TakingBlessingDamage || IsOpen ? damage : damage * guardedDamage);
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

        if (context.Pillars != null)
        {
            foreach (ArenaPillar pillar in context.Pillars)
            {
                if (pillar != null && pillar.Collider != null)
                {
                    pillarsByCollider[pillar.Collider] = pillar;
                }
            }
        }

        mode = Mode.Intro;
        timer = introTime;
        Animate();
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;
    /// <summary>Its lamp is dark, cooling down: ball hits land in full.</summary>
    public bool IsOpen => mode == Mode.Cool;
    protected override bool ShowsOpening => IsOpen;
    private Vector2 Lamp => body.position + LampOffset;

    protected override bool BlocksDamage => mode == Mode.Intro;

    protected override void Tick(float dt)
    {
        timer -= dt;
        BeginBeams();
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    NextStep();
                }

                break;

            case Mode.Sweep:
                TickSweep(dt);
                break;

            case Mode.Aim:
                TickAim();
                break;

            case Mode.Shot:
                DrawBeam(Lamp, aimAngle, maxLength, true, shotDamage);
                if (timer <= 0f)
                {
                    NextStep();
                }

                break;

            case Mode.Grid:
                TickGrid();
                break;

            case Mode.Cool:
                if (timer <= 0f)
                {
                    NextStep();
                }

                break;
        }

        EndBeams();
    }

    private void NextStep()
    {
        stepIndex = (stepIndex + 1) % cycle.Length;
        switch (cycle[stepIndex])
        {
            case Step.Sweep:
                BeginSweep();
                break;
            case Step.Aim:
                mode = Mode.Aim;
                aimLocked = false;
                aimAngle = AngleToBall();
                timer = (aimTrackTime + aimLockTime) * EnemyDifficulty.Telegraph;
                break;
            case Step.Grid:
                BeginGrid();
                break;
            case Step.Stun:
                // Worn out after the salvo: dark for a long while, like a cool-down but longer.
                mode = Mode.Cool;
                timer = stunTime;
                lastGridOffset = new Vector2(-1f, -1f);
                GameFeel.Shake(0.3f);
                SpriteFx.Spawn(Frames("Dust-Sheet_"), Lamp + new Vector2(0.2f, 0.4f), 12f, "Enemy", 3);
                SpriteFx.Spawn(Frames("Dust-Sheet_"), Lamp + new Vector2(-0.3f, 0.1f), 10f, "Enemy", 3);
                break;
            default:
                mode = Mode.Cool;
                timer = Enraged ? enragedCoolTime : coolTime;
                GameFeel.Shake(0.1f);
                SpriteFx.Spawn(Frames("Dust-Sheet_"), Lamp + new Vector2(0.2f, 0.4f), 12f, "Enemy", 3);
                break;
        }
    }

    // ------------------------------------------------------------------ sweeps

    private void BeginSweep()
    {
        mode = Mode.Sweep;
        sweepBeams = Phase >= 2 ? 2 : 1;
        sweepDirection = Random.value < 0.5f ? 1f : -1f;
        swept = 0f;
        sweepLive = false;
        timer = sweepWarning * EnemyDifficulty.Telegraph;
        // Start well away from the ball: one beam opposite it, two beams square to it.
        float toBall = AngleToBall();
        sweepAngle = sweepBeams > 1 ? toBall + 90f : toBall + 180f + Random.Range(-30f, 30f);
    }

    private void TickSweep(float dt)
    {
        if (!sweepLive && timer <= 0f)
        {
            sweepLive = true;
            GameFeel.Shake(0.15f);
        }

        if (sweepLive)
        {
            float step = (Enraged ? enragedSweepSpeed : sweepSpeed) * dt;
            sweepAngle += step * sweepDirection;
            swept += step;
        }

        float arc = Phase >= 3 ? phase3Arc : (Phase == 2 ? phase2Arc : phase1Arc);
        for (int i = 0; i < sweepBeams; i++)
        {
            DrawBeam(Lamp, sweepAngle + i * 360f / sweepBeams, maxLength, sweepLive, beamDamage);
        }

        if (sweepLive && swept >= arc)
        {
            NextStep();
        }
    }

    // ------------------------------------------------------------------ aim shot

    private void TickAim()
    {
        float lockAt = aimLockTime * EnemyDifficulty.Telegraph;
        if (!aimLocked && timer <= lockAt)
        {
            aimLocked = true;
        }

        if (!aimLocked)
        {
            aimAngle = AngleToBall();
        }

        DrawBeam(Lamp, aimAngle, maxLength, false, 0f, aimLocked ? 24f : 10f);
        if (timer <= 0f)
        {
            mode = Mode.Shot;
            timer = shotTime;
            GameFeel.Shake(0.15f);
        }
    }

    /// <summary>The aim line leads a moving ball (EnemyDifficulty.AimLead), so rolling through it isn't a free dodge.</summary>
    private float AngleToBall()
    {
        Vector2 target = ball != null ? EnemyDifficulty.LeadTarget(ball) : Arena.center;
        Vector2 d = target - Lamp;
        return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg : -90f;
    }

    // ------------------------------------------------------------------ grid (phase 3)

    private void BeginGrid()
    {
        mode = Mode.Grid;
        gridLive = false;
        bool chained = stepIndex > 0 && cycle[stepIndex - 1] == Step.Grid;
        timer = (chained ? chainedGridWarning : gridWarning) * EnemyDifficulty.Telegraph;
        grid.Clear();

        // Vertical lines, then horizontal ones, at a random offset (shifted from the last grid's in
        // a salvo). Each fires from one end, so a standing pillar shades the far side of its line.
        const float inset = 0.05f;
        lastGridOffset = new Vector2(NextGridOffset(chained ? lastGridOffset.x : -1f), NextGridOffset(chained ? lastGridOffset.y : -1f));
        for (float x = Arena.xMin + lastGridOffset.x; x < Arena.xMax - gridMargin * 0.5f; x += gridSpacing)
        {
            bool up = Random.value < 0.5f;
            grid.Add(new GridLine
            {
                Start = new Vector2(x, up ? Arena.yMin + inset : Arena.yMax - inset),
                Angle = up ? 90f : -90f,
                Length = Arena.height - inset * 2f,
            });
        }

        for (float y = Arena.yMin + lastGridOffset.y; y < Arena.yMax - gridMargin * 0.5f; y += gridSpacing)
        {
            bool right = Random.value < 0.5f;
            grid.Add(new GridLine
            {
                Start = new Vector2(right ? Arena.xMin + inset : Arena.xMax - inset, y),
                Angle = right ? 0f : 180f,
                Length = Arena.width - inset * 2f,
            });
        }
    }

    /// <summary>
    /// Where the first line sits (tiles in from the arena's edge, between the margin and the margin
    /// plus one spacing). With a previous offset it moves at least gridMinShift away from it, wrapping
    /// round the spacing, so every line lands somewhere new.
    /// </summary>
    private float NextGridOffset(float previous)
    {
        if (previous < 0f)
        {
            return Random.Range(gridMargin, gridMargin + gridSpacing);
        }

        float shift = Random.Range(gridMinShift, Mathf.Max(gridMinShift, gridSpacing - gridMinShift));
        return gridMargin + Mathf.Repeat(previous - gridMargin + shift, gridSpacing);
    }

    private void TickGrid()
    {
        if (!gridLive && timer <= 0f)
        {
            gridLive = true;
            timer = gridFireTime;
            GameFeel.Shake(0.3f);
        }

        foreach (GridLine line in grid)
        {
            DrawBeam(line.Start, line.Angle, line.Length, gridLive, gridDamage, 16f, gridWarningThickness);
        }

        if (gridLive && timer <= 0f)
        {
            NextStep();
        }
    }

    // ------------------------------------------------------------------ beams

    private void BeginBeams()
    {
        beamsUsed = 0;
        anyLive = false;
    }

    private void EndBeams()
    {
        for (int i = beamsUsed; i < beams.Count; i++)
        {
            beams[i].Strip.enabled = false;
            beams[i].Impact.enabled = false;
            beams[i].Touching = null;
        }

        glow.enabled = anyLive;
        if (anyLive)
        {
            glow.sprite = Frame("LaserHit-Sheet_", beamFps);
        }
    }

    private void HideBeams()
    {
        BeginBeams();
        EndBeams();
    }

    /// <summary>
    /// One beam this step, from <paramref name="from"/> towards <paramref name="angle"/>, stopping
    /// at the first wall, gate or pillar (never at its own rock). Live: it hurts the ball and wears
    /// pillars down (from phase 2). Otherwise it's a blinking aim line, <paramref name="thickness"/> px wide.
    /// </summary>
    private void DrawBeam(Vector2 from, float angle, float length, bool live, float damage, float blinkRate = 12f, float thickness = 1f)
    {
        if (beamsUsed == beams.Count)
        {
            beams.Add(new Beam
            {
                Strip = NewBeamPart("Beam", 4),
                Impact = NewBeamPart("Beam Impact", 5),
            });
        }

        Beam beam = beams[beamsUsed++];
        Vector2 direction = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        float reach = CastBeam(from, direction, length, out Collider2D stopper);
        Vector2 end = from + direction * reach;

        beam.Strip.enabled = true;
        beam.Strip.transform.position = from;
        beam.Strip.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        beam.Strip.transform.localScale = new Vector3(Mathf.Max(1f, reach * PixelsPerUnit), live ? 1f : thickness, 1f);

        if (!live)
        {
            beam.Strip.sprite = Find("LaserAim");
            float alpha = Mathf.FloorToInt(animTime * blinkRate) % 2 == 0 ? 1f : 0.35f;
            beam.Strip.color = new Color(1f, 1f, 1f, alpha);
            beam.Impact.enabled = false;
            beam.Touching = null;
            return;
        }

        anyLive = true;
        beam.Strip.sprite = Frame("LaserBeam_", beamFps);
        beam.Strip.color = Color.white;
        beam.Impact.enabled = true;
        beam.Impact.transform.position = end;
        beam.Impact.sprite = Frame("LaserHit-Sheet_", beamFps);

        ArenaPillar pillar = null;
        if (stopper != null)
        {
            pillarsByCollider.TryGetValue(stopper, out pillar);
        }

        if (pillar != null && pillar != beam.Touching && Phase >= 2)
        {
            pillar.Hit();
        }

        beam.Touching = pillar;
        TryHurtBall(from, end, damage);
    }

    private SpriteRenderer NewBeamPart(string name, int order)
    {
        SpriteRenderer renderer = NewRenderer(name, transform, "Ability", order, null);
        renderer.enabled = false;
        return renderer;
    }

    /// <summary>How far the beam gets before a wall, gate or pillar; <paramref name="stopper"/> is what stopped it.</summary>
    private float CastBeam(Vector2 from, Vector2 direction, float length, out Collider2D stopper)
    {
        stopper = null;
        float best = length;
        int count = Physics2D.Raycast(from, direction, WallFilter, RayHits, length);
        for (int i = 0; i < count; i++)
        {
            if (RayHits[i].collider == rock || RayHits[i].distance >= best)
            {
                continue;
            }

            best = RayHits[i].distance;
            stopper = RayHits[i].collider;
        }

        return best;
    }

    private void TryHurtBall(Vector2 start, Vector2 end, float damage)
    {
        if (Time.time < hurtReadyAt || !BallInReach() || ballHealth == null)
        {
            return;
        }

        Vector2 position = BallPosition;
        Vector2 closest = ClosestOnSegment(position, start, end);
        float reach = ballRadius + beamHalfWidth;
        if ((position - closest).sqrMagnitude > reach * reach)
        {
            return;
        }

        hurtReadyAt = Time.time + hitCooldown;
        if (ShotShields.Catch(closest, end - start, this))
        {
            return;
        }

        if (ballHealth.TakeDamage(damage))
        {
            SpriteFx.Spawn(Frames("HitSpark-Sheet_"), closest, 20f, "Ability", 6);
            GameFeel.HitStop(0.04f);
            GameFeel.Shake(0.25f);
        }
    }

    private static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        return lengthSq < 0.0001f ? a : a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        HideBeams();
        mode = Mode.Cool; // dark while it changes (BossBase makes it immune meanwhile)
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        cycle = phase >= 3 ? Phase3Cycle : Phase2Cycle;
        stepIndex = -1;
        if (phase >= 3)
        {
            // A short cool-down first, so the first grid isn't hidden under the phase banner; then
            // the cycle starts with its salvo. Phase 2 opens with a sweep, whose aim lines warn first.
            mode = Mode.Cool;
            timer = enragedCoolTime;
            return;
        }

        NextStep();
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        circle.enabled = false;
        HideBeams();

        // The lamp flickers out, the tower cracks, and the lamp room breaks off; the stump stays.
        for (int i = 0; i < 8; i++)
        {
            tower.sprite = Find(i % 2 == 0 ? "Lighthouse_Dark0" : "Lighthouse_Idle0");
            GameFeel.Shake(0.08f);
            yield return new WaitForSeconds(0.08f);
        }

        for (int k = 0; k < 2; k++)
        {
            tower.sprite = Find("Lighthouse_Crack" + k);
            if (flash != null)
            {
                flash.Flash();
            }

            GameFeel.Shake(0.3f);
            SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.6f, 1.6f)), 14f, "Enemy", 3);
            yield return new WaitForSeconds(0.35f);
        }

        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.08f);
        tower.sprite = Find("Lighthouse_Stump");
        yield return StartCoroutine(TopFalls());
        mode = Mode.Dead;
        gameObject.tag = "Untagged";
        CompleteDefeat();
    }

    /// <summary>The broken lamp room tumbles off to one side and lands on the grass (it stays as scenery).</summary>
    private IEnumerator TopFalls()
    {
        GameObject go = new GameObject("Lighthouse Top");
        go.transform.SetParent(Context.PropRoot, false);
        SpriteRenderer top = go.AddComponent<SpriteRenderer>();
        top.sprite = Find("Lighthouse_Top0");
        top.sortingLayerName = "Enemy";
        top.sortingOrder = 2;

        float side = BallPosition.x > body.position.x ? -1f : 1f; // away from the ball
        Vector2 from = Lamp;
        Vector2 to = body.position + new Vector2(side * 2.1f, -0.2f);
        const float time = 0.55f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            go.transform.position = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 0.9f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, -side * 100f * k);
            yield return null;
        }

        go.transform.position = to;
        go.transform.rotation = Quaternion.Euler(0f, 0f, -side * 100f);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), to, 14f, "Enemy", 3);
        GameFeel.Shake(0.35f);
        yield return new WaitForSeconds(0.4f);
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
        string prefix = Enraged ? "LighthouseRage_" : "Lighthouse_";
        Sprite sprite;
        if (Transitioning || Time.time < hurtUntil)
        {
            sprite = Find(prefix + "Hurt");
        }
        else
        {
            switch (mode)
            {
                case Mode.Intro:
                    sprite = timer > introTime * 0.5f ? Frame("Lighthouse_Dark", 4f) : Frame(prefix + "Charge", 10f);
                    break;
                case Mode.Sweep:
                    sprite = sweepLive ? Frame(prefix + "Fire", 10f) : Frame(prefix + "Charge", 10f);
                    break;
                case Mode.Grid:
                    sprite = gridLive ? Frame(prefix + "Fire", 10f) : Frame(prefix + "Charge", 10f);
                    break;
                case Mode.Aim:
                    sprite = aimLocked ? Frame(prefix + "Charge", 16f) : Frame(prefix + "Idle", 4f);
                    break;
                case Mode.Shot:
                    sprite = Frame(prefix + "Fire", 10f);
                    break;
                case Mode.Cool:
                    sprite = Frame(prefix + "Dark", 4f);
                    break;
                default:
                    sprite = Frame(prefix + "Idle", 4f);
                    break;
            }
        }

        if (sprite != null)
        {
            tower.sprite = sprite;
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
