using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Gopher Queen (Phase 8c enemy boss, built from the gopher): a 2x2-tile gopher in a red cape
/// and a gold tiara, fought in an arena with 6 burrows ('o' cells, BossArenas.Burrows).
///   1. Whack-a-mole -> she tunnels between burrows (only her mound and its dirt trail show), the
///                      burrow shakes, then she pops out for 3 s and spits 3 dirt clods
///                      straight at the ball, 0.75 s apart, which leaves her dizzy (stars).
///                      Surfacing bites the ball if it's on the burrow.
///   2. Decoys       -> (below 2/3 HP) 3 burrows shake at once: she comes out of one, the others
///                      each spit out a gopher. Every dive also sends a big mound after the ball,
///                      which shakes and erupts under it.
///   3. Cave-in      -> (below 1/3 HP) the arena's edge cells crumble into rubble (rough), she
///                      surfaces more often and bites twice.
/// She can only be hurt while she's up. A ball hit makes her duck back down a moment later, so
/// each surfacing is one chance (blessings don't send her down). BossBase handles phases,
/// freezing and the defeat.
/// </summary>
public class GopherQueen : BossBase
{
    private enum Mode { Intro, Tunnel, Shake, Up, Dive, Dying, Dead }

    public const string BossName = "GOPHER QUEEN";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "QUEEN DETHRONED!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "CAVE-IN!" : "ROYAL DECOYS!";
        subtitle = phase >= 3 ? "THE EDGES ARE CRUMBLING" : "AND A MOUND HUNTS YOU";
        return phase >= 2;
    }

    [Header("Tunnelling")]
    [SerializeField] private float tunnelSpeed = 6f;
    [Tooltip("Pause underground after a dive before she sets off.")]
    [SerializeField] private float restUnderground = 0.5f;
    [SerializeField] private float enragedRest = 0.15f;
    [Tooltip("She surfaces at a random one of this many burrows nearest the ball.")]
    [SerializeField] private int nearestBurrows = 3;
    [SerializeField] private float trailSpacing = 0.55f;
    [SerializeField] private float introTime = 0.9f;

    [Header("Surfacing")]
    [Tooltip("The burrow shakes this long before she pops out (scaled by the band's telegraph multiplier).")]
    [SerializeField] private float shakeTime = 0.6f;
    [SerializeField] private float enragedShakeTime = 0.45f;
    [Tooltip("How long she stays up (and can be hit): all her shots, then dizzy for the rest.")]
    [SerializeField] private float upTime = 5f;
    [SerializeField] private float riseTime = 0.12f;
    [SerializeField] private float diveTime = 0.3f;
    [Tooltip("After a ball hit she ducks back down this much later.")]
    [SerializeField] private float hurtTime = 0.35f;

    [Header("Bite")]
    [SerializeField] private float biteRadius = 1.1f;
    [SerializeField] private float biteDamage = 12f;
    [SerializeField] private float biteKnockback = 7f;
    [SerializeField] private float biteShowTime = 0.25f;
    [Tooltip("Phase 3: a second bite this long after surfacing, with a longer reach (she lunges).")]
    [SerializeField] private float secondBiteDelay = 0.75f;
    [SerializeField] private float secondBiteReach = 1.6f;

    [Header("Spit")]
    [Tooltip("Time after surfacing that she spits her first clod (cheeks puff up for the last 0.25 s before each).")]
    [SerializeField] private float spitDelay = 0.5f;
    [Tooltip("Clods per surfacing, each aimed straight at the ball.")]
    [SerializeField] private int clods = 3;
    [Tooltip("Time between clods.")]
    [SerializeField] private float clodGap = 0.75f;
    [SerializeField] private float clodSpeed = 6.5f;
    [SerializeField] private float clodDamage = 10f;
    [SerializeField] private float clodLife = 3f;

    [Header("Decoys (phase 2+)")]
    [SerializeField] private int decoyBurrows = 2;
    [SerializeField] private int maxGophers = 3;

    [Header("Hunting mound (phase 2+)")]
    [SerializeField] private float moundSpeed = 3.2f;
    [Tooltip("It stops and shakes once this close to the ball, or after chasing this long.")]
    [SerializeField] private float moundReach = 0.3f;
    [SerializeField] private float moundChaseTime = 3f;
    [SerializeField] private float moundShakeTime = 0.55f;
    [SerializeField] private float moundRadius = 1.0f;
    [SerializeField] private float moundDamage = 16f;
    [SerializeField] private float moundKnockback = 8f;

    [Header("Cave-in (phase 3)")]
    [Tooltip("Time for the whole edge ring to crack.")]
    [SerializeField] private float caveInTime = 2.4f;
    [Tooltip("A crack turns to rubble this much later.")]
    [SerializeField] private float crackTime = 0.5f;
    [Tooltip("Rolling drag on the rubble (the course's rough is 1.35).")]
    [SerializeField] private float rubbleDrag = 2.2f;
    [SerializeField] private float enragedTunnelSpeedUp = 1.3f;

    [Header("Body")]
    [SerializeField] private float bodyRadius = 0.7f;

    private static readonly Vector2 BodyOffset = new Vector2(0f, 0.85f);
    private static readonly Vector2 MouthOffset = new Vector2(0f, 1.1f);

    private BossArt art;
    private SpriteRenderer sr;
    private SpriteRenderer stars;
    private CircleCollider2D circle;
    private readonly List<Vector2> burrows = new List<Vector2>();
    private readonly List<SpriteRenderer> decoyMarks = new List<SpriteRenderer>();
    private readonly List<int> decoys = new List<int>();
    private readonly List<HealthController> gophers = new List<HealthController>();

    private Mode mode = Mode.Intro;
    private float timer;
    private float animTime;
    private int burrow;
    private int targetBurrow;
    private bool exposed;
    private float upElapsed;
    private int spat; // clods spat this surfacing
    private bool secondBiteDone;
    private bool hurt;
    private float biteShownUntil;
    private float noBallDamageUntil;
    private float trailCarry;
    private int facing = 1;

    private SpriteRenderer mound;
    private bool moundActive;
    private bool moundShaking;
    private float moundTimer;
    private float moundTrailCarry;

    public static GopherQueen Create(BossContext context, Vector2 position)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("Gopher Queen", context.PropRoot, position);
        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Ground", 7, flashMaterial);
        SpriteRenderer stars = NewRenderer("Dizzy Stars", go.transform, "Ability", 1, null);
        stars.transform.localPosition = new Vector3(0f, 2.15f, 0f);
        stars.transform.localScale = Vector3.one * 1.5f;
        stars.enabled = false;

        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.7f;
        circle.offset = BodyOffset;
        circle.enabled = false;
        AddHealthParts(go, context.Health);

        GopherQueen queen = go.AddComponent<GopherQueen>();
        queen.art = art;
        queen.sr = sr;
        queen.stars = stars;
        queen.circle = circle;
        queen.SetBodyParts(sr);
        queen.Init(context, position);
        return queen;
    }

    private void Init(BossContext context, Vector2 position)
    {
        InitBoss(context);
        AddOpeningStars(new Vector2(0f, 2.15f), 1.5f); // where her own death stars sit
        circle.radius = bodyRadius;
        // Only while she's up: underground she's just a mound on the turf.
        Health.DamageFilters.Add(damage => exposed ? damage : 0f);
        Health.OnDamaged.AddListener(HandleHit);

        BuildBurrows();
        burrow = NearestBurrow(position);
        body.position = burrows[burrow];
        transform.position = burrows[burrow];
        targetBurrow = burrow;

        mound = NewProp("Hunting Mound", "Ground", 7);
        for (int i = 0; i < decoyBurrows; i++)
        {
            decoyMarks.Add(NewProp("Decoy Mound", "Ground", 7));
        }

        // The intro: her burrow shakes, then she pops out.
        mode = Mode.Intro;
        timer = introTime;
        Animate();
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

    /// <summary>A hole for every 'o' on the arena map (6 round the middle if the map has none).</summary>
    private void BuildBurrows()
    {
        if (Context.Map != null)
        {
            foreach (Vector2Int cell in Context.Map.Burrows)
            {
                burrows.Add(new Vector2(Arena.xMin + cell.x + 0.5f, Arena.yMin + cell.y + 0.5f));
            }
        }

        if (burrows.Count < 2)
        {
            burrows.Clear();
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                burrows.Add(Arena.center + new Vector2(Mathf.Cos(a) * 6f, Mathf.Sin(a) * 3.5f));
            }
        }

        Sprite hole = art != null ? art.Find("GopherQueen_Burrow") : null;
        foreach (Vector2 spot in burrows)
        {
            SpriteRenderer renderer = NewProp("Burrow", "Ground", 6);
            renderer.transform.position = spot;
            renderer.sprite = hole;
            renderer.enabled = true;
        }
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;

    /// <summary>Underground, or just after a bite knocked the ball away.</summary>
    protected override bool BlocksDamage => !exposed || Time.time < noBallDamageUntil;
    /// <summary>
    /// Out of clods and dizzy until she dives. The stars wait for this, as on every other boss: she can
    /// be hit the whole time she's up, but stars while she's still spitting read as a stun that doesn't work.
    /// </summary>
    private bool IsDizzy => mode == Mode.Up && exposed && !hurt && spat >= clods && upElapsed >= LastSpitAt + SpitPose;
    protected override bool ShowsOpening => IsDizzy;

    protected override void Tick(float dt)
    {
        timer -= dt;
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    PopUp();
                }

                break;

            case Mode.Tunnel:
                Tunnel(dt);
                break;

            case Mode.Shake:
                if (timer <= 0f)
                {
                    PopUp();
                }

                break;

            case Mode.Up:
                TickUp(dt);
                break;

            case Mode.Dive:
                if (timer <= 0f)
                {
                    BeginTunnel();
                }

                break;
        }

        TickMound(dt);
    }

    private void BeginTunnel()
    {
        mode = Mode.Tunnel;
        timer = Enraged ? enragedRest : restUnderground;
        targetBurrow = NextBurrow();
        trailCarry = 0f;
    }

    private void Tunnel(float dt)
    {
        if (timer > 0f)
        {
            return; // resting after the dive
        }

        Vector2 from = body.position;
        Vector2 to = burrows[targetBurrow];
        float speed = tunnelSpeed * (Enraged ? enragedTunnelSpeedUp : 1f);
        Vector2 next = Vector2.MoveTowards(from, to, speed * dt);
        body.MovePosition(next);
        DropTrail(ref trailCarry, from, next);
        if (Mathf.Abs(next.x - from.x) > 0.01f)
        {
            facing = next.x < from.x ? -1 : 1;
        }

        if ((next - to).sqrMagnitude < 0.0004f)
        {
            burrow = targetBurrow;
            BeginShake();
        }
    }

    private void BeginShake()
    {
        mode = Mode.Shake;
        timer = (Enraged ? enragedShakeTime : shakeTime) * EnemyDifficulty.Telegraph;
        decoys.Clear();
        if (Phase >= 2)
        {
            PickDecoys();
        }
    }

    /// <summary>A random burrow among the few nearest the ball, never the one she's in.</summary>
    private int NextBurrow()
    {
        Vector2 ballAt = BallPosition;
        List<int> order = new List<int>();
        for (int i = 0; i < burrows.Count; i++)
        {
            if (i != burrow)
            {
                order.Add(i);
            }
        }

        order.Sort((a, b) => (burrows[a] - ballAt).sqrMagnitude.CompareTo((burrows[b] - ballAt).sqrMagnitude));
        int pool = Mathf.Clamp(nearestBurrows, 1, order.Count);
        return order[Random.Range(0, pool)];
    }

    private int NearestBurrow(Vector2 point)
    {
        int best = 0;
        for (int i = 1; i < burrows.Count; i++)
        {
            if ((burrows[i] - point).sqrMagnitude < (burrows[best] - point).sqrMagnitude)
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>Phase 2+: other burrows near the ball shake along with hers.</summary>
    private void PickDecoys()
    {
        Vector2 ballAt = BallPosition;
        List<int> order = new List<int>();
        for (int i = 0; i < burrows.Count; i++)
        {
            if (i != burrow)
            {
                order.Add(i);
            }
        }

        order.Sort((a, b) => (burrows[a] - ballAt).sqrMagnitude.CompareTo((burrows[b] - ballAt).sqrMagnitude));
        int pool = Mathf.Min(order.Count, decoyBurrows + 2);
        while (decoys.Count < decoyBurrows && pool > 0)
        {
            int pick = Random.Range(0, pool);
            decoys.Add(order[pick]);
            order.RemoveAt(pick);
            pool--;
        }

        for (int i = 0; i < decoyMarks.Count; i++)
        {
            decoyMarks[i].enabled = i < decoys.Count;
            if (i < decoys.Count)
            {
                decoyMarks[i].transform.position = burrows[decoys[i]];
            }
        }
    }

    private void PopUp()
    {
        mode = Mode.Up;
        timer = upTime;
        upElapsed = 0f;
        spat = 0;
        secondBiteDone = false;
        hurt = false;
        body.MovePosition(burrows[burrow]);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), burrows[burrow], 14f, "Enemy", 3);
        GameFeel.Shake(0.15f);
        TryBite(biteRadius);

        // The decoys: each other shaking burrow spits out a gopher instead.
        foreach (int decoy in decoys)
        {
            SpriteFx.Spawn(Frames("DirtBurst"), burrows[decoy], 14f, "Enemy", 4);
            SpawnGopher(burrows[decoy]);
        }

        decoys.Clear();
        foreach (SpriteRenderer mark in decoyMarks)
        {
            mark.enabled = false;
        }
    }

    private void TickUp(float dt)
    {
        upElapsed += dt;
        if (!exposed && upElapsed >= riseTime)
        {
            SetExposed(true);
        }

        if (!hurt && spat < clods && upElapsed >= NextSpitAt)
        {
            spat++;
            Spit();
        }

        if (!hurt && Enraged && !secondBiteDone && upElapsed >= secondBiteDelay)
        {
            secondBiteDone = true;
            biteShownUntil = Time.time + biteShowTime;
            TryBite(secondBiteReach);
        }

        if (timer <= 0f)
        {
            BeginDive();
        }
    }

    private void BeginDive()
    {
        mode = Mode.Dive;
        timer = diveTime;
        SetExposed(false);
        if (Phase >= 2 && !moundActive)
        {
            LaunchMound(burrows[burrow]);
        }
    }

    /// <summary>Up she's solid and can be hit; underground she's a mound on the turf.</summary>
    private void SetExposed(bool up)
    {
        exposed = up;
        circle.enabled = up;
    }

    /// <summary>A ball hit (not a blessing) sends her back down a moment later.</summary>
    private void HandleHit()
    {
        if (mode != Mode.Up || Transitioning || IsDying || Health.TakingBlessingDamage)
        {
            return;
        }

        hurt = true;
        timer = Mathf.Min(timer, hurtTime);
    }

    private void TryBite(float reach)
    {
        if (!BallInReach())
        {
            return;
        }

        Vector2 from = burrows[burrow] + BodyOffset * 0.5f;
        Vector2 away = ball.Body.position - from;
        if (away.sqrMagnitude > reach * reach)
        {
            return;
        }

        biteShownUntil = Time.time + biteShowTime;
        HurtBall(biteDamage, away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.down, biteKnockback, true);
    }

    /// <summary>When the next clod is due (time since surfacing).</summary>
    private float NextSpitAt => spitDelay + spat * clodGap;

    /// <summary>When the last clod went (time since surfacing).</summary>
    private float LastSpitAt => spitDelay + (spat - 1) * clodGap;

    private const float SpitPose = 0.2f; // seconds her mouth stays open after a clod

    /// <summary>One dirt clod, aimed straight at the ball (with the band's aim lead).</summary>
    private void Spit()
    {
        if (!BallInPlay())
        {
            return;
        }

        Vector2 mouth = body.position + MouthOffset;
        Vector2 to = EnemyDifficulty.LeadTarget(ball) - mouth;
        if (to.sqrMagnitude < 0.01f)
        {
            to = Vector2.down;
        }

        facing = to.x < 0f ? -1 : 1;
        RangeBall.Fire(Frames("Clod"), mouth, to.normalized * clodSpeed, clodDamage, clodLife, 0, this);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), mouth, 18f, "Enemy", 3);
    }

    private void SpawnGopher(Vector2 at)
    {
        GameObject prefab = Context.GopherPrefab;
        gophers.RemoveAll(g => g == null || g.IsDead || !g.gameObject.activeInHierarchy);
        if (prefab == null || gophers.Count >= maxGophers)
        {
            return;
        }

        GameObject gopher = Instantiate(prefab, at, Quaternion.identity, Context.PropRoot);
        gopher.SetActive(true);
        HealthController health = gopher.GetComponent<HealthController>();
        if (health != null)
        {
            if (Context.TeeHealthMultiplier > 1f)
            {
                health.IncreaseMaximumHealth(health.MaximumHealth * (Context.TeeHealthMultiplier - 1f));
            }

            gophers.Add(health);
        }
    }

    /// <summary>Dirt clumps every trailSpacing tiles along a move underground.</summary>
    private void DropTrail(ref float carry, Vector2 from, Vector2 to)
    {
        float travelled = Vector2.Distance(from, to);
        carry += travelled;
        if (carry < trailSpacing || travelled <= 0f)
        {
            return;
        }

        carry -= trailSpacing;
        SpriteFx.Spawn(Frames("DirtTrail"), from, 3.5f, "Ground", 5);
    }

    // ------------------------------------------------------------------ hunting mound (phase 2+)

    private void LaunchMound(Vector2 from)
    {
        moundActive = true;
        moundShaking = false;
        moundTimer = moundChaseTime;
        moundTrailCarry = 0f;
        mound.transform.position = from;
        mound.enabled = true;
    }

    private void TickMound(float dt)
    {
        if (!moundActive)
        {
            return;
        }

        moundTimer -= dt;
        Vector2 at = mound.transform.position;
        if (!moundShaking)
        {
            if (!BallInPlay())
            {
                return;
            }

            Vector2 target = EnemyDifficulty.LeadTarget(ball);
            const float margin = 0.7f;
            target.x = Mathf.Clamp(target.x, Arena.xMin + margin, Arena.xMax - margin);
            target.y = Mathf.Clamp(target.y, Arena.yMin + margin, Arena.yMax - margin);
            Vector2 next = Vector2.MoveTowards(at, target, moundSpeed * (Enraged ? enragedTunnelSpeedUp : 1f) * dt);
            mound.transform.position = next;
            DropTrail(ref moundTrailCarry, at, next);
            if ((next - target).sqrMagnitude < moundReach * moundReach || moundTimer <= 0f)
            {
                moundShaking = true;
                moundTimer = moundShakeTime * EnemyDifficulty.Telegraph;
            }
        }
        else if (moundTimer <= 0f)
        {
            Erupt(at);
        }
    }

    private void Erupt(Vector2 at)
    {
        moundActive = false;
        mound.enabled = false;
        SpriteFx.Spawn(Frames("DirtBurst"), at, 14f, "Enemy", 4);
        GameFeel.Shake(0.3f);
        if (!BallInReach())
        {
            return;
        }

        Vector2 away = ball.Body.position - at;
        if (away.sqrMagnitude <= moundRadius * moundRadius)
        {
            HurtBall(moundDamage, away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized,
                     moundKnockback, true);
        }
    }

    // ------------------------------------------------------------------ cave-in (phase 3)

    /// <summary>The arena's edge ring cracks, cell by cell in a random order, then turns to rubble.</summary>
    private IEnumerator CaveIn()
    {
        List<Vector2Int> ring = new List<Vector2Int>();
        for (int x = 0; x < Arena.width; x++)
        {
            ring.Add(new Vector2Int(x, 0));
            ring.Add(new Vector2Int(x, Arena.height - 1));
        }

        for (int y = 1; y < Arena.height - 1; y++)
        {
            ring.Add(new Vector2Int(0, y));
            ring.Add(new Vector2Int(Arena.width - 1, y));
        }

        if (Context.Map != null)
        {
            ring.RemoveAll(cell => Context.Map.Walls.Contains(cell));
        }

        for (int i = ring.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            Vector2Int swap = ring[i];
            ring[i] = ring[j];
            ring[j] = swap;
        }

        Sprite crack = art != null ? art.Find("Crumble0") : null;
        Sprite rubble = art != null ? art.Find("Crumble1") : null;
        const int batches = 12;
        int perBatch = Mathf.CeilToInt(ring.Count / (float)batches);
        List<SpriteRenderer> cracking = new List<SpriteRenderer>();
        for (int start = 0; start < ring.Count; start += perBatch)
        {
            cracking.Clear();
            for (int i = start; i < Mathf.Min(ring.Count, start + perBatch); i++)
            {
                SpriteRenderer cell = NewProp("Rubble", "Ground", 5);
                cell.transform.position = new Vector2(Arena.xMin + ring[i].x + 0.5f, Arena.yMin + ring[i].y + 0.5f);
                cell.sprite = crack;
                cell.enabled = true;
                cracking.Add(cell);
            }

            GameFeel.Shake(0.12f);
            yield return new WaitForSeconds(crackTime);
            foreach (SpriteRenderer cell in cracking)
            {
                cell.sprite = rubble;
                cell.sortingOrder = 4;
                BoxCollider2D zone = cell.gameObject.AddComponent<BoxCollider2D>();
                zone.isTrigger = true;
                zone.size = Vector2.one;
                cell.gameObject.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Rough, rubbleDrag, 1f, Vector2.zero);
                if (Random.value < 0.35f)
                {
                    SpriteFx.Spawn(Frames("Dust-Sheet_"), cell.transform.position, 14f, "Enemy", 3);
                }
            }

            yield return new WaitForSeconds(Mathf.Max(0f, caveInTime / batches - crackTime * 0.5f));
        }
    }

    // ------------------------------------------------------------------ the ball

    private void HurtBall(float damage, Vector2 direction, float knockback, bool heavy)
    {
        noBallDamageUntil = Time.time + 0.3f;
        ball.Body.velocity = direction * knockback;
        HealthController ballHealth = ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(damage))
        {
            GameFeel.HitStop(heavy ? 0.06f : 0.04f);
        }

        GameFeel.Shake(heavy ? 0.35f : 0.2f);
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        // She's up (nothing hurts her underground): she stays there and roars.
        mode = Mode.Up;
        hurt = false;
        spat = clods;
        secondBiteDone = true;
        body.MovePosition(burrows[burrow]);
        decoys.Clear();
        foreach (SpriteRenderer mark in decoyMarks)
        {
            mark.enabled = false;
        }
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        if (phase >= 3)
        {
            StartCoroutine(CaveIn());
        }

        // Straight back down: the new trick shows on her next surfacing.
        BeginDive();
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        SetExposed(false);
        moundActive = false;
        mound.enabled = false;
        foreach (SpriteRenderer mark in decoyMarks)
        {
            mark.enabled = false;
        }

        WipeGophers();
        body.MovePosition(burrows[burrow]);
        sr.sortingLayerName = "Enemy";
        sr.sortingOrder = 1;
        sr.transform.localPosition = Vector3.zero;
        sr.flipX = false;

        // Dazed (stars), then the tiara flies off and she sinks into her burrow for good.
        Sprite[] dizzy = Frames("GopherQueen_Dizzy");
        Sprite[] starFrames = Frames("Stars");
        stars.enabled = true;
        for (int i = 0; i < 8; i++)
        {
            if (dizzy != null)
            {
                sr.sprite = dizzy[i % dizzy.Length];
            }

            if (starFrames != null)
            {
                stars.sprite = starFrames[i % starFrames.Length];
            }

            if (flash != null && i % 2 == 0)
            {
                flash.Flash();
            }

            GameFeel.Shake(0.1f);
            yield return new WaitForSeconds(0.12f);
        }

        stars.enabled = false;
        StartCoroutine(TiaraFlight());
        Sprite[] death = Frames("GopherQueen_Death");
        if (death != null)
        {
            foreach (Sprite frame in death)
            {
                sr.sprite = frame;
                yield return new WaitForSeconds(0.16f);
            }
        }

        SpriteFx.Spawn(Frames("DirtBurst"), burrows[burrow], 12f, "Enemy", 4);
        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.08f);
        mode = Mode.Dead;
        sr.enabled = false; // her burrow stays, empty
        gameObject.tag = "Untagged";
        CompleteDefeat();
    }

    /// <summary>The tiara pops off in an arc and lands beside the burrow, where it stays.</summary>
    private IEnumerator TiaraFlight()
    {
        Sprite sprite = art != null ? art.Find("GopherQueen_Tiara0") : null;
        if (sprite == null)
        {
            yield break;
        }

        GameObject go = new GameObject("Gopher Queen Tiara");
        go.transform.SetParent(Context.PropRoot, false);
        SpriteRenderer tiara = go.AddComponent<SpriteRenderer>();
        tiara.sprite = sprite;
        tiara.sortingLayerName = "Enemy";
        tiara.sortingOrder = 3;
        Vector2 from = body.position + new Vector2(0f, 2.0f);
        float side = body.position.x > Arena.center.x ? -1f : 1f;
        Vector2 to = body.position + new Vector2(1.4f * side, -0.7f);
        const float time = 0.6f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            go.transform.position = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 1.3f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, -side * k * 540f);
            yield return null;
        }

        go.transform.position = to;
        go.transform.rotation = Quaternion.Euler(0f, 0f, -side * 15f);
        tiara.sortingLayerName = ObstacleUtil.SortingLayer;
        tiara.sortingOrder = ObstacleUtil.SortingOrder - 1;
    }

    /// <summary>She's down: the gophers she called go with her.</summary>
    private void WipeGophers()
    {
        foreach (HealthController gopher in gophers)
        {
            if (gopher != null && !gopher.IsDead && gopher.gameObject.activeInHierarchy)
            {
                SpriteFx.Spawn(Context.SpawnFrames, gopher.transform.position, 12f, "Enemy", 5);
                gopher.gameObject.SetActive(false);
            }
        }

        gophers.Clear();
    }

    private void OnDestroy()
    {
        if (mound != null)
        {
            Destroy(mound.gameObject);
        }

        foreach (SpriteRenderer mark in decoyMarks)
        {
            if (mark != null)
            {
                Destroy(mark.gameObject);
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

        Sprite[] moundFrames = Frames("GopherQueen_Mound");
        foreach (SpriteRenderer mark in decoyMarks)
        {
            if (mark.enabled && moundFrames != null)
            {
                mark.sprite = moundFrames[Mathf.FloorToInt(animTime * 18f) % moundFrames.Length];
            }
        }

        if (mound.enabled)
        {
            Sprite[] frames = Frames("BigMound");
            if (frames != null)
            {
                mound.sprite = frames[Mathf.FloorToInt(animTime * (moundShaking ? 18f : 6f)) % frames.Length];
            }
        }
    }

    private void Animate()
    {
        bool up = mode == Mode.Up || Transitioning;
        sr.sortingLayerName = up ? "Enemy" : "Ground";
        sr.sortingOrder = up ? 1 : 7;
        string prefix = Enraged ? "GopherQueenRage_" : "GopherQueen_";
        Sprite sprite = null;
        bool shaking = false;
        if (Transitioning)
        {
            sprite = Find("GopherQueen_Roar");
            shaking = true;
        }
        else
        {
            switch (mode)
            {
                case Mode.Intro:
                case Mode.Shake:
                    sprite = Frame("GopherQueen_Mound", 18f);
                    shaking = true;
                    break;
                case Mode.Tunnel:
                    sprite = Frame("GopherQueen_Mound", 6f);
                    break;
                case Mode.Dive:
                    sprite = timer > diveTime * 0.5f ? Find("GopherQueen_Dive") : Find("GopherQueen_Rise0");
                    break;
                case Mode.Up:
                    if (upElapsed < riseTime)
                    {
                        sprite = Find(upElapsed < riseTime * 0.5f ? "GopherQueen_Rise0" : "GopherQueen_Rise1");
                    }
                    else if (hurt)
                    {
                        sprite = Find(prefix + "Hurt");
                    }
                    else if (Time.time < biteShownUntil)
                    {
                        sprite = Find(prefix + "Bite");
                    }
                    else if (spat > 0 && upElapsed < LastSpitAt + SpitPose)
                    {
                        sprite = Find(prefix + "Spit1");
                    }
                    else if (spat < clods && upElapsed >= NextSpitAt - 0.25f)
                    {
                        sprite = Find(prefix + "Spit0");
                    }
                    else if (IsDizzy)
                    {
                        sprite = Frame("GopherQueen_Dizzy", 8f);
                    }
                    else
                    {
                        sprite = Frame(prefix + "Up", 2.5f);
                    }

                    break;
            }
        }

        if (sprite != null)
        {
            sr.sprite = sprite;
        }

        float jitter = shaking ? (Mathf.FloorToInt(animTime * 30f) % 2 == 0 ? -0.05f : 0.05f) : 0f;
        sr.transform.localPosition = new Vector3(jitter, 0f, 0f);
        if (up && BallInPlay())
        {
            float dx = BallPosition.x - body.position.x;
            if (Mathf.Abs(dx) > 0.2f)
            {
                facing = dx < 0f ? -1 : 1;
            }
        }

        sr.flipX = facing < 0;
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
