using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Windsock (Phase 8c enemy boss, built from the wind flag): a giant windsock on a pole in the
/// middle of the arena. It never moves: the fight is about controlling the ball in its wind.
///   1. Sweep     -> its gust cone sweeps round like a lighthouse beam, blowing the ball away. A
///                   ball the gust slams into a wall gets hurt.
///   2. Crosswind -> (below 2/3 HP) wind across the whole arena that turns every 5 s (an arrow
///                   shows the new way 1 s ahead); the sock points downwind and gusts that way.
///                   Two small tornadoes roam and fling the ball.
///   3. Hurricane -> (below 1/3 HP) the wind circles the windsock, so the ball orbits it unless
///                   it's hit hard, and debris (branches, tees) spirals in across the arena.
/// Every few seconds it takes a huge breath that pulls the ball in, then hangs limp for a moment:
/// those are its openings. Ball hits only do half damage otherwise (blessings always hit in full).
/// BossBase handles phases, freezing and the defeat.
/// </summary>
public class Windsock : BossBase
{
    private enum Mode { Intro, Blow, Inhale, Winded, Dying, Dead }

    public const string BossName = "THE WINDSOCK";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "WINDSOCK TORN!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "HURRICANE!" : "CROSSWINDS!";
        subtitle = phase >= 3 ? "HIT HARD TO BREAK FREE" : "AND TORNADOES";
        return phase >= 2;
    }

    [Header("Sweep (phase 1)")]
    [Tooltip("How fast the gust cone turns (degrees/s).")]
    [SerializeField] private float sweepSpeed = 35f;
    [Tooltip("Half the gust cone's opening angle (degrees).")]
    [SerializeField] private float gustHalfAngle = 22f;
    [SerializeField] private float gustRange = 14f;
    [Tooltip("Speed added at once when the gust first catches the ball (point-blank).")]
    [SerializeField] private float gustKick = 4f;
    [Tooltip("Push while the ball stays in the gust (units/s²), at point-blank range.")]
    [SerializeField] private float gustPush = 16f;
    [Tooltip("Kick and push at the far end, as a fraction of point-blank.")]
    [SerializeField, Range(0f, 1f)] private float gustFarStrength = 0.35f;
    [SerializeField] private float introTime = 1.0f;

    [Header("Wall slams")]
    [Tooltip("A ball the gust has had hold of in the last this-many seconds is hurt when it hits a wall.")]
    [SerializeField] private float gustMemory = 0.8f;
    [SerializeField] private float slamDamage = 8f;
    [Tooltip("Only a wall hit at least this fast hurts.")]
    [SerializeField] private float slamSpeed = 2.5f;
    [SerializeField] private float slamCooldown = 1f;

    [Header("Breath (the opening)")]
    [SerializeField] private float breathInterval = 8f;
    [SerializeField] private float enragedBreathInterval = 7f;
    [Tooltip("How long it breathes in, pulling the ball towards it.")]
    [SerializeField] private float inhaleTime = 1.8f;
    [SerializeField] private float inhalePull = 2.6f;
    [Tooltip("The pull fades out this close to the pole, so the ball doesn't yo-yo through it.")]
    [SerializeField] private float inhaleFade = 1.2f;
    [Tooltip("It hangs limp this long after the breath.")]
    [SerializeField] private float windedTime = 1.0f;
    [Tooltip("Ball hits outside its openings (breathing in, hanging limp) deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;

    [Header("Crosswind (phase 2)")]
    [Tooltip("Wind across the whole arena (units/s²). Above about 1.25 a resting ball runs away with it.")]
    [SerializeField] private float crosswind = 1.0f;
    [SerializeField] private float windChangeEvery = 5f;
    [Tooltip("The arrow shows the new direction this long before the wind turns.")]
    [SerializeField] private float windWarning = 1f;
    [Tooltip("How fast the sock swings round to a new wind (degrees/s).")]
    [SerializeField] private float swingSpeed = 200f;

    [Header("Tornadoes (phase 2)")]
    [SerializeField] private int tornadoCount = 2;
    [SerializeField] private float tornadoSpeed = 1.5f;
    [SerializeField] private float tornadoRadius = 0.55f;
    [SerializeField] private float tornadoDamage = 8f;
    [SerializeField] private float tornadoFling = 9f;
    [SerializeField] private float tornadoCooldown = 1.2f;

    [Header("Hurricane (phase 3)")]
    [Tooltip("Most push round the windsock (units/s²), while the ball is slower than orbitSpeed.")]
    [SerializeField] private float spinPush = 1.6f;
    [Tooltip("The wind carries the ball round no faster than this: keep it under the ball's 3 u/s rolling-shot speed, or it can't be hit again.")]
    [SerializeField] private float orbitSpeed = 2.2f;
    [Tooltip("Damps the ball's speed in and out of the orbit (1/s).")]
    [SerializeField] private float radialDamping = 1f;
    [Tooltip("The orbit it pulls the ball onto (tiles from the pole). The standard arena is 12 tall, so 5 leaves a tile to the walls.")]
    [SerializeField] private float orbitRadius = 5f;
    [SerializeField] private float orbitPull = 0.8f;
    [SerializeField] private float maxRadialPush = 3f;
    [SerializeField] private float debrisEvery = 1.1f;
    [SerializeField] private int maxDebris = 5;
    [SerializeField] private float debrisSpeed = 5.5f;
    [SerializeField] private float debrisLife = 3.5f;
    [SerializeField] private float debrisDamage = 8f;
    [SerializeField] private float debrisKnockback = 7f;
    [SerializeField] private float debrisRadius = 0.45f;

    [Header("Body")]
    [SerializeField] private float bodyRadius = 0.8f;

    private static readonly Vector2 BodyOffset = new Vector2(0f, 0.3f);
    /// <summary>The swivel collar the sock hangs from, above the boss's position (its foot).</summary>
    private static readonly Vector2 CollarOffset = new Vector2(0f, 1.5f);
    private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[1];
    private const float BallReach = 0.15f;

    private BossArt art;
    private SpriteRenderer pole;
    private SpriteRenderer sock;
    private SpriteRenderer arrow;
    private CircleCollider2D circle;

    private Mode mode = Mode.Intro;
    private float timer;
    private float animTime;
    private float breathTimer;
    private float sockAngle;
    private int sockSide = 1;
    private float hurtUntil;
    private float streakTimer;

    private float gustedUntil = -1f;
    private float lastInGust = -1f;
    private float slamReadyAt;
    private bool subscribed;

    private float windAngle;
    private float nextWindAngle;
    private float windTimer;
    private bool warning;

    private class Tornado
    {
        public SpriteRenderer Renderer;
        public Vector2 Position;
        public Vector2 Target;
        public float Retarget;
        public float ReadyAt;
    }

    private class Debris
    {
        public SpriteRenderer Renderer;
        public float Angle;
        public float StartRadius;
        public float Age;
        public float Spin;
        public bool Spent;
        public Vector2 Velocity;
    }

    private readonly List<Tornado> tornadoes = new List<Tornado>();
    private readonly List<Debris> debris = new List<Debris>();
    private float debrisTimer;

    public static Windsock Create(BossContext context, Vector2 position)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("The Windsock", context.PropRoot, position);
        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer pole = NewRenderer("Pole", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer sock = NewRenderer("Sock", go.transform, "Enemy", 2, flashMaterial);
        sock.transform.localPosition = CollarOffset;

        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.8f;
        circle.offset = BodyOffset;
        AddHealthParts(go, context.Health);

        Windsock windsock = go.AddComponent<Windsock>();
        windsock.art = art;
        windsock.pole = pole;
        windsock.sock = sock;
        windsock.circle = circle;
        windsock.SetBodyParts(pole, sock);
        windsock.Init(context);
        return windsock;
    }

    private void Init(BossContext context)
    {
        InitBoss(context);
        AddOpeningStars(CollarOffset + new Vector2(0f, 0.85f), 1.6f);
        circle.radius = bodyRadius;
        Health.DamageFilters.Add(damage => Health.TakingBlessingDamage || IsOpen ? damage : damage * guardedDamage);
        Health.OnDamaged.AddListener(() =>
        {
            if (!Health.TakingBlessingDamage)
            {
                hurtUntil = Time.time + 0.25f;
            }
        });

        pole.sprite = Find("Windsock_Pole0");
        GameObject arrowObject = new GameObject("Wind Arrow");
        arrowObject.transform.SetParent(context.PropRoot, false);
        arrowObject.transform.position = context.Anchor + new Vector2(0f, 3.4f);
        arrow = arrowObject.AddComponent<SpriteRenderer>();
        arrow.sprite = Find("WindArrow0");
        arrow.sortingLayerName = "Ability";
        arrow.sortingOrder = 6;
        arrow.enabled = false;

        if (ball != null)
        {
            ball.OnBounce += HandleBallBounce;
            subscribed = true;
        }

        // It starts facing away from the ball, so the first sweep doesn't open on it.
        Vector2 fromBall = body.position - BallPosition;
        sockAngle = Mathf.Atan2(fromBall.y, fromBall.x) * Mathf.Rad2Deg;
        mode = Mode.Intro;
        timer = introTime;
        breathTimer = breathInterval;
        Animate();
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;
    /// <summary>Breathing in, or hanging limp after it: ball hits land in full.</summary>
    public bool IsOpen => mode == Mode.Inhale || mode == Mode.Winded;
    protected override bool ShowsOpening => IsOpen;
    private Vector2 Origin => body.position;
    private Vector2 SockDirection => new Vector2(Mathf.Cos(sockAngle * Mathf.Deg2Rad), Mathf.Sin(sockAngle * Mathf.Deg2Rad));

    protected override bool BlocksDamage => mode == Mode.Intro;

    protected override void Tick(float dt)
    {
        timer -= dt;
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    mode = Mode.Blow;
                }

                break;

            case Mode.Blow:
                TickBlow(dt);
                break;

            case Mode.Inhale:
                SpawnInhaleStreaks(dt);
                if (timer <= 0f)
                {
                    mode = Mode.Winded;
                    timer = windedTime;
                    GameFeel.Shake(0.1f);
                }

                break;

            case Mode.Winded:
                if (timer <= 0f)
                {
                    mode = Mode.Blow;
                    breathTimer = Enraged ? enragedBreathInterval : breathInterval;
                    SpriteFx.Spawn(Frames("Dust-Sheet_"), Origin + CollarOffset, 14f, "Enemy", 3);
                }

                break;
        }

        TickTornadoes(dt);
    }

    private void TickBlow(float dt)
    {
        if (Phase == 1)
        {
            sockAngle = Mathf.Repeat(sockAngle + sweepSpeed * dt + 180f, 360f) - 180f;
        }
        else if (Phase == 2)
        {
            TickCrosswind(dt);
            sockAngle = Mathf.MoveTowardsAngle(sockAngle, windAngle, swingSpeed * dt);
        }
        else
        {
            sockAngle = Mathf.Repeat(sockAngle + 260f * dt + 180f, 360f) - 180f; // the eye of the storm
            TickDebrisSpawns(dt);
        }

        SpawnStreaks(dt);
        breathTimer -= dt;
        if (breathTimer <= 0f && BallInPlay())
        {
            mode = Mode.Inhale;
            timer = inhaleTime;
            warning = false;
            arrow.enabled = false;
            GameFeel.Shake(0.15f);
        }
    }

    // ------------------------------------------------------------------ wind on the ball

    protected override void AfterTick()
    {
        TickDebris(Time.fixedDeltaTime * StatusSpeed);
        if (ball == null)
        {
            return;
        }

        ball.WindPush = BallInReach() && !Transitioning ? WindOnBall() * StatusSpeed : Vector2.zero;
    }

    private Vector2 WindOnBall()
    {
        Vector2 toBall = BallPosition - Origin;
        float distance = toBall.magnitude;
        switch (mode)
        {
            case Mode.Inhale:
                return distance > 0.05f ? -toBall / distance * inhalePull * Mathf.Clamp01(distance / inhaleFade) : Vector2.zero;
            case Mode.Blow:
                break;
            default:
                return Vector2.zero;
        }

        if (Phase >= 3)
        {
            return Hurricane(toBall, distance);
        }

        Vector2 push = Gust(toBall, distance);
        if (Phase == 2)
        {
            push += AngleDirection(windAngle) * crosswind;
        }

        return push;
    }

    /// <summary>The cone along the sock: a kick when it first catches the ball, then a steady push.</summary>
    private Vector2 Gust(Vector2 toBall, float distance)
    {
        if (distance < 0.001f || distance > gustRange)
        {
            return Vector2.zero;
        }

        float slack = Mathf.Atan2(0.25f, distance) * Mathf.Rad2Deg;
        if (Vector2.Angle(SockDirection, toBall) > gustHalfAngle + slack || WallBetween(Origin, BallPosition))
        {
            return Vector2.zero;
        }

        Vector2 away = toBall / distance;
        float strength = Mathf.Lerp(1f, gustFarStrength, Mathf.Clamp01(distance / gustRange));
        if (Time.time > lastInGust + 0.3f)
        {
            ball.Body.velocity += away * gustKick * strength;
            GameFeel.Shake(0.12f);
        }

        lastInGust = Time.time;
        gustedUntil = Time.time + gustMemory;
        return away * gustPush * strength;
    }

    /// <summary>Round and round the windsock, pulled onto an orbit: a hard hit still breaks free.</summary>
    private Vector2 Hurricane(Vector2 toBall, float distance)
    {
        if (distance < 0.3f)
        {
            return Vector2.zero;
        }

        Vector2 radial = toBall / distance;
        Vector2 tangent = new Vector2(-radial.y, radial.x); // anticlockwise
        Vector2 velocity = ball.Body.velocity;
        float tangentialSpeed = Vector2.Dot(velocity, tangent);
        float radialSpeed = Vector2.Dot(velocity, radial);
        // Carried round up to orbitSpeed and no faster, so the ball can always be hit again.
        float spin = Mathf.Clamp((orbitSpeed - tangentialSpeed) * 2f, 0f, spinPush);
        float inward = orbitPull * (distance - orbitRadius) + tangentialSpeed * tangentialSpeed / distance
                       + radialSpeed * radialDamping;
        inward = Mathf.Clamp(inward, -maxRadialPush, maxRadialPush);
        return tangent * spin - radial * inward;
    }

    private void HandleBallBounce(Collision2D collision)
    {
        if (Time.time > gustedUntil || Time.time < slamReadyAt || IsDying || IsDefeated || !BallInReach())
        {
            return;
        }

        if (collision.collider == null || collision.collider.gameObject.layer != LayerMask.NameToLayer("Wall")
            || collision.relativeVelocity.magnitude < slamSpeed)
        {
            return;
        }

        slamReadyAt = Time.time + slamCooldown;
        Vector2 at = collision.contactCount > 0 ? collision.GetContact(0).point : BallPosition;
        SpriteFx.Spawn(Frames("Dust-Sheet_"), at, 16f, "Enemy", 3);
        HealthController ballHealth = ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(slamDamage))
        {
            GameFeel.HitStop(0.04f);
        }

        GameFeel.Shake(0.3f);
    }

    // ------------------------------------------------------------------ crosswind (phase 2)

    private void TickCrosswind(float dt)
    {
        windTimer -= dt;
        if (!warning && windTimer <= windWarning * EnemyDifficulty.Telegraph)
        {
            warning = true;
            nextWindAngle = PickWind(windAngle);
            arrow.transform.rotation = Quaternion.Euler(0f, 0f, nextWindAngle);
        }

        if (windTimer <= 0f)
        {
            windAngle = nextWindAngle;
            windTimer = windChangeEvery;
            warning = false;
            GameFeel.Shake(0.15f);
        }
    }

    /// <summary>One of the 8 compass directions, at least 90° away from the current one.</summary>
    private static float PickWind(float current)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angle = Random.Range(0, 8) * 45f - 180f;
            if (Mathf.Abs(Mathf.DeltaAngle(angle, current)) >= 90f)
            {
                return angle;
            }
        }

        return current + 180f;
    }

    // ------------------------------------------------------------------ tornadoes (phase 2)

    private void SpawnTornadoes()
    {
        Vector2[] spots =
        {
            new Vector2(Arena.xMin + Arena.width * 0.25f, Arena.yMin + Arena.height * 0.75f),
            new Vector2(Arena.xMin + Arena.width * 0.75f, Arena.yMin + Arena.height * 0.25f),
            new Vector2(Arena.xMin + Arena.width * 0.25f, Arena.yMin + Arena.height * 0.25f),
            new Vector2(Arena.xMin + Arena.width * 0.75f, Arena.yMin + Arena.height * 0.75f),
        };

        // The spots farthest from the ball first.
        System.Array.Sort(spots, (a, b) => (b - BallPosition).sqrMagnitude.CompareTo((a - BallPosition).sqrMagnitude));
        for (int i = 0; i < tornadoCount && i < spots.Length; i++)
        {
            SpriteRenderer renderer = NewProp("Tornado", "Enemy", 3);
            renderer.transform.position = spots[i];
            renderer.enabled = true;
            SpriteFx.Spawn(Frames("Dust-Sheet_"), spots[i], 14f, "Enemy", 3);
            tornadoes.Add(new Tornado
            {
                Renderer = renderer,
                Position = spots[i],
                Target = RandomArenaPoint(1.5f),
                Retarget = 4f,
                ReadyAt = Time.time + 0.6f,
            });
        }
    }

    private void TickTornadoes(float dt)
    {
        if (Phase != 2)
        {
            return;
        }

        foreach (Tornado tornado in tornadoes)
        {
            tornado.Retarget -= dt;
            if (tornado.Retarget <= 0f || (tornado.Position - tornado.Target).sqrMagnitude < 0.04f)
            {
                tornado.Target = RandomArenaPoint(1.5f);
                tornado.Retarget = 4f;
            }

            Vector2 next = Vector2.MoveTowards(tornado.Position, tornado.Target, tornadoSpeed * dt);
            if (mode == Mode.Blow)
            {
                next += AngleDirection(windAngle) * 0.5f * dt; // blown along a little
            }

            tornado.Position = ClampToArena(next, 1.2f);
            tornado.Renderer.transform.position = tornado.Position;

            if (!BallInReach() || Time.time < tornado.ReadyAt)
            {
                continue;
            }

            Vector2 away = BallPosition - (tornado.Position + new Vector2(0f, 0.3f));
            float reach = tornadoRadius + BallReach;
            if (away.sqrMagnitude > reach * reach)
            {
                continue;
            }

            // Flung round the spin and outwards.
            tornado.ReadyAt = Time.time + tornadoCooldown;
            Vector2 outward = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;
            Vector2 spin = new Vector2(-outward.y, outward.x);
            HurtBall(tornadoDamage, (spin * 0.8f + outward * 0.6f).normalized * tornadoFling, false);
        }
    }

    /// <summary>Phase 3: the tornadoes are sucked into the hurricane.</summary>
    private IEnumerator SwallowTornadoes()
    {
        List<Tornado> swallowed = new List<Tornado>(tornadoes);
        tornadoes.Clear();
        const float time = 0.8f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            foreach (Tornado tornado in swallowed)
            {
                if (tornado.Renderer != null)
                {
                    tornado.Renderer.transform.position = Vector2.Lerp(tornado.Position, Origin, t / time);
                    tornado.Renderer.transform.localScale = Vector3.one * (1f - t / time);
                }
            }

            yield return null;
        }

        foreach (Tornado tornado in swallowed)
        {
            if (tornado.Renderer != null)
            {
                Destroy(tornado.Renderer.gameObject);
            }
        }
    }

    // ------------------------------------------------------------------ hurricane debris (phase 3)

    private void TickDebrisSpawns(float dt)
    {
        debrisTimer -= dt;
        if (debrisTimer > 0f)
        {
            return;
        }

        debrisTimer = debrisEvery;
        debris.RemoveAll(d => d.Renderer == null);
        if (debris.Count >= maxDebris)
        {
            return;
        }

        SpriteRenderer renderer = NewProp("Debris", "Ability", 3);
        renderer.sprite = Find(Random.value < 0.5f ? "Debris_Branch0" : "Debris_Tee0");
        renderer.enabled = true;
        debris.Add(new Debris
        {
            Renderer = renderer,
            Angle = Random.value * Mathf.PI * 2f,
            StartRadius = Random.Range(6f, 7f),
            Spin = Random.Range(360f, 720f) * (Random.value < 0.5f ? -1f : 1f),
        });
    }

    /// <summary>Debris spirals in anticlockwise, on a squashed circle (the arena is wider than tall).</summary>
    private void TickDebris(float dt)
    {
        for (int i = debris.Count - 1; i >= 0; i--)
        {
            Debris piece = debris[i];
            if (piece.Renderer == null)
            {
                debris.RemoveAt(i);
                continue;
            }

            piece.Age += dt;
            float t = piece.Age / debrisLife;
            if (t >= 1f || IsDying)
            {
                Destroy(piece.Renderer.gameObject);
                debris.RemoveAt(i);
                continue;
            }

            float radius = Mathf.Lerp(piece.StartRadius, 1.2f, t);
            piece.Angle += Mathf.Min(debrisSpeed / radius, 2.5f) * dt;
            Vector2 before = piece.Renderer.transform.position;
            Vector2 at = Origin + new Vector2(Mathf.Cos(piece.Angle) * radius, Mathf.Sin(piece.Angle) * radius * 0.62f);
            piece.Velocity = dt > 0f ? (at - before) / dt : Vector2.zero;
            piece.Renderer.transform.position = at;
            piece.Renderer.transform.Rotate(0f, 0f, piece.Spin * dt);
            float fade = Mathf.Min(1f, piece.Age / 0.3f, (debrisLife - piece.Age) / 0.3f);
            piece.Renderer.color = new Color(1f, 1f, 1f, fade);

            // Harmless while it fades in or out; each piece hits once.
            if (piece.Spent || fade < 1f || !BallInReach())
            {
                continue;
            }

            if (ShotShields.Catch(at, piece.Velocity, this, new[] { piece.Renderer.sprite }))
            {
                piece.Spent = true;
                piece.Renderer.enabled = false; // it flies back as the shield's own shot
                continue;
            }

            float reach = debrisRadius + BallReach;
            if ((BallPosition - at).sqrMagnitude <= reach * reach)
            {
                piece.Spent = true;
                Vector2 direction = piece.Velocity.sqrMagnitude > 0.01f ? piece.Velocity.normalized : (BallPosition - at).normalized;
                HurtBall(debrisDamage, direction * debrisKnockback, false);
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private void HurtBall(float damage, Vector2 velocity, bool heavy)
    {
        ball.Body.velocity = velocity;
        HealthController ballHealth = ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(damage))
        {
            GameFeel.HitStop(heavy ? 0.06f : 0.04f);
        }

        GameFeel.Shake(heavy ? 0.35f : 0.22f);
    }

    private static Vector2 AngleDirection(float degrees)
    {
        float radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private Vector2 RandomArenaPoint(float margin)
    {
        return new Vector2(Random.Range(Arena.xMin + margin, Arena.xMax - margin),
                           Random.Range(Arena.yMin + margin, Arena.yMax - margin));
    }

    private Vector2 ClampToArena(Vector2 point, float margin)
    {
        return new Vector2(Mathf.Clamp(point.x, Arena.xMin + margin, Arena.xMax - margin),
                           Mathf.Clamp(point.y, Arena.yMin + margin, Arena.yMax - margin));
    }

    private static bool WallBetween(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        return distance > 0.001f && Physics2D.Raycast(from, delta / distance, WallFilter, RayHits, distance) > 0;
    }

    private static float WallDistance(Vector2 from, Vector2 direction, float max)
    {
        return Physics2D.Raycast(from, direction, WallFilter, RayHits, max) > 0 ? RayHits[0].distance : max;
    }

    private SpriteRenderer NewProp(string name, string layer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(Context.PropRoot, false);
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = layer;
        renderer.sortingOrder = order;
        renderer.enabled = false;
        return renderer;
    }

    // ------------------------------------------------------------------ wind streaks

    private void SpawnStreaks(float dt)
    {
        Sprite[] frames = Frames("WindStreak-Sheet_");
        if (frames == null)
        {
            return;
        }

        streakTimer -= dt;
        while (streakTimer <= 0f)
        {
            if (Phase >= 3)
            {
                streakTimer += 0.03f;
                float a = Random.value * Mathf.PI * 2f;
                float r = Random.Range(1.5f, 6.5f);
                Vector2 at = Origin + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.62f);
                Vector2 tangent = new Vector2(-Mathf.Sin(a), Mathf.Cos(a) * 0.62f).normalized;
                DriftFx.Spawn(frames, at, tangent * 8f, 0.35f, "Ability", 3, 0.8f);
                continue;
            }

            streakTimer += Phase == 2 ? 0.045f : 0.035f;
            // The gust down the sock...
            float spread = Random.Range(-gustHalfAngle, gustHalfAngle);
            Vector2 direction = AngleDirection(sockAngle + spread);
            Vector2 start = Origin + direction * Random.Range(0.3f, 1.0f);
            float reach = WallDistance(start, direction, gustRange);
            DriftFx.Spawn(frames, start, direction * 11f, Mathf.Max(0.05f, reach / 11f), "Ability", 3);

            // ...and, in phase 2, the wind over the whole arena.
            if (Phase == 2 && Random.value < 0.6f)
            {
                Vector2 wind = AngleDirection(windAngle);
                DriftFx.Spawn(frames, RandomArenaPoint(0.5f), wind * 6f, 0.5f, "Ability", 3, 0.65f);
            }
        }
    }

    private void SpawnInhaleStreaks(float dt)
    {
        Sprite[] frames = Frames("WindStreak-Sheet_");
        if (frames == null)
        {
            return;
        }

        streakTimer -= dt;
        while (streakTimer <= 0f)
        {
            streakTimer += 0.04f;
            Vector2 direction = Random.insideUnitCircle.normalized;
            float distance = Random.Range(2.5f, 5.5f);
            const float life = 0.3f;
            DriftFx.Spawn(frames, Origin + direction * distance, -direction * (distance - 0.5f) / life, life, "Ability", 3, 0.85f);
        }
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        mode = Mode.Blow;
        warning = false;
        arrow.enabled = false;
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        breathTimer = Enraged ? enragedBreathInterval : breathInterval;
        if (phase == 2)
        {
            windAngle = PickWind(sockAngle + 180f);
            windTimer = windChangeEvery;
            SpawnTornadoes();
        }
        else if (phase >= 3)
        {
            StartCoroutine(SwallowTornadoes());
            debrisTimer = 0.6f;
        }
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        circle.enabled = false;
        arrow.enabled = false;
        if (ball != null)
        {
            ball.WindPush = Vector2.zero;
        }

        foreach (Tornado tornado in tornadoes)
        {
            if (tornado.Renderer != null)
            {
                SpriteFx.Spawn(Frames("Dust-Sheet_"), tornado.Position, 14f, "Enemy", 3);
                Destroy(tornado.Renderer.gameObject);
            }
        }

        tornadoes.Clear();
        foreach (Debris piece in debris)
        {
            if (piece.Renderer != null)
            {
                Destroy(piece.Renderer.gameObject);
            }
        }

        debris.Clear();

        // It flaps wildly, then the sock tears off the collar and blows away; the bare pole stays.
        for (int i = 0; i < 10; i++)
        {
            sock.sprite = Find(i % 2 == 0 ? "Windsock_Hurt" : "Windsock_Blow" + (i % 4));
            sock.transform.localPosition = (Vector3)CollarOffset + new Vector3(i % 2 == 0 ? -0.06f : 0.06f, 0f, 0f);
            if (flash != null && i % 3 == 0)
            {
                flash.Flash();
            }

            GameFeel.Shake(0.1f);
            yield return new WaitForSeconds(0.09f);
        }

        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.08f);
        pole.sprite = Find("Windsock_PoleBare0");
        StartCoroutine(SockFlight());
        yield return new WaitForSeconds(0.7f);
        mode = Mode.Dead;
        gameObject.tag = "Untagged";
        CompleteDefeat();
    }

    /// <summary>The torn sock tumbles away on the last of the wind and fades out.</summary>
    private IEnumerator SockFlight()
    {
        sock.transform.SetParent(Context.PropRoot, true);
        sock.sprite = Find("Windsock_Torn");
        sock.flipX = false;
        Vector2 from = sock.transform.position;
        Vector2 drift = SockDirection;
        if (drift.y < 0.2f)
        {
            drift = (drift + Vector2.up * 0.6f).normalized;
        }

        const float time = 1.4f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            sock.transform.position = from + drift * (k * 7f) + Vector2.up * Mathf.Sin(k * Mathf.PI * 3f) * 0.4f;
            sock.transform.rotation = Quaternion.Euler(0f, 0f, k * 600f);
            sock.color = new Color(1f, 1f, 1f, 1f - k * k);
            yield return null;
        }

        Destroy(sock.gameObject);
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            if (subscribed)
            {
                ball.OnBounce -= HandleBallBounce;
            }

            ball.WindPush = Vector2.zero;
        }

        if (arrow != null)
        {
            Destroy(arrow.gameObject);
        }

        foreach (Tornado tornado in tornadoes)
        {
            if (tornado.Renderer != null)
            {
                Destroy(tornado.Renderer.gameObject);
            }
        }

        foreach (Debris piece in debris)
        {
            if (piece.Renderer != null)
            {
                Destroy(piece.Renderer.gameObject);
            }
        }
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

        // The phase 2 warning arrow blinks for the last second before the wind turns.
        arrow.enabled = warning && mode == Mode.Blow && !Transitioning && Mathf.FloorToInt(animTime * 8f) % 2 == 0;

        Sprite[] tornadoFrames = Frames("Tornado");
        if (tornadoFrames != null)
        {
            foreach (Tornado tornado in tornadoes)
            {
                tornado.Renderer.sprite = tornadoFrames[Mathf.FloorToInt(animTime * 12f) % tornadoFrames.Length];
            }
        }
    }

    private void Animate()
    {
        string prefix = Enraged ? "WindsockRage_" : "Windsock_";
        Sprite sprite;
        float angle = sockAngle;
        bool shaking = false;
        if (Transitioning)
        {
            sprite = Find(prefix + "Hurt");
            shaking = true;
        }
        else
        {
            switch (mode)
            {
                case Mode.Intro:
                    sprite = timer > introTime * 0.4f ? Frame("Windsock_Limp", 3f) : Frame("Windsock_Breath", 6f);
                    if (timer > introTime * 0.4f)
                    {
                        angle = sockSide > 0 ? 0f : 180f;
                    }

                    break;
                case Mode.Inhale:
                    sprite = Frame(prefix + "Breath", 6f);
                    shaking = true;
                    break;
                case Mode.Winded:
                    sprite = Frame("Windsock_Limp", 3f);
                    angle = sockSide > 0 ? 0f : 180f; // hangs straight down off the collar
                    break;
                default:
                    sprite = Time.time < hurtUntil ? Find(prefix + "Hurt") : Frame(prefix + "Blow", Enraged ? 14f : 10f);
                    break;
            }
        }

        if (sprite != null)
        {
            sock.sprite = sprite;
        }

        // Pixel art reads badly upside down: mirror a sock pointing left instead of rotating past 90°.
        angle = Mathf.DeltaAngle(0f, angle);
        bool left = Mathf.Abs(angle) > 90f;
        if (mode != Mode.Winded && mode != Mode.Intro)
        {
            sockSide = left ? -1 : 1;
        }

        sock.flipX = left;
        sock.transform.localRotation = Quaternion.Euler(0f, 0f, left ? angle - 180f * Mathf.Sign(angle) : angle);
        float jitter = shaking ? (Mathf.FloorToInt(animTime * 30f) % 2 == 0 ? -0.05f : 0.05f) : 0f;
        sock.transform.localPosition = (Vector3)CollarOffset + new Vector3(jitter, 0f, 0f);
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
