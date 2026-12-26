using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Snow Baron (the Glacier's first enemy boss, built from the Snowman): three stacked snowballs in a top hat,
/// standing in the middle of the arena.
///   1. Volleys  -> lobs three snowballs in turn at where the ball will stop. The ones that miss it leave snowdrifts
///   2. Boulder  -> (below 2/3 HP) his bottom ball breaks off and rolls round the arena while he goes on throwing.
///                  It hurts a ball it rolls into, but a hard shot launches it, and into him it hits for a lot
///   3. The head -> (below 1/3 HP) only his head is left, and the boulder bursts. He aims (red lane), launches himself
///                  at the ball and bounces round the arena, spitting coal
/// After every volley and every roll he packs his snow together again: that's his opening. Ball hits only do half
/// damage otherwise (blessings always hit in full). BossBase handles phases, freezing and the defeat.
/// </summary>
public class SnowBaron : BossBase
{
    private enum Mode { Intro, Wait, Throw, Pack, Aim, Roll, Dying, Dead }

    public const string BossName = "THE SNOW BARON";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "BARON MELTDOWN!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "HE'S LOST HIS BODY!" : "BOULDER LOOSE!";
        subtitle = phase >= 3 ? "DODGE THE HEAD AND ITS COAL" : "SHOOT IT INTO THE BARON";
        return phase >= 2;
    }

    [SerializeField] private float introTime = 1.1f;

    [Header("Volleys (phases 1 and 2)")]
    [SerializeField] private int volleySize = 3;
    [Tooltip("He stands this long between repacking and the next volley.")]
    [SerializeField] private float volleyPause = 0.9f;
    [SerializeField] private float throwGap = 0.5f;
    [Tooltip("Seconds in the air: the time to get off the ring (scaled by the hole's telegraphs).")]
    [SerializeField] private float snowballFlight = 1f;
    [SerializeField] private float snowballDamage = 8f;
    [SerializeField] private float snowballFrost = 30f;
    [SerializeField] private float splatRadius = 0.75f;
    [Tooltip("Past this many of his drifts, the oldest melts.")]
    [SerializeField] private int maxDrifts = 4;

    [Header("Repacking (his opening)")]
    [SerializeField] private float packTime = 1.5f;
    [Tooltip("Ball hits while he isn't repacking deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;

    [Header("Boulder (phase 2)")]
    [SerializeField] private float boulderSpeed = 3f;
    [SerializeField] private float boulderDamage = 12f;
    [SerializeField] private float boulderShove = 7f;
    [Tooltip("Launched into him, it deals this many times what the ball's own hit would have (through his guard).")]
    [SerializeField] private float boulderHit = 3f;
    [SerializeField] private float staggerTime = 0.7f;

    [Header("Head (phase 3)")]
    [SerializeField] private float headPause = 0.4f;
    [SerializeField] private float aimTime = 0.6f;
    [Tooltip("The aim stops following the ball for this last part of it.")]
    [SerializeField] private float aimLockTime = 0.15f;
    [Tooltip("The speed he launches at. He slows evenly to a stop over the roll.")]
    [SerializeField] private float launchSpeed = 12f;
    [SerializeField] private float rollTime = 2.5f;
    [SerializeField] private float headDamage = 12f;
    [SerializeField] private float headShove = 8f;
    [Tooltip("Between spits: one lump of coal, then a fan of three, and so on.")]
    [SerializeField] private float spitEvery = 0.6f;
    [SerializeField] private float coalFanAngle = 25f;
    [SerializeField] private float coalSpeed = 4.5f;
    [SerializeField] private float coalDamage = 8f;
    [SerializeField] private float coalLife = 3f;

    private const float FollowThrough = 0.25f; // his arm stays out this long after a throw, and his mouth open after a spit
    private const float HarmlessBelow = 2f;    // slower than this, the head only nudges up to the ball
    private const float SpitClear = 1.5f;      // no coal at a ball closer than this
    private static readonly Vector2 Mouth = new Vector2(0.22f, 0.16f);

    /// <summary>What he's down to in each phase, measured on the sprites (facing right, from the ground under him).</summary>
    private class Shape
    {
        public string Sprites;
        /// <summary>The ball he stands on, which is his hit area.</summary>
        public float Middle, Radius;
        public Vector2 Hand;
        public float Stars; // over the hat
    }

    private static readonly Shape[] Shapes =
    {
        new Shape { Sprites = "Baron_Full", Middle = 0.66f, Radius = 0.85f, Hand = new Vector2(1.03f, 1.44f), Stars = 3.2f },
        new Shape { Sprites = "Baron_Top", Middle = 0.5f, Radius = 0.66f, Hand = new Vector2(1.03f, 0.56f), Stars = 2.35f },
        new Shape { Sprites = "Baron_Head", Middle = 0.53f, Radius = 0.58f, Stars = 1.7f },
    };

    private readonly List<Vector2Int> drifts = new List<Vector2Int>(); // oldest first
    private CourseGenerator course;
    private SpriteRenderer sr;
    private SpriteRenderer lane;
    private CircleCollider2D circle;
    private Shape shape;
    private Boulder boulder;
    private Mode mode = Mode.Intro;
    private float timer;
    private float staggered; // seconds left
    private float hurtUntil;
    private int thrown;
    private Vector2 aim = Vector2.left;
    private float spitTimer;
    private float spatAt = float.NegativeInfinity;
    private bool fanNext;
    private int facing = 1;
    private Sprite[] poseFrames;
    private string shownPose;
    private Shape shownShape;

    public static SnowBaron Create(BossContext context, Vector2 position)
    {
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("The Snow Baron", context.PropRoot, position);
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, BossArt.Default.flashMaterial);
        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        AddHealthParts(go, context.Health);

        SnowBaron baron = go.AddComponent<SnowBaron>();
        baron.sr = sr;
        baron.circle = circle;
        baron.SetBodyParts(sr);
        baron.Init(context);
        return baron;
    }

    private void Init(BossContext context)
    {
        InitBoss(context);
        course = FindAnyObjectByType<CourseGenerator>();
        lane = NewLane();
        Health.DamageFilters.Add(damage => Health.TakingBlessingDamage || IsOpen ? damage : damage * guardedDamage);
        Health.OnDamaged.AddListener(() =>
        {
            if (!Health.TakingBlessingDamage)
            {
                hurtUntil = Time.time + 0.25f;
            }
        });

        TakeShape();
        FaceTowards(BallPosition);
        timer = introTime;
        Animate();
    }

    /// <summary>The body and the stars that go with the phase he's in.</summary>
    private void TakeShape()
    {
        shape = Shapes[Phase - 1];
        circle.radius = shape.Radius;
        circle.offset = new Vector2(0f, shape.Middle);
        AddOpeningStars(new Vector2(0f, shape.Stars), 1.6f);
    }

    // ------------------------------------------------------------------ behaviour

    /// <summary>Packing his snow together: ball hits land in full.</summary>
    public bool IsOpen => mode == Mode.Pack;
    protected override bool ShowsOpening => IsOpen;
    protected override bool BlocksDamage => mode == Mode.Intro || JustKnockedBall;
    protected override Vector2 Centre => body.position + circle.offset;

    protected override void Tick(float dt)
    {
        staggered -= dt;
        if (staggered > 0f)
        {
            return;
        }

        timer -= dt;
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    mode = Mode.Wait;
                }

                break;

            case Mode.Wait:
                FaceTowards(BallPosition);
                if (timer <= 0f && BallInPlay())
                {
                    mode = Phase >= 3 ? Mode.Aim : Mode.Throw;
                    timer = Phase >= 3 ? aimTime * EnemyDifficulty.Telegraph : throwGap;
                    thrown = 0;
                }

                break;

            case Mode.Throw:
                if (thrown == volleySize)
                {
                    if (timer <= throwGap - FollowThrough)
                    {
                        Pack();
                    }
                }
                else if (timer <= 0f)
                {
                    Throw();
                    thrown++;
                    timer = throwGap;
                }

                break;

            case Mode.Pack:
                if (timer <= 0f)
                {
                    mode = Mode.Wait;
                    timer = Phase >= 3 ? headPause : volleyPause;
                }

                break;

            case Mode.Aim:
                TickAim();
                break;

            case Mode.Roll:
                Roll(dt);
                break;
        }
    }

    private void Pack()
    {
        mode = Mode.Pack;
        timer = packTime;
        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position, 14f, "Enemy", 3);
    }

    private void FaceTowards(Vector2 point)
    {
        float dx = point.x - body.position.x;
        if (Mathf.Abs(dx) > 0.2f)
        {
            facing = dx < 0f ? -1 : 1;
        }
    }

    /// <summary>A point on his sprite, whichever way he faces.</summary>
    private Vector2 OnBody(Vector2 point) => body.position + new Vector2(point.x * facing, point.y);

    // ------------------------------------------------------------------ snowballs

    private void Throw()
    {
        Vector2 target = LobbedSnowball.TargetFor(ball);
        FaceTowards(target);
        LobbedSnowball.Throw(Context.PropRoot, OnBody(shape.Hand), target, snowballFlight * EnemyDifficulty.Telegraph,
                             splatRadius, course.ArtFrames("Snowball"), Splat);
    }

    private void Splat(Vector2 at)
    {
        SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 14f, "Player", 3);
        if (IsDying)
        {
            return;
        }

        LobbedSnowball.Hit(ball, at, splatRadius, snowballDamage, snowballFrost);
        LeaveDrift(Vector2Int.FloorToInt(at));
    }

    /// <summary>Not through CourseGenerator.TryAddDrift: that keeps the green's room clear, and the arena is in its place.</summary>
    private void LeaveDrift(Vector2Int cell)
    {
        Vector2Int local = cell - Arena.min;
        if (!Arena.Contains(cell) || course.Obstacles.Sand.Contains(cell) || cell == course.Layout.CupCell
            || course.Obstacles.Water.Contains(cell) || course.Obstacles.ThinIce.Contains(cell) // the Emperor's broken ice
            || cell == Vector2Int.FloorToInt(BallPosition) || Context.Map.Pillars.Contains(local) || Context.Map.Burrows.Contains(local))
        {
            return;
        }

        drifts.RemoveAll(drift => !course.Obstacles.Sand.Contains(drift)); // melted by fire
        if (drifts.Count >= maxDrifts)
        {
            course.MeltDrift(drifts[0]);
            drifts.RemoveAt(0);
        }

        course.AddDrift(cell);
        drifts.Add(cell);
    }

    // ------------------------------------------------------------------ the boulder (phase 2)

    /// <summary>His bottom ball breaks off, on the side away from the golf ball.</summary>
    private void BreakOff()
    {
        Vector2 way = Centre - BallPosition;
        way = way.sqrMagnitude > 0.01f ? way.normalized : Vector2.right;
        boulder = Boulder.Create(this, Centre + way * (circle.radius + Boulder.Radius), way);
        GameFeel.Shake(0.4f);
    }

    private void BurstBoulder()
    {
        if (boulder != null)
        {
            BurstFx(boulder.transform.position);
            Destroy(boulder.gameObject);
            boulder = null;
        }
    }

    private static void BurstFx(Vector2 at)
    {
        AbilityUtil.SpawnSized(Frames("Dust-Sheet_"), at, 2.5f, 12f);
        GameFeel.Shake(0.3f);
    }

    /// <summary>The boulder comes back at him. His guard only halves the ball's own hits, and <paramref name="damage"/> has that in it.</summary>
    private void TakeBoulder(float damage)
    {
        staggered = staggerTime;
        hurtUntil = Time.time + staggerTime;
        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.08f);
        float before = Health.CurrentHealth;
        if (AbilityUtil.Damage(Health, damage, Frames("Boom")))
        {
            AbilityUtil.RecordDamage(null, Health, before); // the ball's doing
        }
    }

    /// <summary>
    /// His bottom ball, loose. It rolls at a steady speed and bounces off walls and off him. It isn't solid to the
    /// ball, so it can't pin it anywhere.
    /// </summary>
    private class Boulder : MonoBehaviour
    {
        public const float Radius = 0.8f;
        // Rolling by itself it drifts back to a slant (this much of its speed along each axis), so it never just goes to and
        // fro. Gradually, and with a little scatter off every bounce, or the slant could hold it against a pillar.
        private const float MinSlant = 0.4f;
        private const float SlantTurn = 45f; // degrees a second
        private const float Scatter = 8f;    // degrees

        private SnowBaron baron;
        private Ball ball;
        private Collider2D ballCollider;
        private Rigidbody2D body;
        private SpriteRenderer look;
        private Sprite[] frames;
        private ContactHazard hazard;
        private float touchDistance;
        private float travelled;
        private Vector2 velocity;
        private float hit; // what it will deal to him, while it's launched (else 0)

        public static Boulder Create(SnowBaron baron, Vector2 at, Vector2 way)
        {
            SpriteRenderer look = NewRenderer("Baron's Boulder", baron.Context.PropRoot, "Enemy", 0, null);
            look.transform.position = at;
            Boulder boulder = look.gameObject.AddComponent<Boulder>();
            boulder.look = look;
            boulder.frames = Frames("BaronBoulder");
            boulder.body = AddKinematicBody(look.gameObject);
            boulder.baron = baron;
            boulder.velocity = way * baron.boulderSpeed;
            boulder.ball = baron.ball;
            boulder.ballCollider = baron.ball.GetComponent<Collider2D>();
            boulder.touchDistance = Radius + boulder.ballCollider.bounds.extents.x;

            // On a part of its own, turned the way it rolls: it knocks the ball to the side of that.
            boulder.hazard = new GameObject("Hazard").AddComponent<ContactHazard>();
            boulder.hazard.transform.SetParent(look.transform, false);
            boulder.hazard.Setup(baron.boulderDamage, baron.boulderShove);
            boulder.Animate();
            BurstFx(at);
            return boulder;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            float speed = Mathf.MoveTowards(velocity.magnitude, baron.boulderSpeed, CurlingStone.Brake * dt);
            if (speed <= baron.boulderSpeed)
            {
                hit = 0f;
                speed = baron.boulderSpeed;
            }

            bool launched = hit > 0f;
            velocity = velocity.normalized * speed;
            if (!launched)
            {
                velocity = Vector3.RotateTowards(velocity, Slanted(velocity), SlantTurn * Mathf.Deg2Rad * dt, 0f);
            }

            Vector2 at = Geometry.Roll(body.position, ref velocity, Radius, dt, launched ? CurlingStone.WallBounce : 1f, out bool bounced);
            body.MovePosition(at);
            travelled += speed * dt;
            Animate();
            if (bounced && launched)
            {
                SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 14f, "Enemy", 3);
                GameFeel.Shake(0.15f);
            }
            else if (bounced)
            {
                velocity = Scattered(velocity);
            }

            MeetBaron(at);
            if (baron.boulder == this)
            {
                MeetBall(at);
            }
        }

        private void Animate()
        {
            look.Loop(frames, travelled, 1.2f);
            look.flipX = velocity.x < 0f;
        }

        private static Vector2 Slanted(Vector2 way)
        {
            float least = way.magnitude * MinSlant;
            return new Vector2(Mathf.Sign(way.x) * Mathf.Max(Mathf.Abs(way.x), least), Mathf.Sign(way.y) * Mathf.Max(Mathf.Abs(way.y), least));
        }

        private static Vector2 Scattered(Vector2 way) => Quaternion.Euler(0f, 0f, Random.Range(-Scatter, Scatter)) * way;

        private void MeetBaron(Vector2 at)
        {
            Vector2 away = at - baron.Centre;
            float reach = Radius + baron.circle.radius;
            if (away.sqrMagnitude > reach * reach || Vector2.Dot(velocity, away) >= 0f)
            {
                return;
            }

            velocity = Scattered(Vector2.Reflect(velocity, away.normalized));
            SpriteFx.Spawn(Frames("Dust-Sheet_"), at - away.normalized * Radius, 14f, "Enemy", 3);
            if (hit > 0f)
            {
                float damage = hit;
                hit = 0f;
                velocity = velocity.normalized * baron.boulderSpeed;
                baron.TakeBoulder(damage); // may burst it
            }
        }

        private void MeetBall(Vector2 at)
        {
            Vector2 toBall = ball.Body.position - at;
            if (!baron.BallInReach() || toBall.sqrMagnitude > touchDistance * touchDistance)
            {
                return;
            }

            Vector2 ballVelocity = ball.Body.velocity;
            float ballSpeed = ballVelocity.magnitude;
            if (ballSpeed >= CurlingStone.LaunchSpeed)
            {
                // A ball this fast is never hurt: a shot at it launches it, and one it has just shoved off gets away.
                if (Vector2.Dot(ballVelocity, toBall) < 0f)
                {
                    Launch(ballVelocity, ballSpeed, toBall.normalized);
                }
            }
            else if (hit <= 0f && !baron.IsDying && Vector2.Dot(velocity - ballVelocity, toBall) > 0f)
            {
                hazard.transform.right = velocity;
                hazard.Hit(ballCollider);
            }
        }

        /// <summary>The way the shot was going, so a shot through it at him sends it at him.</summary>
        private void Launch(Vector2 shot, float speed, Vector2 toBall)
        {
            PlayerDamage attacker = ball.GetComponentInChildren<PlayerDamage>();
            hit = attacker.HitDamage(baron.Health, speed) * baron.guardedDamage * baron.boulderHit;
            velocity = shot / speed * CurlingStone.LaunchedSpeed(speed);
            ball.Body.velocity = Vector2.Reflect(shot, toBall) * 0.5f;
            SpriteFx.Spawn(Frames("Dust-Sheet_"), ball.Body.position, 14f, "Player", -1);
            GameFeel.HitStop(0.05f);
            GameFeel.Shake(0.25f);
        }
    }

    // ------------------------------------------------------------------ the head (phase 3)

    private void TickAim()
    {
        if (timer > aimLockTime * EnemyDifficulty.Telegraph)
        {
            Vector2 to = EnemyDifficulty.LeadTarget(ball) - Centre;
            aim = to.sqrMagnitude > 0.01f ? to.normalized : aim;
            FaceTowards(body.position + aim);
        }

        PlaceLane(lane, Centre + aim * circle.radius, aim, circle.radius * 2f);
        lane.enabled = true;
        if (timer <= 0f)
        {
            mode = Mode.Roll;
            timer = rollTime;
            spitTimer = spitEvery;
            lane.enabled = false;
            GameFeel.Shake(0.2f);
            SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position, 14f, "Enemy", 3);
        }
    }

    private float RollSpeed => launchSpeed * timer / rollTime;

    private void Roll(float dt)
    {
        if (timer <= 0f)
        {
            Pack();
            return;
        }

        Vector2 velocity = aim * RollSpeed;
        Vector2 at = Geometry.Roll(Centre, ref velocity, circle.radius, dt, 1f, out bool bounced);
        body.MovePosition(at - circle.offset);
        if (bounced)
        {
            aim = velocity.normalized;
            FaceTowards(body.position + aim);
            GameFeel.Shake(0.15f);
            SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 14f, "Enemy", 3);
        }

        spitTimer -= dt;
        if (spitTimer <= 0f)
        {
            spitTimer = spitEvery;
            Spit();
        }
    }

    private void Spit()
    {
        Vector2 mouth = OnBody(Mouth);
        Vector2 to = BallPosition - mouth;
        if (!BallInReach() || to.magnitude < SpitClear)
        {
            return;
        }

        spatAt = Time.time;
        int lumps = fanNext ? 3 : 1;
        fanNext = !fanNext;
        for (int i = 0; i < lumps; i++)
        {
            Vector2 way = Quaternion.Euler(0f, 0f, (i - (lumps - 1) * 0.5f) * coalFanAngle) * to.normalized;
            RangeBall.Fire(Frames("Coal"), mouth, way * coalSpeed, coalDamage, coalLife, 0, this);
        }
    }

    protected override void AfterTick()
    {
        if (mode != Mode.Roll || Transitioning || RollSpeed < HarmlessBelow || !CanTouchBall)
        {
            return;
        }

        float reach = circle.radius + contactReach;
        if ((BallPosition - Centre).sqrMagnitude <= reach * reach && !BallOverpowers())
        {
            KnockBall(AsideFrom(aim) * headShove, headDamage, true);
        }
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        lane.enabled = false;
        mode = Mode.Wait;
        if (phase >= 3)
        {
            BurstBoulder();
        }
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        TakeShape();
        staggered = 0f;
        timer = 0.6f;
        if (phase == 2)
        {
            BreakOff();
        }
        else
        {
            BurstFx(Centre); // the rest of his body
        }
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        circle.enabled = false;
        lane.enabled = false;
        BurstBoulder();
        RangeBall.DropFrom(this);
        drifts.ForEach(course.MeltDrift);
        drifts.Clear();

        // The dying frames have no hat.
        StartCoroutine(HatFlight());
        yield return Shudder(sr, Find("Baron_Death0"));
        sr.sprite = Find("Baron_Death1");
        yield return new WaitForSeconds(0.25f);

        // What's left stays as scenery the ball rolls over (it might be lying on the cup).
        sr.sprite = Find("Baron_Corpse0");
        BurstFx(body.position);
        GameFeel.HitStop(0.1f);
        mode = Mode.Dead;
        gameObject.tag = "Untagged";
        ObstacleUtil.SortOnGround(sr, -2);
        CompleteDefeat();
    }

    private IEnumerator HatFlight()
    {
        SpriteRenderer hat = NewProp("Baron's Hat", "Enemy", 3);
        hat.sprite = Find("BaronHat0");
        hat.enabled = true;
        yield return Toss(hat, body.position + Vector2.up * (shape.Stars - 0.6f), ClampToArena(body.position + new Vector2(-1.5f * facing, -0.3f), 0.6f),
                          0.6f, 1.4f, 540f, 15f);
        ObstacleUtil.SortOnGround(hat, -1);
    }

    // ------------------------------------------------------------------ visuals

    private void Update()
    {
        if (!Ready || mode == Mode.Dead || mode == Mode.Dying)
        {
            return;
        }

        animTime += Time.deltaTime * StatusSpeed;
        if (lane.enabled)
        {
            PulseLane(lane, timer <= aimLockTime * EnemyDifficulty.Telegraph);
        }

        Animate();
    }

    private void Animate()
    {
        float shake = 0f;
        if (Transitioning || Time.time < hurtUntil)
        {
            Show("Hurt", 0f, 1f);
        }
        else if (mode == Mode.Throw)
        {
            bool released = thrown > 0 && timer > throwGap - FollowThrough;
            Show("Throw", released ? 1f : 0f, 1f);
        }
        else if (mode == Mode.Pack)
        {
            Show("Pack", animTime, 6f);
        }
        else if (mode == Mode.Roll)
        {
            bool spat = Time.time < spatAt + FollowThrough;
            if (spat || spitTimer < 0.15f)
            {
                Show("Spit", spat ? 1f : 0f, 1f);
            }
            else
            {
                Show("Roll", animTime, 12f);
            }
        }
        else
        {
            Show("Idle", animTime, 3f);
            shake = mode == Mode.Aim ? (Mathf.FloorToInt(animTime * 30f) % 2 == 0 ? -0.04f : 0.04f) : 0f;
        }

        sr.transform.localPosition = new Vector3(shake, 0f, 0f);
        sr.flipX = facing < 0;
    }

    private void Show(string pose, float time, float fps)
    {
        if (pose != shownPose || shape != shownShape)
        {
            shownPose = pose;
            shownShape = shape;
            string sprites = shape.Sprites + pose;
            poseFrames = Frames(sprites) ?? new[] { Find(sprites) }; // "Hurt" is a single unnumbered sprite
        }

        sr.Loop(poseFrames, time, fps);
    }
}
