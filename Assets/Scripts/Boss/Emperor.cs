using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Emperor (the Glacier's enemy boss built from the Penguin): a huge penguin with a red sash, on a small rink.
///   1. Belly slides -> waddles after the ball, rears back while dots show his whole path, then slides along it,
///                      bouncing off everything solid. That leaves him dizzy: his opening
///   2. Squad        -> (below 2/3 HP) after every opening he trumpets, and three penguins slide straight across the
///                      arena in a V, through where the ball was. A fast ball bowls them over
///   3. Break-up     -> (below 1/3 HP) no more waddling: faster slides with more bounces, one after another, that leave
///                      frost behind, while the ice gives way patch by patch, for the rest of the hole
/// Ball hits outside his opening do half damage (blessings always hit in full). He slides over water himself.
/// BossBase handles phases, freezing and the defeat.
/// </summary>
public class Emperor : BossBase
{
    private enum Mode { Intro, Waddle, Windup, Slide, Dizzy, Call, Dying, Dead }

    public const string BossName = "THE EMPEROR";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "EMPEROR DETHRONED!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "THE ICE IS BREAKING!" : "HE CALLS HIS SQUAD!";
        subtitle = phase >= 3 ? "STAY OFF THE CRACKS" : "SIDESTEP OR BOWL THEM OVER";
        return phase >= 2;
    }

    [SerializeField] private float introTime = 1f;
    [SerializeField] private float bodyRadius = 0.85f;

    [Header("Belly slide")]
    [SerializeField] private float waddleSpeed = 1.3f;
    [SerializeField] private float waddleTime = 1f;
    [Tooltip("The dots show for this long before he goes (scaled by the hole's telegraphs).")]
    [SerializeField] private float windupTime = 0.7f;
    [SerializeField] private float slideSpeed = 9f;
    [SerializeField] private int bounces = 3;
    [SerializeField] private float slideDamage = 14f;
    [SerializeField] private float slideShove = 9f;
    [Tooltip("Walking or standing contact, which a fast ball bowls through.")]
    [SerializeField] private float bumpDamage = 8f;
    [SerializeField] private float bumpShove = 6f;

    [Header("Dizzy (his opening)")]
    [SerializeField] private float dizzyTime = 1.2f;
    [Tooltip("Ball hits while he isn't dizzy deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;

    [Header("Squad (phase 2)")]
    [Tooltip("He trumpets, and their dots show, for this long before they go (scaled by the hole's telegraphs).")]
    [SerializeField] private float callTime = 0.8f;
    [SerializeField] private float squadSpeed = 9f;
    [SerializeField] private float squadDamage = 8f;
    [Tooltip("Below bowlSpeed, or the ball it knocks away would bowl over the next one.")]
    [SerializeField] private float squadShove = 5f;
    [Tooltip("Tiles between their lanes: the ball fits in between.")]
    [SerializeField] private float squadGap = 1.5f;
    [Tooltip("The ones beside the leader set off this much later, which makes the V.")]
    [SerializeField] private float squadDelay = 0.15f;
    [Tooltip("A ball this fast bowls one over instead of being hurt.")]
    [SerializeField] private float bowlSpeed = 6f;

    [Header("Break-up (phase 3)")]
    [SerializeField] private float rageWindupTime = 0.55f;
    [SerializeField] private float rageSlideSpeed = 12f;
    [SerializeField] private int rageBounces = 5;
    [SerializeField] private float trailSpacing = 1f;
    [SerializeField] private float trailTime = 3f;
    [SerializeField] private float trailFrost = 20f;
    [SerializeField] private float trailFrostEvery = 0.5f;
    [SerializeField] private float crackEvery = 5f;
    [Tooltip("From a patch's first crack to open water.")]
    [SerializeField] private float crackTime = 2f;
    [SerializeField] private int maxPatches = 6;

    private const float TrailFade = 0.5f;
    private const float TrailRadius = 0.6f;
    private const float SquadMargin = 0.4f;  // their lanes keep this far from the boards
    private const int PatchGap = 2;          // tiles between a patch and anything it has to keep off
    private const float MaxSlide = 200f;     // the bounces end a slide, not its length
    /// <summary>How far he slides on after the last bounce: the first of these that doesn't leave him dizzy in the water.</summary>
    private static readonly float[] SlideOn = { 2f, 3f, 4f, 1f, 0.5f };

    private readonly List<RectInt> patches = new List<RectInt>(); // open, or about to
    private readonly List<Vector2Int> cracking = new List<Vector2Int>();
    private readonly SpriteRenderer[] trail = new SpriteRenderer[40]; // more than he can lay in trailTime
    private readonly float[] trailEnds = new float[40];
    private SquadPenguin[] squad;
    private CourseGenerator course;
    private SpriteRenderer sr;
    private CircleCollider2D circle;
    private SlidePath path;
    private Mode mode = Mode.Intro;
    private float timer;
    private float hurtUntil;
    private int facing = 1;
    private Vector2 rest; // where he stopped, or will at the end of this slide
    private int trailNext;
    private float trailGap;
    private float frostReadyAt;
    private float crackTimer;
    private float crackAge;
    private int cracks;

    public static Emperor Create(BossContext context, Vector2 position)
    {
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("The Emperor", context.PropRoot, position);
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, BossArt.Default.flashMaterial);
        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        AddHealthParts(go, context.Health);

        Emperor emperor = go.AddComponent<Emperor>();
        emperor.sr = sr;
        emperor.circle = circle;
        emperor.SetBodyParts(sr);
        emperor.Init(context);
        return emperor;
    }

    private void Init(BossContext context)
    {
        InitBoss(context);
        course = FindAnyObjectByType<CourseGenerator>();
        circle.radius = bodyRadius;
        path = new SlidePath("Emperor Path", Context.PropRoot, Find("AimDot_0"));
        rest = body.position;
        AddOpeningStars(new Vector2(0f, 1.5f), 1.6f);
        Health.DamageFilters.Add(damage => Health.TakingBlessingDamage || IsOpen ? damage : damage * guardedDamage);
        Health.OnDamaged.AddListener(() =>
        {
            if (!Health.TakingBlessingDamage)
            {
                hurtUntil = Time.time + 0.25f;
            }
        });

        FaceTowards(BallPosition);
        timer = introTime;
        Animate();
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;
    /// <summary>Dizzy after a slide: ball hits land in full.</summary>
    public bool IsOpen => mode == Mode.Dizzy;
    protected override bool ShowsOpening => IsOpen;
    protected override bool BlocksDamage => mode == Mode.Intro || JustKnockedBall;

    protected override void Tick(float dt)
    {
        timer -= dt;
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    Waddle();
                }

                break;

            case Mode.Waddle:
                FaceTowards(BallPosition);
                if (!Enraged)
                {
                    Sweep(BallPosition - body.position, waddleSpeed * dt);
                }

                // His next warning starts once the squad is past the ball, so there's always a way out of each.
                if (timer <= 0f && BallInPlay() && !SquadIsComing())
                {
                    WindUp();
                }

                break;

            case Mode.Windup:
                if (timer <= 0f)
                {
                    mode = Mode.Slide;
                    trailGap = 0f;
                    GameFeel.Shake(0.2f);
                    Dust(body.position);
                }

                break;

            case Mode.Slide:
                Slide((Enraged ? rageSlideSpeed : slideSpeed) * dt);
                break;

            case Mode.Dizzy:
                if (timer <= 0f)
                {
                    if (Phase == 2)
                    {
                        Call();
                    }
                    else
                    {
                        Waddle();
                    }
                }

                break;

            case Mode.Call:
                if (timer <= 0f)
                {
                    foreach (SquadPenguin penguin in squad)
                    {
                        penguin.Go();
                    }

                    Waddle();
                }

                break;
        }

        if (Enraged)
        {
            TickCracks(dt);
        }
    }

    protected override void AfterTick()
    {
        TickTrail();
        TouchBall();
    }

    /// <summary>Enraged, he only waits for a ball that's out of play.</summary>
    private void Waddle()
    {
        mode = Mode.Waddle;
        timer = Enraged ? 0f : waddleTime;
    }

    private void FaceTowards(Vector2 point)
    {
        float dx = point.x - body.position.x;
        if (Mathf.Abs(dx) > 0.2f)
        {
            facing = dx < 0f ? -1 : 1;
        }
    }

    private static void Dust(Vector2 at) => SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 14f, "Enemy", 3);

    // ------------------------------------------------------------------ the slide

    /// <summary>The path locks here, so what the dots show is what he does.</summary>
    private void WindUp()
    {
        mode = Mode.Windup;
        timer = (Enraged ? rageWindupTime : windupTime) * EnemyDifficulty.Telegraph;
        Vector2 target = EnemyDifficulty.LeadTarget(ball), aim = target - body.position;
        aim = aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.right * facing;
        FaceTowards(target);
        foreach (float slideOn in SlideOn)
        {
            // Wider than his collider by less than Sweep's gap to a wall, so it never starts inside one.
            path.Trace(body.position, aim, bodyRadius + 0.02f, Enraged ? rageBounces : bounces, MaxSlide, slideOn);
            rest = path.End;
            if (!patches.Exists(patch => IsNear(patch, rest)))
            {
                break;
            }
        }

        path.ShowDots();
    }

    /// <summary>Would he sit over the edge of this patch?</summary>
    private bool IsNear(RectInt patch, Vector2 point) =>
        point.x > patch.xMin - bodyRadius && point.x < patch.xMax + bodyRadius && point.y > patch.yMin - bodyRadius && point.y < patch.yMax + bodyRadius;

    private void Slide(float distance)
    {
        while (path.Arrive(body.position))
        {
            Dust(body.position);
            GameFeel.Shake(0.15f);
        }

        if (path.AtEnd)
        {
            mode = Mode.Dizzy;
            timer = dizzyTime;
            return;
        }

        Vector2 step = path.Step(body.position, distance);
        body.MovePosition(body.position + step);
        if (Enraged)
        {
            LeaveTrail(step.magnitude);
        }
    }

    private void TouchBall()
    {
        float reach = bodyRadius + contactReach;
        if (Transitioning || mode == Mode.Intro || mode == Mode.Dizzy || !CanTouchBall || (BallPosition - Centre).sqrMagnitude > reach * reach)
        {
            return;
        }

        if (mode == Mode.Slide)
        {
            KnockBall(AsideFrom(path.Heading) * slideShove, slideDamage, true);
        }
        else if (!BallOverpowers())
        {
            Vector2 away = BallPosition - Centre;
            KnockBall((away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.right * facing) * bumpShove, bumpDamage, false);
        }
    }

    // ------------------------------------------------------------------ the squad (phase 2)

    private void Call()
    {
        mode = Mode.Call;
        timer = callTime * EnemyDifficulty.Telegraph;
        squad ??= new[] { SquadPenguin.Create(this), SquadPenguin.Create(this), SquadPenguin.Create(this) };

        // Across the arena one way or the other, from the side the ball is further from.
        Vector2 target = ClampToArena(BallPosition, SquadMargin), off = target - Arena.center;
        Vector2 way = Random.value < 0.5f ? new Vector2(off.x < 0f ? -1f : 1f, 0f) : new Vector2(0f, off.y < 0f ? -1f : 1f);
        Vector2 side = Vector2.Perpendicular(way) * squadGap;
        LineUp(squad[0], target, way, 0);
        LineUp(squad[1], target + (IsInside(target + side) ? side : -2f * side), way, IsInside(target + side) ? 1 : 2);
        LineUp(squad[2], target + (IsInside(target - side) ? -side : 2f * side), way, IsInside(target - side) ? 1 : 2);
        GameFeel.Shake(0.15f);
    }

    /// <summary>Right by the boards there's no room for a lane on both sides of the ball: that one goes outside the other.</summary>
    private bool IsInside(Vector2 lane) => ClampToArena(lane, SquadMargin) == lane;

    private void LineUp(SquadPenguin penguin, Vector2 lane, Vector2 way, int place)
    {
        Vector2 half = (Vector2)Arena.size * 0.5f - Vector2.one * SquadMargin;
        float back = Vector2.Dot(lane - Arena.center, way) + Mathf.Abs(Vector2.Dot(half, way));
        penguin.LineUp(lane - way * back, way, place * squadDelay);
    }

    private bool SquadIsComing() => squad != null && System.Array.Exists(squad, penguin => penguin.IsComing);

    private void DismissSquad()
    {
        if (squad != null)
        {
            foreach (SquadPenguin penguin in squad)
            {
                penguin.Leave();
            }
        }
    }

    /// <summary>
    /// One of the penguins he calls: a hazard, not an enemy. It slides straight across, up to the first solid thing, and
    /// is gone. The same three are used for every call.
    /// </summary>
    private class SquadPenguin : MonoBehaviour
    {
        private const float Radius = 0.32f; // as the Penguin's

        private Emperor emperor;
        private Ball ball;
        private Collider2D ballCollider;
        private Rigidbody2D body;
        private SpriteRenderer look;
        private ContactHazard hazard;
        private SlidePath path;
        private Sprite[] frames;
        private float touchDistance;
        private float delay;
        private bool going;

        /// <summary>It hasn't got past the ball yet.</summary>
        public bool IsComing => gameObject.activeSelf && Vector2.Dot(ball.Body.position - body.position, transform.right) > -touchDistance;

        public static SquadPenguin Create(Emperor emperor)
        {
            SpriteRenderer look = NewRenderer("Squad Penguin", emperor.Context.PropRoot, "Enemy", 0, null);
            SquadPenguin penguin = look.gameObject.AddComponent<SquadPenguin>();
            penguin.emperor = emperor;
            penguin.look = look;
            penguin.frames = Frames("Penguin_Slide");
            penguin.body = AddKinematicBody(look.gameObject);
            penguin.hazard = look.gameObject.AddComponent<ContactHazard>(); // it has no collider: MeetBall asks it
            penguin.hazard.Setup(emperor.squadDamage, emperor.squadShove);
            penguin.ball = emperor.ball;
            penguin.ballCollider = emperor.ball.GetComponent<Collider2D>();
            penguin.touchDistance = Radius + penguin.ballCollider.bounds.extents.x;
            penguin.path = new SlidePath("Squad Path", emperor.Context.PropRoot, Find("AimDot_0"));
            return penguin;
        }

        /// <summary>Show where it will slide.</summary>
        public void LineUp(Vector2 from, Vector2 way, float wait)
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, way));
            transform.SetPositionAndRotation(from, turn);
            gameObject.SetActive(true);
            path.Trace(from, way, Radius, 0, MaxSlide);
            path.ShowDots();
            delay = wait;
            look.enabled = going = false;
        }

        public void Go() => going = true;

        /// <summary>Gone in a puff of snow (if it was there at all).</summary>
        public void Leave()
        {
            if (gameObject.activeSelf && look.enabled)
            {
                Dust(body.position);
            }

            path.HideDots();
            gameObject.SetActive(false);
        }

        private void FixedUpdate()
        {
            delay -= going ? Time.fixedDeltaTime : 0f;
            if (!going || delay > 0f)
            {
                return;
            }

            if (!look.enabled)
            {
                look.enabled = true;
                Dust(body.position);
            }

            path.Arrive(body.position);
            if (path.AtEnd)
            {
                Leave();
                return;
            }

            body.MovePosition(body.position + path.Step(body.position, emperor.squadSpeed * Time.fixedDeltaTime));
            look.Loop(frames, Time.time, 12f);
            MeetBall();
        }

        private void MeetBall()
        {
            if (!emperor.BallInReach() || (ball.Body.position - body.position).sqrMagnitude > touchDistance * touchDistance)
            {
                return;
            }

            if (ball.Body.velocity.sqrMagnitude < emperor.bowlSpeed * emperor.bowlSpeed)
            {
                hazard.Hit(ballCollider);
                return;
            }

            SpriteFx.Spawn(Frames("Penguin_Death"), body.position, 8f, "Enemy", 1);
            GameFeel.Shake(0.14f);
            Leave();
        }
    }

    // ------------------------------------------------------------------ the frost trail (phase 3)

    private void LeaveTrail(float moved)
    {
        trailGap -= moved;
        Sprite[] frames = Frames("FrostTrail");
        if (trailGap > 0f || frames == null || course.Obstacles.Water.Contains(Vector2Int.FloorToInt(body.position)))
        {
            return;
        }

        trailGap = trailSpacing;
        if (trail[trailNext] == null)
        {
            trail[trailNext] = NewProp("Frost Trail", "Ground", 4);
        }

        SpriteRenderer mark = trail[trailNext];
        mark.transform.position = body.position;
        mark.sprite = frames[trailNext % frames.Length];
        mark.enabled = true;
        trailEnds[trailNext] = Time.time + trailTime;
        trailNext = (trailNext + 1) % trail.Length;
    }

    /// <summary>It fades away, and frosts a ball that touches it.</summary>
    private void TickTrail()
    {
        bool touched = false;
        for (int i = 0; i < trail.Length; i++)
        {
            if (trail[i] == null || !trail[i].enabled)
            {
                continue;
            }

            float left = trailEnds[i] - Time.time;
            trail[i].enabled = left > 0f;
            trail[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01(left / TrailFade));
            touched |= left > 0f && (BallPosition - (Vector2)trail[i].transform.position).sqrMagnitude <= TrailRadius * TrailRadius;
        }

        if (touched && Time.time >= frostReadyAt && BallInReach())
        {
            frostReadyAt = Time.time + trailFrostEvery;
            BallFrost.Add(ball, trailFrost);
        }
    }

    // ------------------------------------------------------------------ the ice breaks up (phase 3)

    /// <summary>One patch at a time cracks, cracks further and opens.</summary>
    private void TickCracks(float dt)
    {
        crackTimer -= dt;
        if (cracking.Count == 0)
        {
            if (crackTimer <= 0f && patches.Count < maxPatches && course.HasThinIce)
            {
                crackTimer = crackEvery;
                if (TryPickPatch(out RectInt patch))
                {
                    patches.Add(patch);
                    foreach (Vector2Int cell in patch.allPositionsWithin)
                    {
                        cracking.Add(cell);
                    }

                    course.WeakenGround(cracking);
                    crackAge = 0f;
                    Crack(1);
                }
            }

            return;
        }

        crackAge += dt;
        int due = 1 + Mathf.FloorToInt(crackAge / crackTime * Pit.Cracks);
        if (due > Pit.Cracks)
        {
            course.OpenThinIce(cracking);
            cracking.Clear();
            GameFeel.Shake(0.25f);
        }
        else if (due > cracks)
        {
            Crack(due);
        }
    }

    private void Crack(int count)
    {
        cracks = count;
        course.ShowCracks(cracking, count);
        SpriteFx.Spawn(course.ArtFrames("IceChips"), patches[patches.Count - 1].center, 16f, "Player", -1);
        GameFeel.Shake(0.12f);
    }

    /// <summary>
    /// A random 2x2 patch that may open. Each keeps a ring of floor round it that nothing else takes: one tile from the
    /// boards, PatchGap from every other patch and solid thing. So there's always a way round, and the cup can be reached.
    /// It stays as far from the ball, from where a splash would put it back, and from where he'll sit dizzy.
    /// </summary>
    private bool TryPickPatch(out RectInt patch)
    {
        HashSet<Vector2Int> keepOff = new HashSet<Vector2Int>
        {
            course.Layout.CupCell, Vector2Int.FloorToInt(BallPosition), Vector2Int.FloorToInt(ball.RespawnPosition), Vector2Int.FloorToInt(rest),
        };
        foreach (List<Vector2Int> cells in new[] { Context.Map.Blocks, Context.Map.Pillars, Context.Map.Burrows })
        {
            cells.ForEach(cell => keepOff.Add(Arena.min + cell));
        }

        foreach (Vector2 anchor in Context.Map.Anchors) // where a partner may stand: the corner of four tiles
        {
            Vector2Int corner = Arena.min + Vector2Int.RoundToInt(anchor);
            keepOff.UnionWith(new[] { corner, corner + Vector2Int.left, corner + Vector2Int.down, corner - Vector2Int.one });
        }

        for (int y = Arena.yMin; y < Arena.yMax; y++) // the door is in the left wall
        {
            if (course.Layout.IsFloor(Arena.xMin - 1, y))
            {
                keepOff.Add(new Vector2Int(Arena.xMin, y));
            }
        }

        List<RectInt> free = new List<RectInt>();
        for (int x = Arena.xMin + 1; x < Arena.xMax - 2; x++)
        {
            for (int y = Arena.yMin + 1; y < Arena.yMax - 2; y++)
            {
                RectInt spot = new RectInt(x, y, 2, 2);
                RectInt around = new RectInt(x - PatchGap, y - PatchGap, 2 + 2 * PatchGap, 2 + 2 * PatchGap);
                if (!patches.Exists(around.Overlaps) && !Overlaps(spot, course.Obstacles.Sand) && !Overlaps(around, keepOff))
                {
                    free.Add(spot);
                }
            }
        }

        patch = free.Count > 0 ? free[Random.Range(0, free.Count)] : default;
        return free.Count > 0;
    }

    private static bool Overlaps(RectInt area, HashSet<Vector2Int> cells)
    {
        foreach (Vector2Int cell in area.allPositionsWithin)
        {
            if (cells.Contains(cell))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        mode = Mode.Waddle; // off his belly, wherever he is
        rest = body.position;
        path.HideDots();
        DismissSquad();
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        if (phase == 2)
        {
            Call();
            return;
        }

        Waddle();
        timer = 0.6f;
        crackTimer = crackEvery * 0.5f;
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        circle.enabled = false;
        path.HideDots();
        DismissSquad();
        foreach (SpriteRenderer mark in trail)
        {
            if (mark != null)
            {
                mark.enabled = false;
            }
        }

        course.MendThinIce(cracking);
        cracking.Clear();

        sr.transform.localRotation = Quaternion.identity;
        yield return Shudder(sr, Find("Emperor_Death0"));
        sr.sprite = Find("Emperor_Death1");
        yield return new WaitForSeconds(0.25f);

        // What's left stays as scenery the ball rolls over (it might be lying on the cup). Beaten over open water, he sinks:
        // it would look like a bridge.
        sr.sprite = Find("Emperor_Corpse0");
        sr.enabled = !course.Obstacles.Water.Contains(Vector2Int.FloorToInt(body.position));
        AbilityUtil.SpawnSized(Frames("Dust-Sheet_"), body.position, 2.5f, 12f);
        GameFeel.Shake(0.4f);
        GameFeel.HitStop(0.1f);
        mode = Mode.Dead;
        gameObject.tag = "Untagged";
        ObstacleUtil.SortOnGround(sr, -2);
        CompleteDefeat();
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
        bool sliding = mode == Mode.Slide;
        if (Transitioning || (Time.time < hurtUntil && !sliding))
        {
            sr.sprite = Find(Enraged ? "EmperorRage_Hurt" : "Emperor_Hurt");
        }
        else if (sliding)
        {
            sr.Loop(Frames(Enraged ? "EmperorRage_Slide" : "Emperor_Slide"), animTime, 12f);
        }
        else if (mode == Mode.Dizzy)
        {
            sr.Loop(Frames(Enraged ? "EmperorRage_Dizzy" : "Emperor_Dizzy"), animTime, 4f);
        }
        else if (mode == Mode.Windup || Enraged)
        {
            sr.Loop(Frames(Enraged ? "EmperorRage_Windup" : "Emperor_Windup"), animTime, 8f);
        }
        else if (mode == Mode.Call)
        {
            sr.Loop(Frames("Emperor_Call"), animTime, 5f);
        }
        else
        {
            sr.Loop(Frames("Emperor_Waddle"), animTime, 6f);
        }

        // The slide is seen from above, so it turns with the path. Everything else is upright.
        sr.flipX = !sliding && facing < 0;
        sr.transform.localRotation = sliding ? Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, path.Heading)) : Quaternion.identity;
        float shake = mode == Mode.Windup ? (Mathf.FloorToInt(animTime * 30f) % 2 == 0 ? -0.04f : 0.04f) : 0f;
        sr.transform.localPosition = new Vector3(shake, 0f, 0f);
    }
}
