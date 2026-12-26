using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using TMPro;

/// <summary>
/// Turns a BSP LevelLayout into a playable hole:
///  - builds its own Grid + tilemaps (fairway, walls with collider, rail corner trim)
///  - paints mown fairway stripes, rough edges, the tee box and the putting green
///  - auto-tiles the stone-capped garden walls on every wall touching the fairway
///  - places the cup + flag
///  - turns some rooms into locked encounters (RoomController + a RakeGate on every doorway)
///    and raises par for the enemies on the route; rolls elites per wave (the band's eliteChance plus the course's)
///    and a reward for every side room, shown on signs by its doorways
///  - places golf obstacles around them (ObstaclePlanner): sand, water, slopes and creeks are
///    painted, with invisible trigger zones carrying their SurfaceZone; trees, bushes, bumpers,
///    windmills, sprinklers, mowers, mushrooms, logs, beehives, warrens and wall furniture are
///    spawned as objects. The Glacier adds thin ice and crevasses (Pit), icicles, snowball lanes, snow cannons,
///    ski jumps, hot springs and a blizzard. Most holes have a hole card (CourseDefinition.holeCards): a name on the intro banner
///    and the tee sign, and a set piece the planner always builds
///  - gives a par 3 card's hole a cup that one shot can sink (AceFinder), with nothing in that shot's way
///  - dresses the hole: banks round water and creeks, lips round sand, a soft shadow under the
///    top walls, and flowers, leaves and pebbles scattered over the turf (CourseArt sprites)
///  - on boss holes (every third) the green is a boss's arena (BossRoom): a big hand-built room
///    (BossArenas: bunkers, pillars, ice rinks, ice blocks), the cup hidden until the boss is beaten
///  - hands the map bounds to the camera
/// Everything course-specific (tiles, obstacle art, enemies, bands, boss holes, hole cards and the
/// course's difficulty multipliers) comes from the run's CourseDefinition (Resources/Courses, PLAN.md 9a).
/// It also paints hand-made layouts (BuildHandMade), such as the clubhouse menu level.
/// If the scene has no CourseGenerator, one is loaded from Resources/CourseGenerator at startup and
/// the hand-made test level in the scene is switched off (the scene file itself is not modified).
/// </summary>
public class CourseGenerator : MonoBehaviour
{
    [Header("Fairway")]
    [Tooltip("Width of the mown stripes, in tiles.")]
    [SerializeField] private int stripeWidth = 2;
    [SerializeField] private float greenRadius = 3.5f;

    [Header("Walls")]
    [Tooltip("Extra out-of-bounds tiles drawn around the map so the screen edge never shows the void.")]
    [SerializeField] private int outOfBoundsPadding = 10;

    [Header("Hole")]
    [SerializeField] private Sprite cupSprite;
    [SerializeField] private Sprite[] flagFrames;
    [SerializeField] private Sprite[] ballSinkFrames;

    [Header("Encounters")]
    [Tooltip("Rake gate frames: closed, half, open.")]
    [SerializeField] private Sprite[] rakeGateFrames;
    [Tooltip("Puff shown where an enemy is about to appear.")]
    [SerializeField] private Sprite[] spawnFrames;

    [Header("Surfaces")]
    [SerializeField] private Sprite[] sandPuffFrames;
    [SerializeField] private Sprite[] splashFrames;
    [Tooltip("Drag multiplier on the rough band along the rails.")]
    [SerializeField] private float roughDrag = 1.35f;
    [SerializeField] private float sandDrag = 4f;
    [Tooltip("Shots from sand are this strong.")]
    [SerializeField, Range(0.1f, 1f)] private float sandShotPower = 0.7f;
    [Tooltip("Downhill acceleration on slopes (units/s²).")]
    [SerializeField] private float slopePush = 3.5f;

    [Header("Obstacles")]
    [Tooltip("Push along the sprinkler jet (units/s²).")]
    [SerializeField] private float sprinklerPush = 6f;
    [SerializeField] private float mowerDamage = 10f;

    [Header("Difficulty")]
    [Tooltip("Enemy HP grows by this much every hole: 1 + this x (hole - 1), times the band's own multiplier " +
             "(0.07: x1.56 on hole 9, x2.2 on hole 18). Past hole 18 EndlessHealth compounds on top. The course's own enemyHealth multiplies on top.")]
    [SerializeField] private float enemyHealthPerHole = 0.07f;
    [Tooltip("Every enemy's HP (and the tees and gophers bosses call in) is multiplied by this, on top of the band " +
             "and per-hole growth. 2 = double. 1.7 since 2026-12-20 (the user asked for 15% less than 2).")]
    [SerializeField] private float enemyHealthScale = 1.5f;
    [Tooltip("Every boss's HP (the BossHole health values) is multiplied by this. 2 = double.")]
    [SerializeField] private float bossHealthScale = 2f;
    [Tooltip("0 = random every run. Any other value makes every run identical (handy for debugging).")]
    [SerializeField] private int seed = 0;
    [Tooltip("First hole after the main round: from here side rooms roll better rewards and holes have no names.")]
    [SerializeField] private int bonusFromHole = 19;

    // Code values, so the prefab needs no new fields.
    /// <summary>Each hole after the main round multiplies enemy and boss HP, and the damage the ball takes, by these again.</summary>
    private const float EndlessHealth = 1.10f;
    private const float EndlessDamage = 1.05f;
    private const float CreekPush = 6f;
    private const float CreekDrag = 1.3f;
    /// <summary>An ice sheet's share of the ball's rolling drag (PLAN.md 15a).</summary>
    public const float IceDrag = 0.25f;
    /// <summary>Bee stings on enemies, before the hole's enemy HP multiplier.</summary>
    private const float BeeDamage = 6f;
    /// <summary>What a rolling snowball does to enemies, before the hole's enemy HP multiplier.</summary>
    private const float SnowballDamage = 30f;
    /// <summary>One ice block in this many has gold frozen inside.</summary>
    private const int BlocksPerGold = 5;
    /// <summary>Layouts tried for a par 3 hole.</summary>
    private const int Par3Attempts = 30;
    private const int FrozenGold = 5;
    /// <summary>About this many decals per room, and one per this many fairway tiles outside rooms.</summary>
    private const float DecalsPerRoom = 6f;
    private const float FairwayTilesPerDecal = 6f;

    // The run's course (CourseDefinition, PLAN.md 9a), copied in LoadCourse.
    private CourseDefinition course;
    private Sprite fairwayLight;
    private Sprite fairwayDark;
    private Sprite rough;
    private Sprite puttingGreen;
    private Sprite teeBox;
    private Sprite[] wallEdges;
    private Sprite[] wallCorners;
    private Sprite sand;
    private Sprite[] waterFrames;
    private Sprite[] slopeArrowFrames;
    private Sprite treeSprite;
    private Sprite bushSprite;
    private Sprite[] bumperFrames;
    private Sprite windmillBase;
    private Sprite windmillBlades;
    private Sprite[] sprinklerFrames;
    private Sprite[] sprayFrames;
    private Sprite[] mowerFrames;
    private CourseArt courseArt;
    private GameObject teePrefab;
    private GameObject gopherPrefab;
    private GameObject umbrellaCaddiePrefab;
    private GameObject sweeperPrefab;
    private GameObject goosePrefab;
    private GameObject marshalPrefab;
    private GameObject rakeKnightPrefab;
    private GameObject magpiePrefab;
    private GameObject yetiPrefab;
    private GameObject roboMowerPrefab;

    [Header("Enemy Teams")]
    [Tooltip("Chance a wave brings one of the course's teams (CourseDefinition.teams) instead of only random enemies.")]
    [SerializeField, Range(0f, 1f)] private float teamChance = 0.5f;

    /// <summary>Most of one enemy kind in a wave (a pair of geese is two).</summary>
    private const int MaxPerKind = 2;

    /// <summary>The kinds rooms spawn, in the order waves roll them: all but the tee, which only the Golf Cart's caddie calls in.</summary>
    private static readonly EnemyKind[] WaveKinds = WaveEnemyKinds();

    [Header("Scene")]
    [Tooltip("Switch off other tilemap grids, enemies and the old TeeSpawner when the generator starts.")]
    [SerializeField] private bool replaceSceneLevel = true;

    public LevelLayout Layout { get; private set; }
    public Cup CurrentCup { get; private set; }
    /// <summary>How much sand slows the ball.</summary>
    public float SandDrag => sandDrag;
    public int CurrentHole { get; private set; }
    public IReadOnlyList<RoomController> Encounters => encounters;
    /// <summary>This hole's boss arena, or null on an ordinary hole.</summary>
    public BossRoom BossArena { get; private set; }
    /// <summary>Where this hole's obstacles went (also tells rooms where enemies may not spawn).</summary>
    public ObstaclePlan Obstacles { get; private set; }
    /// <summary>This hole's card (its name and set piece), or null (boss holes, the clubhouse).</summary>
    public HoleCard Card { get; private set; }
    /// <summary>The card's name, or "" (boss holes, and every hole after the main round: those only have numbers).</summary>
    public string HoleName => Card != null && CurrentHole < bonusFromHole ? Card.Name : "";
    /// <summary>A shot from the tee that aces this hole, or null if it isn't a par 3.</summary>
    public AceShot Ace { get; private set; }
    /// <summary>A par 3: no fight between tee and cup, and one shot can sink it.</summary>
    public bool IsPar3 => Ace != null;
    /// <summary>Font for the tee sign (HoleManager hands over the HUD's).</summary>
    public TMP_FontAsset SignFont { get; set; }
    /// <summary>The course every hole is built from: the run's, or the first course in the clubhouse.</summary>
    public CourseDefinition Course => course;

    private Grid grid;
    private Tilemap groundMap;
    private Tilemap wallMap;
    private Tilemap trimMap;
    private Tilemap slopeMap;
    private Tilemap edgeMap;
    private Tilemap decalMap;
    private Tilemap bridgeMap;
    private Tilemap roughZoneMap;
    private Tilemap sandZoneMap;
    private Tilemap waterZoneMap;
    private Tilemap iceZoneMap; // null on a course with no ice, as the next two
    private Tilemap thinIceZoneMap;
    private Tilemap chasmZoneMap;
    private TileAnimator waterAnimator;
    private TileAnimator slopeAnimator;
    private Tile zoneTile;
    private TileBase[] waterTiles;
    private readonly Dictionary<Vector2Int, TileBase[]> slopeTiles = new Dictionary<Vector2Int, TileBase[]>();
    private readonly Dictionary<string, TileBase[]> turnedTiles = new Dictionary<string, TileBase[]>();
    private int decorSeed;
    private PolygonCollider2D cameraBounds;
    private Transform holeRoot;
    private Ball ball;
    private BallVisuals ballVisuals;
    private int runSeed;

    private readonly Dictionary<Sprite, Tile> groundTiles = new Dictionary<Sprite, Tile>();
    private readonly Dictionary<Sprite, Tile> wallTiles = new Dictionary<Sprite, Tile>();
    private readonly List<RoomController> encounters = new List<RoomController>();
    private readonly List<Vector2> handMadeGreens = new List<Vector2>();
    private float handMadeGreenRadius;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // Also on every later scene load: a knockout restarts the run by reloading the scene.
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        Spawn();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Spawn();
    }

    private static void Spawn()
    {
        if (FindAnyObjectByType<CourseGenerator>() != null || FindAnyObjectByType<Ball>() == null)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>("CourseGenerator");
        if (prefab != null)
        {
            Instantiate(prefab).name = "Course Generator";
        }
    }

    private void Awake()
    {
        ball = FindAnyObjectByType<Ball>();
        ballVisuals = ball != null ? ball.GetComponent<BallVisuals>() : null;
        runSeed = seed != 0 ? seed : System.Environment.TickCount;
        LoadCourse(GameSession.ActiveCourse != null ? GameSession.ActiveCourse : Courses.Default);

        if (replaceSceneLevel)
        {
            DisableSceneLevel();
        }

        BuildGrid();
    }

    private void OnEnable()
    {
        AbilityUtil.FireBlast += Melt;
    }

    private void OnDisable()
    {
        AbilityUtil.FireBlast -= Melt;
    }

    /// <summary>Take the course's art, enemies and tables (the scene reloads for every run, so once is enough).</summary>
    private void LoadCourse(CourseDefinition definition)
    {
        course = definition != null ? definition : ScriptableObject.CreateInstance<CourseDefinition>();
        CourseTiles tiles = course.tiles ?? new CourseTiles();
        fairwayLight = tiles.fairwayLight;
        fairwayDark = tiles.fairwayDark;
        rough = tiles.rough;
        puttingGreen = tiles.puttingGreen;
        teeBox = tiles.teeBox;
        wallEdges = tiles.wallEdges != null && tiles.wallEdges.Length == 16 ? tiles.wallEdges : new Sprite[16];
        wallCorners = tiles.wallCorners != null && tiles.wallCorners.Length == 16 ? tiles.wallCorners : new Sprite[16];
        sand = tiles.sand;
        waterFrames = tiles.waterFrames;
        slopeArrowFrames = tiles.slopeArrowFrames;

        CourseObstacleArt art = course.obstacleArt ?? new CourseObstacleArt();
        treeSprite = art.tree;
        bushSprite = art.bush;
        bumperFrames = art.bumperFrames;
        windmillBase = art.windmillBase;
        windmillBlades = art.windmillBlades;
        sprinklerFrames = art.sprinklerFrames;
        sprayFrames = art.sprayFrames;
        mowerFrames = art.mowerFrames;
        courseArt = art.bank;

        teePrefab = course.Prefab(EnemyKind.Tee);
        gopherPrefab = course.Prefab(EnemyKind.Gopher);
        umbrellaCaddiePrefab = course.Prefab(EnemyKind.UmbrellaCaddie);
        sweeperPrefab = course.Prefab(EnemyKind.CurlingSweeper);
        goosePrefab = course.Prefab(EnemyKind.Goose);
        marshalPrefab = course.Prefab(EnemyKind.Marshal);
        rakeKnightPrefab = course.Prefab(EnemyKind.RakeKnight);
        magpiePrefab = course.Prefab(EnemyKind.Magpie);
        yetiPrefab = course.Prefab(EnemyKind.Yeti);
        roboMowerPrefab = course.Prefab(EnemyKind.RoboMower);
    }

    private static EnemyKind[] WaveEnemyKinds() =>
        ((EnemyKind[])System.Enum.GetValues(typeof(EnemyKind))).Where(kind => kind != EnemyKind.None && kind != EnemyKind.Tee).ToArray();

    // ------------------------------------------------------------------ public API

    /// <summary>Generate and build hole number <paramref name="holeNumber"/> (1-based).</summary>
    public LevelLayout Generate(int holeNumber)
    {
        CurrentHole = holeNumber;
        LevelSettings settings = SettingsFor(holeNumber);
        if (ball != null && ball.TryGetComponent(out HealthController ballHealth))
        {
            ballHealth.DifficultyMultiplier = settings.enemyDamageMultiplier * course.enemyDamage * Endless(EndlessDamage, holeNumber);
        }

        if (ball != null && ball.TryGetComponent(out DamageInvin ballInvincibility))
        {
            ballInvincibility.Duration = settings.ballInvincibility;
        }

        EnemyDifficulty.Apply(settings, course.snow);
        int holeSeed = unchecked(runSeed * 7919 + holeNumber * 104729);
        BossHole boss = BossFor(holeNumber);
        List<BossKind> bossKinds = new List<BossKind>();
        if (boss != null && !BossTest.TryForce(holeNumber, Mathf.Max(1, boss.bosses), bossKinds)
            && !(boss.bosses > 1 ? PickFinale(boss, holeSeed, bossKinds) : PickBoss(boss, holeSeed, bossKinds)))
        {
            boss = null; // every boss in its pool is fought or not built yet: an ordinary hole
        }

        ArenaMap arenaMap = boss == null ? null
            : bossKinds.Count > 1 ? BossArenas.Finale(bossKinds[0], bossKinds[1])
            : BossArenas.Get(BossCatalog.ArenaFor(bossKinds[0]));
        Layout = boss != null
            ? BspGenerator.GenerateWithArena(settings, holeSeed, arenaMap)
            : BspGenerator.Generate(settings, holeSeed);
        if (Layout == null)
        {
            return null;
        }

        System.Random rng = new System.Random(holeSeed ^ 0x5bd1e995);
        ClearHole();
        decorSeed = holeSeed ^ 0x3c6ef372;

        // The hole card's set piece claims its room before the fights are rolled, so none lands there.
        Card = boss == null ? CardFor(holeNumber) : null;
        // A par 3 plans its own layout, with an ace; the normal hole below only stands in if it ever finds none.
        List<EncounterPlan> fights = Card != null && Card.Par3 ? PlanPar3(settings, holeSeed, ref rng) : null;
        if (fights == null)
        {
            int setPieceRoom = ObstaclePlanner.ChooseSetPieceRoom(Layout, Card);

            // Decide everything first (fights, then obstacles around them), then build. Elites, rewards
            // and enemy teams use their own generators, so they don't shift the layout's own rolls.
            int routeCap = boss != null ? Mathf.Min(settings.maxRouteEncounters, boss.maxRouteEncounters) : settings.maxRouteEncounters;
            fights = RollEncounters(Layout, settings, rng, routeCap,
                                    new System.Random(holeSeed ^ 0x1b873593), new System.Random(holeSeed ^ 0x68e31da4),
                                    new System.Random(holeSeed ^ 0x2c1b3c6d),
                                    setPieceRoom, Card != null ? Card.Bias : EnemyKind.None);
            Obstacles = ObstaclePlanner.Plan(Layout, settings, RoomsOf(fights), rng, Card, setPieceRoom);
        }

        if (boss != null)
        {
            Layout.Par += boss.extraPar;
            AddArenaGround(Layout.Rooms[Layout.GreenRoom], arenaMap);
            foreach (BossKind kind in bossKinds)
            {
                RunState.RecordBossDealt(kind);
            }
        }

        Paint(Layout);
        SetGroundTint(Card != null ? Card.Tint : Color.white);
        SpawnHoleObjects(Layout, fights, rng);
        if (boss != null)
        {
            BuildBossRoom(Layout, boss, bossKinds, arenaMap);
        }

        // The boss itself stays a surprise until its arena locks.
        SpawnHoleSign(Layout, boss != null ? "Boss Hole" : HoleName, holeNumber);
        UpdateCameraBounds(Layout);
        return Layout;
    }

    /// <summary>The hole's own card. Past the last one, the course's cards go round again, starting somewhere else each run.</summary>
    private HoleCard CardFor(int holeNumber)
    {
        HoleCard card = course.CardFor(holeNumber);
        return card != null || holeNumber < bonusFromHole || course.holeCards.Length == 0 ? card
            : course.holeCards[(int)(unchecked((uint)(runSeed + holeNumber)) % (uint)course.holeCards.Length)];
    }

    private static HashSet<int> RoomsOf(List<EncounterPlan> fights) => new HashSet<int>(fights.Select(fight => fight.Room));

    /// <summary>
    /// Lays out a par 3: a layout with a cup that one shot can sink (AceFinder), no fights on the route or anywhere that
    /// shot goes, and obstacles that keep off its way. A layout whose ace is a straight putt, or without a side fight, is
    /// only used if no better one turns up. Sets Layout, Obstacles and Ace, and hands on the generator that rolled them; null, and nothing set,
    /// if no layout had an ace.
    /// </summary>
    private List<EncounterPlan> PlanPar3(LevelSettings settings, int holeSeed, ref System.Random rng)
    {
        // For the ball as it is now: favors change how it bounces and rolls, and are picked before the hole is built.
        float bounciness = ball != null ? ball.Bounciness : AceFinder.Bounciness;
        float dragScale = ball != null ? ball.DragMultiplier : 1f;
        List<EncounterPlan> best = null;
        int bestScore = -1, setPieceRoom = -1;
        for (int attempt = 0; attempt < Par3Attempts && bestScore < 3; attempt++)
        {
            int layoutSeed = unchecked(holeSeed + attempt * 15485863);
            LevelLayout layout = BspGenerator.Generate(settings, layoutSeed);
            AceShot ace = layout != null ? new AceFinder(layout, roughDrag, greenRadius, bounciness, dragScale).Find(layoutSeed ^ 0x2545f491, best != null) : null;
            if (ace == null)
            {
                continue;
            }

            BspGenerator.MoveCup(layout, settings, ace.Cup);
            HashSet<int> quiet = new HashSet<int>(ace.Lane.Select(layout.RoomAt));
            quiet.UnionWith(layout.RouteRooms);

            System.Random rolls = new System.Random(layoutSeed ^ 0x5bd1e995);
            int pieceRoom = ObstaclePlanner.ChooseSetPieceRoom(layout, Card);
            List<EncounterPlan> fights = RollEncounters(layout, settings, rolls, 0,
                                                        new System.Random(layoutSeed ^ 0x1b873593), new System.Random(layoutSeed ^ 0x68e31da4),
                                                        new System.Random(layoutSeed ^ 0x2c1b3c6d),
                                                        pieceRoom, Card.Bias, quiet);
            int score = (ace.Bounces > 0 ? 2 : 0) + (fights.Count > 0 ? 1 : 0);
            if (score > bestScore)
            {
                (bestScore, best, setPieceRoom, rng, Layout, Ace) = (score, fights, pieceRoom, rolls, layout, ace);
            }
        }

        if (best != null)
        {
            Layout.Par = 3;
            Obstacles = ObstaclePlanner.Plan(Layout, settings, RoomsOf(best), rng, Card, setPieceRoom, Ace.Lane);
        }

        return best;
    }

    public Vector2 TeePosition => Layout != null ? LevelLayout.CellCenter(Layout.TeeCell) : Vector2.zero;

    /// <summary>Parent for the current level's props (cleared with the level).</summary>
    public Transform PropRoot => holeRoot;

    // ------------------------------------------------------------------ hand-made levels (the clubhouse)

    /// <summary>
    /// Paint a hand-made layout with the course tiles: no enemies and no generated obstacles.
    /// The tee box goes round layout.TeeCell, a putting green of <paramref name="greenSize"/> round
    /// each of <paramref name="greens"/>, and sand on <paramref name="sandCells"/>. Add props with
    /// SpawnTree, SpawnBush, SpawnBumper and SpawnFlag afterwards.
    /// </summary>
    public void BuildHandMade(LevelLayout layout, IList<Vector2> greens, float greenSize, IEnumerable<Vector2Int> sandCells)
    {
        CurrentHole = 0;
        Layout = layout;
        ClearHole();

        Obstacles = new ObstaclePlan();
        if (sandCells != null)
        {
            Obstacles.Sand.UnionWith(sandCells);
        }

        handMadeGreens.AddRange(greens);
        handMadeGreenRadius = greenSize;
        Paint(layout);
        UpdateCameraBounds(layout);
    }

    public void SpawnTree(Vector2 centre)
    {
        SpawnDecor("Tree", treeSprite, centre, new Vector2(0f, 0.46f), 0.7f, 2);
    }

    public void SpawnBush(Vector2 centre)
    {
        SpawnDecor("Bush", bushSprite, centre, Vector2.zero, 0.36f, 0, true);
    }

    public void SpawnBumper(Vector2 centre)
    {
        Bumper.Create(holeRoot, centre, bumperFrames);
    }

    /// <summary>A rake gate on a hand-made level (open until SetClosed). Vertical gates block left/right passages.</summary>
    public RakeGate SpawnGate(Vector2 centre, bool vertical)
    {
        return RakeGate.Create(holeRoot, centre, vertical, rakeGateFrames);
    }

    /// <summary>A cup with its flag at <paramref name="position"/>, watching for the ball.</summary>
    public Cup SpawnFlag(Vector2 position)
    {
        GameObject cupGo = new GameObject("Cup");
        cupGo.transform.SetParent(holeRoot, false);
        cupGo.transform.position = position;
        SpriteRenderer cupRenderer = cupGo.AddComponent<SpriteRenderer>();
        cupRenderer.sprite = cupSprite;
        cupRenderer.sortingLayerName = "Ground";
        cupRenderer.sortingOrder = 5;
        Cup cup = cupGo.AddComponent<Cup>();
        cup.Setup(ball, ballVisuals, ballSinkFrames);

        GameObject flagGo = new GameObject("Flag");
        flagGo.transform.SetParent(cupGo.transform, false);
        SpriteRenderer flagRenderer = flagGo.AddComponent<SpriteRenderer>();
        flagRenderer.sortingLayerName = "Player";
        flagRenderer.sortingOrder = 5;
        flagGo.AddComponent<FlagPin>().Setup(flagFrames, ball != null ? ball.transform : null);
        return cup;
    }

    /// <summary>
    /// Deal the boss for a boss hole. A pool of one is that boss every run. Otherwise it's a random
    /// one of the pool's bosses that are built and haven't been dealt yet this run, or any of them once all have.
    /// </summary>
    private static bool PickBoss(BossHole boss, int holeSeed, List<BossKind> kinds)
    {
        if (boss.pool == null || boss.pool.Length == 0)
        {
            kinds.Add(BossKind.GolfCart); // an old prefab entry without a pool: the cart
            return true;
        }

        if (boss.pool.Length == 1)
        {
            kinds.Add(boss.pool[0]);
            return BossCatalog.IsBuilt(boss.pool[0]);
        }

        List<BossKind> open = PoolBosses(boss, false);
        if (open.Count == 0)
        {
            open = PoolBosses(boss, true);
        }

        if (open.Count == 0)
        {
            return false;
        }

        kinds.Add(open[new System.Random(holeSeed ^ 0x2c1b3c6d).Next(open.Count)]);
        return true;
    }

    /// <summary>
    /// A two-boss fight's pair: a boss from the pool not met this run, then a rematch with one that was.
    /// Short of either, it fills up from the rest of the pool. The boss holes before
    /// it deal every enemy boss in the pool, so it's normally two rematches.
    /// </summary>
    private static bool PickFinale(BossHole boss, int holeSeed, List<BossKind> kinds)
    {
        if (boss.pool == null)
        {
            return false;
        }

        System.Random rng = new System.Random(holeSeed ^ 0x2c1b3c6d);
        List<BossKind> unmet = PoolBosses(boss, false);
        List<BossKind> met = PoolBosses(boss, true);
        List<BossKind> all = new List<BossKind>(unmet);
        all.AddRange(met);
        while (kinds.Count < boss.bosses && all.Count > 0)
        {
            List<BossKind> from = kinds.Count == 0 && unmet.Count > 0 ? unmet
                : kinds.Count == 1 && met.Count > 0 ? met : all;
            BossKind pick = from[rng.Next(from.Count)];
            kinds.Add(pick);
            unmet.Remove(pick);
            met.Remove(pick);
            all.Remove(pick);
        }

        return kinds.Count == boss.bosses;
    }

    /// <summary>The pool's built bosses, met (dealt) this run or not, without repeats.</summary>
    private static List<BossKind> PoolBosses(BossHole boss, bool met) =>
        boss.pool.Where(kind => BossCatalog.IsBuilt(kind) && RunState.BossDealt(kind) == met).Distinct().ToList();

    /// <summary>The boss fight on hole <paramref name="holeNumber"/>, or null.</summary>
    public BossHole BossFor(int holeNumber) => course.BossFor(holeNumber);

    /// <summary>A Magpie flies in from off screen to snatch a ball that has sat still (HoleManager), wherever it is on the hole.</summary>
    public void SummonMagpie()
    {
        if (magpiePrefab == null || ball == null)
        {
            return;
        }

        float angle = Random.value * Mathf.PI * 2f;
        Vector2 from = ball.Body.position + Geometry.Direction(angle) * 11f;
        GameObject bird = Instantiate(magpiePrefab, from, Quaternion.identity, holeRoot);
        bird.SetActive(true);
        bird.GetComponent<Magpie>().Hole = this;
        HealthController health = bird.GetComponent<HealthController>();
        health.IncreaseMaximumHealth(health.MaximumHealth * Mathf.Max(0f, EnemyHealthMultiplierFor(CurrentHole) - 1f)); // as RoomController does
    }

    /// <summary>
    /// Where a called Magpie drops a ball it picks up at <paramref name="from"/>: 3-4 tiles away (2-5 if
    /// need be) on dry ground with a clear way there. Back towards the tee if possible (waiting for a lift
    /// mustn't save strokes), and in sand if possible. Never into a fight, a boss arena or the cup.
    /// </summary>
    public bool TryPickDropPoint(Vector2 from, HealthController carrier, out Vector2 point)
    {
        point = from;
        Vector2Int start = Vector2Int.FloorToInt(from);
        RoomController locked = encounters.Find(room => room.State == RoomController.RoomState.Fighting && room.Rect.Contains(start));
        if (locked != null)
        {
            return locked.TryPickDropPoint(from, carrier, out point);
        }

        if (Layout == null || Obstacles == null || !Layout.IsFloor(start))
        {
            return false;
        }

        for (int slack = 0; slack <= 1; slack++)
        {
            List<Vector2Int> cells = new List<Vector2Int>();
            for (int x = start.x - 5; x <= start.x + 5; x++)
            {
                for (int y = start.y - 5; y <= start.y + 5; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    float d = Vector2.Distance(LevelLayout.CellCenter(cell), from);
                    if (d >= 3f - slack && d <= 4f + slack && CanDropAt(cell)
                        && EnemyNav.IsClear(from, LevelLayout.CellCenter(cell), 0.24f))
                    {
                        cells.Add(cell);
                    }
                }
            }

            if (cells.Count > 0)
            {
                int here = Layout.DistanceFromTee[start.x, start.y];
                cells = Prefer(cells, cell => Layout.DistanceFromTee[cell.x, cell.y] <= here);
                cells = Prefer(cells, cell => Obstacles.Sand.Contains(cell));
                point = LevelLayout.CellCenter(cells[Random.Range(0, cells.Count)]);
                return true;
            }
        }

        return false;
    }

    private bool CanDropAt(Vector2Int cell)
    {
        return Obstacles.IsWalkable(Layout, cell) && !Obstacles.Creek.Contains(cell)
            && Vector2Int.Distance(cell, Layout.CupCell) > 1.5f
            && (BossArena == null || !BossArena.Rect.Contains(cell))
            && !encounters.Exists(room => room.State != RoomController.RoomState.Cleared && room.Rect.Contains(cell));
    }

    private static List<Vector2Int> Prefer(List<Vector2Int> cells, System.Predicate<Vector2Int> wanted)
    {
        List<Vector2Int> found = cells.FindAll(wanted);
        return found.Count > 0 ? found : cells;
    }

    public LevelSettings SettingsFor(int holeNumber) => course.SettingsFor(holeNumber);

    /// <summary>What every enemy's HP is multiplied by on hole <paramref name="holeNumber"/>.</summary>
    public float EnemyHealthMultiplierFor(int holeNumber)
    {
        return enemyHealthScale * SettingsFor(holeNumber).enemyHealthMultiplier *
               (1f + enemyHealthPerHole * Mathf.Max(0, holeNumber - 1)) * course.enemyHealth * Endless(EndlessHealth, holeNumber);
    }

    /// <summary><paramref name="perHole"/> compounded for every hole played past the main round (1 up to hole 18).</summary>
    private float Endless(float perHole, int holeNumber) => Mathf.Pow(perHole, Mathf.Max(0, holeNumber - bonusFromHole + 1));

    // ------------------------------------------------------------------ scene setup

    private void DisableSceneLevel()
    {
        foreach (Grid other in FindObjectsByType<Grid>(FindObjectsSortMode.None))
        {
            other.gameObject.SetActive(false);
        }

        foreach (TeeSpawner spawner in FindObjectsByType<TeeSpawner>(FindObjectsSortMode.None))
        {
            spawner.enabled = false; // rooms spawn their own enemies now
        }

        foreach (GameObject enemy in GameObject.FindGameObjectsWithTag("Enemy"))
        {
            enemy.SetActive(false);
        }
    }

    private void BuildGrid()
    {
        GameObject gridGo = new GameObject("Generated Course");
        gridGo.transform.SetParent(transform, false);
        grid = gridGo.AddComponent<Grid>();

        groundMap = CreateTilemap("Fairway", "Ground", 0);
        wallMap = CreateTilemap("Walls", "Ground", 1);
        trimMap = CreateTilemap("Rail Corners", "Ground", 2);
        slopeMap = CreateTilemap("Slope Arrows", "Ground", 2);
        edgeMap = CreateTilemap("Banks And Shadows", "Ground", 1);
        decalMap = CreateTilemap("Decals", "Ground", 1);
        bridgeMap = CreateTilemap("Bridges", "Ground", 3);

        waterAnimator = groundMap.gameObject.AddComponent<TileAnimator>();
        waterAnimator.Setup(groundMap, 4f);
        slopeAnimator = slopeMap.gameObject.AddComponent<TileAnimator>();
        slopeAnimator.Setup(slopeMap, 8f);

        // Invisible trigger tilemaps the ball reads its surface from (see SurfaceZone).
        zoneTile = ScriptableObject.CreateInstance<Tile>();
        zoneTile.sprite = sand != null ? sand : rough;
        zoneTile.colliderType = Tile.ColliderType.Grid;
        roughZoneMap = CreateZoneMap("Rough Zone", SurfaceZone.SurfaceKind.Rough, roughDrag, 1f, null, null);
        sandZoneMap = CreateZoneMap("Sand Zone", SurfaceZone.SurfaceKind.Sand, sandDrag, sandShotPower,
                                    course.snow ? DustFrames() : sandPuffFrames, null);
        waterZoneMap = CreateZoneMap("Water Zone", SurfaceZone.SurfaceKind.Water, 1f, 1f, null, splashFrames);
        if (ArtFrames("Ice") != null)
        {
            iceZoneMap = CreateZoneMap("Ice Zone", SurfaceZone.SurfaceKind.Ice, IceDrag, 1f, null, null);
            thinIceZoneMap = CreateZoneMap("Thin Ice Zone", SurfaceZone.SurfaceKind.ThinIce, IceDrag, 1f, null, null);
            chasmZoneMap = CreateZoneMap("Crevasse Zone", SurfaceZone.SurfaceKind.Chasm, 1f, 1f, null, DustFrames());
        }

        // Walls: tagged/layered like the old hand-made walls so abilities and spawners still work.
        GameObject wallGo = wallMap.gameObject;
        wallGo.tag = "Wall";
        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            wallGo.layer = wallLayer;
        }

        Rigidbody2D body = wallGo.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        TilemapCollider2D tileCollider = wallGo.AddComponent<TilemapCollider2D>();
        tileCollider.usedByComposite = true;
        CompositeCollider2D composite = wallGo.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;

        GameObject boundsGo = new GameObject("Camera Bounds");
        boundsGo.transform.SetParent(gridGo.transform, false);
        cameraBounds = boundsGo.AddComponent<PolygonCollider2D>();
        cameraBounds.isTrigger = true;
        cameraBounds.enabled = false; // shape only, used by the Cinemachine confiner

        holeRoot = new GameObject("Hole Objects").transform;
        holeRoot.SetParent(transform, false);
    }

    private Tilemap CreateTilemap(string name, string sortingLayer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(grid.transform, false);
        Tilemap map = go.AddComponent<Tilemap>();
        TilemapRenderer renderer = go.AddComponent<TilemapRenderer>();
        renderer.sortingLayerName = sortingLayer;
        renderer.sortingOrder = order;
        return map;
    }

    private Tilemap CreateZoneMap(string name, SurfaceZone.SurfaceKind kind, float drag, float shotPower,
                                  Sprite[] shotEffect, Sprite[] hazardEffect)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(grid.transform, false);
        Tilemap map = go.AddComponent<Tilemap>(); // no renderer: the painted ground shows the surface
        TilemapCollider2D shape = go.AddComponent<TilemapCollider2D>();
        shape.isTrigger = true;
        go.AddComponent<SurfaceZone>().Setup(kind, drag, shotPower, Vector2.zero, shotEffect, hazardEffect);
        return map;
    }

    // ------------------------------------------------------------------ painting

    private void Paint(LevelLayout layout)
    {
        int pad = outOfBoundsPadding;
        List<Vector3Int> groundCells = new List<Vector3Int>();
        List<TileBase> groundTilesList = new List<TileBase>();
        List<Vector3Int> wallCells = new List<Vector3Int>();
        List<TileBase> wallTilesList = new List<TileBase>();
        List<Vector3Int> trimCells = new List<Vector3Int>();
        List<TileBase> trimTilesList = new List<TileBase>();

        List<Vector3Int> roughCells = new List<Vector3Int>();
        List<Vector3Int> sandCells = new List<Vector3Int>();
        List<Vector3Int> waterCells = new List<Vector3Int>();
        List<Vector3Int> iceCells = new List<Vector3Int>();
        List<Vector3Int> thinIceCells = new List<Vector3Int>();
        List<Vector3Int> chasmCells = new List<Vector3Int>();
        Sprite[] ice = ArtFrames("Ice");

        Vector2 cup = LevelLayout.CellCenter(layout.CupCell);
        ObstaclePlan obstacles = Obstacles ?? new ObstaclePlan();
        TileBase water = WaterTiles() != null ? waterTiles[0] : null;

        for (int x = -pad; x < layout.Width + pad; x++)
        {
            for (int y = -pad; y < layout.Height + pad; y++)
            {
                Vector3Int cell = new Vector3Int(x, y, 0);

                if (layout.IsFloor(x, y))
                {
                    Vector2Int c = new Vector2Int(x, y);
                    TileBase tile;
                    if (obstacles.Chasm.Contains(c))
                    {
                        tile = GroundTile(Art("Chasm"));
                        (obstacles.Water.Contains(c) ? chasmCells : iceCells).Add(cell); // the bridges are slippery
                    }
                    else if (obstacles.ThinIce.Contains(c))
                    {
                        tile = GroundTile(Art("ThinIce0"));
                        thinIceCells.Add(cell);
                    }
                    else if (obstacles.Water.Contains(c) && water != null)
                    {
                        tile = water;
                        waterCells.Add(cell);
                    }
                    else if (obstacles.Creek.Contains(c) && Art("CreekBed") != null)
                    {
                        tile = GroundTile(Art("CreekBed"));
                    }
                    else if (water != null && IsBridgeOverWater(obstacles, c))
                    {
                        tile = water; // planks over the pond (drawn on the bridge map); no water zone, so it's dry
                    }
                    else if (obstacles.Sand.Contains(c) && sand != null)
                    {
                        tile = GroundTile(sand);
                        sandCells.Add(cell);
                    }
                    else if (obstacles.Ice.Contains(c) && ice != null)
                    {
                        tile = GroundTile(IceSprite(c));
                        iceCells.Add(cell);
                    }
                    else
                    {
                        Sprite sprite = GroundSprite(layout, x, y, cup);
                        tile = GroundTile(sprite);
                        if (sprite == rough)
                        {
                            roughCells.Add(cell);
                        }
                    }

                    groundCells.Add(cell);
                    groundTilesList.Add(tile);
                    continue;
                }

                int edges = (layout.IsFloor(x, y + 1) ? 1 : 0)
                          | (layout.IsFloor(x + 1, y) ? 2 : 0)
                          | (layout.IsFloor(x, y - 1) ? 4 : 0)
                          | (layout.IsFloor(x - 1, y) ? 8 : 0);
                wallCells.Add(cell);
                wallTilesList.Add(WallTile(wallEdges[edges]));

                // Inner corners: fairway only touches diagonally.
                int corners = 0;
                if ((edges & (1 | 2)) == 0 && layout.IsFloor(x + 1, y + 1)) corners |= 1;
                if ((edges & (2 | 4)) == 0 && layout.IsFloor(x + 1, y - 1)) corners |= 2;
                if ((edges & (4 | 8)) == 0 && layout.IsFloor(x - 1, y - 1)) corners |= 4;
                if ((edges & (8 | 1)) == 0 && layout.IsFloor(x - 1, y + 1)) corners |= 8;
                if (corners != 0 && wallCorners[corners] != null)
                {
                    trimCells.Add(cell);
                    trimTilesList.Add(GroundTile(wallCorners[corners]));
                }
            }
        }

        groundMap.SetTiles(groundCells.ToArray(), groundTilesList.ToArray());
        wallMap.SetTiles(wallCells.ToArray(), wallTilesList.ToArray());
        trimMap.SetTiles(trimCells.ToArray(), trimTilesList.ToArray());

        FillZone(roughZoneMap, roughCells);
        FillZone(sandZoneMap, sandCells);
        FillZone(waterZoneMap, waterCells);
        if (iceZoneMap != null)
        {
            FillZone(iceZoneMap, iceCells);
            FillZone(thinIceZoneMap, thinIceCells);
            FillZone(chasmZoneMap, chasmCells);
        }

        if (waterCells.Count > 0)
        {
            waterAnimator.Add(waterTiles);
        }

        PaintSlopes(obstacles);
        PaintCreeksAndBridges(obstacles);
        PaintEdges(layout, obstacles);
        PaintDecals(layout, obstacles, cup);
    }

    private Sprite IceSprite(Vector2Int c)
    {
        Sprite[] ice = ArtFrames("Ice");
        return ice[(c.x * 7 + c.y * 13) % 5 % ice.Length]; // scattered, no visible rows
    }

    private void FillZone(Tilemap map, List<Vector3Int> cells)
    {
        TileBase[] tiles = new TileBase[cells.Count];
        System.Array.Fill(tiles, zoneTile);

        map.SetTiles(cells.ToArray(), tiles);
    }

    private TileBase[] WaterTiles()
    {
        if (waterTiles == null && waterFrames != null && waterFrames.Length > 0)
        {
            waterTiles = System.Array.ConvertAll<Sprite, TileBase>(waterFrames, GroundTile);
        }

        return waterTiles;
    }

    /// <summary>Arrow overlay on every slope tile, plus one push zone per slope patch.</summary>
    private void PaintSlopes(ObstaclePlan obstacles)
    {
        foreach (PlannedObstacle slope in obstacles.Obstacles)
        {
            if (slope.Kind != ObstacleKind.Slope)
            {
                continue;
            }

            TileBase[] frames = SlopeTiles(slope.Direction);
            if (frames != null)
            {
                foreach (Vector2Int c in slope.Cells)
                {
                    slopeMap.SetTile(new Vector3Int(c.x, c.y, 0), frames[0]);
                }

                slopeAnimator.Add(frames);
            }

            GameObject zone = new GameObject($"Slope {slope.Direction}");
            zone.transform.SetParent(holeRoot, false);
            zone.transform.position = slope.Area.center;
            BoxCollider2D box = zone.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = slope.Area.size;
            zone.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Slope, 1f, 1f, (Vector2)slope.Direction * slopePush);
        }
    }

    /// <summary>The arrow frames turned to point downhill (cached per direction).</summary>
    private TileBase[] SlopeTiles(Vector2Int downhill)
    {
        if (slopeArrowFrames == null || slopeArrowFrames.Length == 0)
        {
            return null;
        }

        if (!slopeTiles.TryGetValue(downhill, out TileBase[] frames))
        {
            float angle = Mathf.Atan2(downhill.y, downhill.x) * Mathf.Rad2Deg - 90f; // art points up
            Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle));
            frames = new TileBase[slopeArrowFrames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                Tile tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = slopeArrowFrames[i];
                tile.colliderType = Tile.ColliderType.None;
                tile.transform = turn;
                tile.flags = TileFlags.LockTransform | TileFlags.LockColor;
                frames[i] = tile;
            }

            slopeTiles[downhill] = frames;
        }

        return frames;
    }

    private Sprite GroundSprite(LevelLayout layout, int x, int y, Vector2 cup)
    {
        Vector2 centre = new Vector2(x + 0.5f, y + 0.5f);

        if (layout.GreenRoom >= 0 && layout.RoomAt(new Vector2Int(x, y)) == layout.GreenRoom &&
            Vector2.Distance(centre, cup) <= greenRadius)
        {
            return puttingGreen;
        }

        foreach (Vector2 green in handMadeGreens)
        {
            if (Vector2.Distance(centre, green) <= handMadeGreenRadius)
            {
                return puttingGreen;
            }
        }

        Vector2Int tee = layout.TeeCell;
        if (Mathf.Abs(x - tee.x) <= 1 && Mathf.Abs(y - tee.y) <= 1)
        {
            return teeBox;
        }

        // A one-tile band of rough along the rails.
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (!layout.IsFloor(x + dx, y + dy))
                {
                    return rough;
                }
            }
        }

        int stripe = Mathf.FloorToInt((x + y * 0.5f) / Mathf.Max(1, stripeWidth));
        return (stripe & 1) == 0 ? fairwayLight : fairwayDark;
    }

    private Tile GroundTile(Sprite sprite)
    {
        return CachedTile(groundTiles, sprite, Tile.ColliderType.None);
    }

    private Tile WallTile(Sprite sprite)
    {
        return CachedTile(wallTiles, sprite, Tile.ColliderType.Grid);
    }

    private static Tile CachedTile(Dictionary<Sprite, Tile> cache, Sprite sprite, Tile.ColliderType collider)
    {
        if (sprite == null)
        {
            return null;
        }

        if (!cache.TryGetValue(sprite, out Tile tile))
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            tile.sprite = sprite;
            tile.colliderType = collider;
            cache[sprite] = tile;
        }

        return tile;
    }

    // ------------------------------------------------------------------ hole objects

    private void ClearHole()
    {
        groundMap.ClearAllTiles();
        wallMap.ClearAllTiles();
        trimMap.ClearAllTiles();
        slopeMap.ClearAllTiles();
        edgeMap.ClearAllTiles();
        decalMap.ClearAllTiles();
        bridgeMap.ClearAllTiles();
        SetGroundTint(Color.white);
        roughZoneMap.ClearAllTiles();
        sandZoneMap.ClearAllTiles();
        waterZoneMap.ClearAllTiles();
        if (iceZoneMap != null)
        {
            iceZoneMap.ClearAllTiles();
            thinIceZoneMap.ClearAllTiles();
            chasmZoneMap.ClearAllTiles();
        }

        waterAnimator.Clear();
        slopeAnimator.Clear();
        encounters.Clear();
        handMadeGreens.Clear();
        EnemyNav.ClearPits();
        HotSpring.Refill();

        for (int i = holeRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(holeRoot.GetChild(i).gameObject);
        }

        CurrentCup = null;
        BossArena = null;
        Card = null;
        Ace = null;
    }

    private void SpawnHoleObjects(LevelLayout layout, List<EncounterPlan> fights, System.Random rng)
    {
        CurrentCup = SpawnFlag(LevelLayout.CellCenter(layout.CupCell));
        SpawnObstacles(rng);
        BuildEncounters(layout, fights, rng);
        if (Card != null && Card.Piece == SetPiece.Whiteout)
        {
            Blizzard.Create(holeRoot, ball, ArtFrames("GustStreak"));
        }
    }

    // ------------------------------------------------------------------ obstacles

    /// <summary>The solid and moving obstacles (sand, water and slopes are painted in Paint).</summary>
    private void SpawnObstacles(System.Random rng)
    {
        if (Obstacles == null)
        {
            return;
        }

        float enemyScale = EnemyHealthMultiplierFor(CurrentHole);
        bool chestLeft = Card != null && Card.Piece == SetPiece.IcePalace;
        foreach (PlannedObstacle o in Obstacles.Obstacles)
        {
            Vector2 centre = o.Area.center;
            float spin = (rng.Next(2) == 0 ? 1f : -1f);

            switch (o.Kind)
            {
                case ObstacleKind.Tree:
                    SpawnDecor("Tree", treeSprite, centre, new Vector2(0f, 0.46f), 0.7f, 2);
                    break;

                case ObstacleKind.Bush:
                    SpawnDecor("Bush", bushSprite, centre, Vector2.zero, 0.36f, 0, true);
                    break;

                case ObstacleKind.Bumper:
                    foreach (Vector2Int c in o.Cells)
                    {
                        Bumper.Create(holeRoot, LevelLayout.CellCenter(c), bumperFrames);
                    }

                    break;

                case ObstacleKind.Windmill:
                    Windmill.Create(holeRoot, centre, windmillBase, windmillBlades,
                                    spin * (60f + (float)rng.NextDouble() * 40f), rng.Next(4) * 90f);
                    break;

                case ObstacleKind.Sprinkler:
                    Sprinkler.Create(holeRoot, centre, sprinklerFrames, sprayFrames,
                                     spin * (40f + (float)rng.NextDouble() * 25f), sprinklerPush, rng.Next(360));
                    break;

                case ObstacleKind.Mower:
                    {
                        Vector2 a = LevelLayout.CellCenter(o.Area.min);
                        Vector2 b = LevelLayout.CellCenter(o.Area.max - Vector2Int.one);
                        if (rng.Next(2) == 0)
                        {
                            (a, b) = (b, a);
                        }

                        Mower.Create(holeRoot, a, b, mowerFrames, mowerDamage);
                        break;
                    }

                case ObstacleKind.Mushroom:
                    foreach (Vector2Int c in o.Cells)
                    {
                        Mushroom.Create(holeRoot, LevelLayout.CellCenter(c), ArtFrames("Mushroom"), ArtFrames("Spores"));
                    }

                    break;

                case ObstacleKind.RottenLog:
                    RottenLog.Create(holeRoot, centre, o.Direction.y != 0, 3, ArtFrames("RottenLog"), ArtFrames("Splinters"));
                    break;

                case ObstacleKind.IceBlock:
                    SpawnIceBlock(centre, chestLeft && o.Room == Obstacles.SetPieceRoom, rng.Next(BlocksPerGold) == 0);
                    chestLeft &= o.Room != Obstacles.SetPieceRoom;
                    break;

                case ObstacleKind.ThinIce:
                    Pit.Create(this, ball, o.Cells, false, splashFrames, ArtFrames("IceChips"));
                    break;

                case ObstacleKind.Crevasse:
                    Pit.Create(this, ball, o.Cells.FindAll(c => !o.Bridge.Contains(c)), true, DustFrames(), null);
                    break;

                case ObstacleKind.HotSpring:
                    HotSpring.Create(holeRoot, o.Area, ball, Art("HotSpring"), ArtFrames("Steam"));
                    if (o.Wet.Count > 0)
                    {
                        Pit.Create(this, ball, o.Wet, false, splashFrames, ArtFrames("IceChips"));
                    }

                    break;

                case ObstacleKind.SkiJump:
                    SkiJump.Create(holeRoot, o.Area, o.Direction, ball, Art("SkiRamp"));
                    break;

                case ObstacleKind.SnowCannon:
                    SnowCannon.Attach(Sprinkler.Create(holeRoot, centre, ArtFrames("SnowCannon"), ArtFrames("SnowSpray"),
                                                       spin * (30f + (float)rng.NextDouble() * 20f), sprinklerPush, rng.Next(360)), this);
                    break;

                case ObstacleKind.Icicles:
                    Icicles.Create(holeRoot, o.Area, ball, ArtFrames("IcicleRow"), Art("IcicleShadow"), ArtFrames("IceChips"),
                                   Icicles.Damage * enemyScale);
                    break;

                case ObstacleKind.SnowballLane:
                    {
                        Vector2 half = (Vector2)o.Direction * ((o.Cells.Count - 1) * 0.5f);
                        SnowballLane.Create(holeRoot, centre - half, centre + half, Art("SnowChute"), ArtFrames("Snowball"), DustFrames(),
                                            SnowballDamage * enemyScale, 1f + (float)rng.NextDouble() * (SnowballLane.Interval - 1f));
                        break;
                    }

                case ObstacleKind.HollowLog:
                    HollowLog.Create(holeRoot, centre, o.Direction.y != 0, 4, Art("HollowLog"));
                    break;

                case ObstacleKind.Beehive:
                    Beehive.Create(holeRoot, centre, new Vector2(0f, 0.46f), Art("BeehiveTree"), Art("BeehiveTreeEmpty"),
                                   ArtFrames("Bees"), BeeDamage * EnemyHealthMultiplierFor(CurrentHole));
                    break;

                case ObstacleKind.Warren:
                    if (o.Cells.Count == 2)
                    {
                        Warren.CreatePair(holeRoot, LevelLayout.CellCenter(o.Cells[0]), LevelLayout.CellCenter(o.Cells[1]),
                                          Art("Burrow"), DustFrames());
                    }

                    break;

                case ObstacleKind.Furniture:
                    SpawnFurniture(o);
                    break;
            }
        }
    }

    /// <summary>An ice block, with what's frozen in it showing through: the Ice Palace's chest, or a few coins.</summary>
    private RottenLog SpawnIceBlock(Vector2 centre, bool chest, bool gold)
    {
        RottenLog block = RottenLog.Create(holeRoot, centre, false, 1, ArtFrames(chest ? "IceBlockChest" : gold ? "IceBlockGold" : "IceBlock"),
                                           ArtFrames("IceChips"));
        block.name = "Ice Block";
        if (chest)
        {
            block.Broken += () => RewardPickup.SpawnChest(centre, holeRoot, null);
        }
        else if (gold)
        {
            block.Broken += () =>
            {
                RunState.AddGold(FrozenGold, GoldSource.Other);
                SpriteFx.Spawn(ArtFrames("GoldPop"), centre + Vector2.up * 0.5f, 7f, "Player", 5);
            };
        }

        return block;
    }

    // ------------------------------------------------------------------ art, creeks, bridges, edges, decals

    /// <summary>The course's art bank (CourseObstacleArt.bank), else Resources/CourseArt.</summary>
    private CourseArt ArtBank => courseArt != null ? courseArt : CourseArt.Default;

    private Sprite Art(string spriteName)
    {
        return ArtBank.Find(spriteName);
    }

    public Sprite[] ArtFrames(string prefix)
    {
        return ArtBank.Frames(prefix);
    }

    private Sprite[] DustFrames()
    {
        return ArtBank.Frames("Dust-Sheet_");
    }

    private void SetGroundTint(Color tint)
    {
        groundMap.color = tint;
        edgeMap.color = tint;
        decalMap.color = tint;
    }

    private static bool IsBridgeOverWater(ObstaclePlan plan, Vector2Int cell) =>
        plan.Obstacles.Exists(o => o.Kind == ObstacleKind.Water && o.Bridge.Contains(cell));

    /// <summary>
    /// Creeks: a flowing ripple overlay turned downstream, a push zone either side of the footbridge,
    /// a drain where a creek without a pond ends. Planks on every footbridge (creeks, the Mill Pond,
    /// the island green's moat).
    /// </summary>
    private void PaintCreeksAndBridges(ObstaclePlan obstacles)
    {
        foreach (PlannedObstacle o in obstacles.Obstacles)
        {
            if (o.Bridge.Count > 0)
            {
                string planks = o.Kind == ObstacleKind.Crevasse ? "IceBridge" : "Plank";
                TileBase[] plank = TurnedTiles(planks, new[] { Art(planks) }, o.BridgeAxis);
                if (plank != null)
                {
                    foreach (Vector2Int c in o.Bridge)
                    {
                        bridgeMap.SetTile(new Vector3Int(c.x, c.y, 0), plank[0]);
                    }
                }
            }

            if (o.Kind != ObstacleKind.Creek)
            {
                continue;
            }

            TileBase[] flow = TurnedTiles("CreekFlow", ArtFrames("CreekFlow"), o.Direction);
            int length = o.Direction.x != 0 ? o.Area.width : o.Area.height;
            TileBase[] grate = o.Wet.Count == 0 ? TurnedTiles("Grate", new[] { Art("Grate") }, o.Direction) : null;
            foreach (Vector2Int c in o.Cells)
            {
                if (o.Bridge.Contains(c))
                {
                    continue;
                }

                bool end = ObstaclePlanner.AlongIndex(o, c) == length - 1;
                TileBase tile = end && grate != null ? grate[0] : (flow != null ? flow[0] : null);
                if (tile != null)
                {
                    slopeMap.SetTile(new Vector3Int(c.x, c.y, 0), tile);
                }
            }

            if (flow != null)
            {
                slopeAnimator.Add(flow);
            }

            // Push zones: the stretch above the bridge and the stretch below it (the bridge is dry).
            int bridgeAt = -1;
            foreach (Vector2Int c in o.Bridge)
            {
                bridgeAt = ObstaclePlanner.AlongIndex(o, c);
            }

            AddCreekZone(o, 0, bridgeAt < 0 ? length - 1 : bridgeAt - 1);
            if (bridgeAt >= 0)
            {
                AddCreekZone(o, bridgeAt + 1, length - 1);
            }
        }
    }

    /// <summary>A push zone over the creek rows <paramref name="from"/>..<paramref name="to"/> (counted from upstream).</summary>
    private void AddCreekZone(PlannedObstacle creek, int from, int to)
    {
        if (to < from)
        {
            return;
        }

        Vector2 upstreamCentre = creek.Area.center - (Vector2)creek.Direction * ((creek.Direction.x != 0 ? creek.Area.width : creek.Area.height) * 0.5f);
        float rows = to - from + 1;
        Vector2 centre = upstreamCentre + (Vector2)creek.Direction * (from + rows * 0.5f);
        GameObject zone = new GameObject($"Creek {creek.Direction}");
        zone.transform.SetParent(holeRoot, false);
        zone.transform.position = centre;
        BoxCollider2D box = zone.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = creek.Direction.x != 0 ? new Vector2(rows, 2f) : new Vector2(2f, rows);
        zone.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Creek, CreekDrag, 1f, (Vector2)creek.Direction * CreekPush);
    }

    /// <summary>Tiles for <paramref name="frames"/> (drawn pointing up) turned to face <paramref name="direction"/>, cached.</summary>
    private TileBase[] TurnedTiles(string key, Sprite[] frames, Vector2Int direction)
    {
        if (frames == null || frames.Length == 0 || frames[0] == null)
        {
            return null;
        }

        string cacheKey = key + direction;
        if (!turnedTiles.TryGetValue(cacheKey, out TileBase[] tiles))
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
            Matrix4x4 turn = Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, angle));
            tiles = new TileBase[frames.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                Tile tile = ScriptableObject.CreateInstance<Tile>();
                tile.sprite = frames[i];
                tile.colliderType = Tile.ColliderType.None;
                tile.transform = turn;
                tile.flags = TileFlags.LockTransform | TileFlags.LockColor;
                tiles[i] = tile;
            }

            turnedTiles[cacheKey] = tiles;
        }

        return tiles;
    }

    /// <summary>
    /// Banks where water or a creek meets dry turf, a lip round every bunker and ice sheet, and a soft shadow on
    /// the turf under each top wall. Tiles are picked by which sides face dry ground (N=1, E=2, S=4, W=8).
    /// </summary>
    private void PaintEdges(LevelLayout layout, ObstaclePlan obstacles)
    {
        for (int x = 0; x < layout.Width; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                if (layout.IsFloor(x, y))
                {
                    PaintEdge(layout, obstacles, new Vector2Int(x, y));
                }
            }
        }
    }

    private void PaintEdge(LevelLayout layout, ObstaclePlan obstacles, Vector2Int c)
    {
        Sprite edge = null;
        if (obstacles.Chasm.Contains(c))
        {
            int mask = EdgeMask(layout, c, n => obstacles.Chasm.Contains(n));
            edge = mask != 0 ? Art("ChasmEdge" + mask) : null;
        }
        else if (IsWet(obstacles, c))
        {
            int mask = EdgeMask(layout, c, n => IsWet(obstacles, n) || IsBridge(obstacles, n));
            edge = mask != 0 ? Art("Bank" + mask) : null;
        }
        else if (obstacles.Sand.Contains(c))
        {
            int mask = EdgeMask(layout, c, n => obstacles.Sand.Contains(n));
            edge = mask != 0 ? Art("SandLip" + mask) : null;
        }
        else if (obstacles.Ice.Contains(c) || obstacles.ThinIce.Contains(c))
        {
            int mask = EdgeMask(layout, c, n => obstacles.Ice.Contains(n) || obstacles.ThinIce.Contains(n));
            edge = mask != 0 ? Art("IceLip" + mask) : null;
        }

        if (edge == null && !layout.IsFloor(c.x, c.y + 1))
        {
            edge = Art("WallShadow");
        }

        edgeMap.SetTile(new Vector3Int(c.x, c.y, 0), GroundTile(edge)); // no edge: null, which clears the cell
    }

    /// <summary>A Fire blast on a winter course: drifts it covers melt for the rest of the hole, ice blocks shatter.</summary>
    private void Melt(Vector2 centre, float radius)
    {
        if (!course.snow || Layout == null || Obstacles == null)
        {
            return;
        }

        Obstacles.Sand.Where(c => Vector2.Distance(LevelLayout.CellCenter(c), centre) <= radius).ToList().ForEach(MeltDrift);

        foreach (RottenLog block in holeRoot.GetComponentsInChildren<RottenLog>())
        {
            if (Vector2.Distance(block.transform.position, centre) <= radius + 0.5f)
            {
                block.Shatter();
            }
        }
    }

    /// <summary>The snowdrift on a tile, if there is one, is gone: back to the ice or plain ground under it.</summary>
    public void MeltDrift(Vector2Int c)
    {
        if (!Obstacles.Sand.Remove(c))
        {
            return;
        }

        sandZoneMap.SetTile(new Vector3Int(c.x, c.y, 0), null);
        RestoreGround(c);
        SpriteFx.Spawn(DustFrames(), LevelLayout.CellCenter(c), 14f, "Player", 3);
    }

    /// <summary>What lay on a tile, or was wrong with it, is gone: show the ice or plain ground there again.</summary>
    private void RestoreGround(Vector2Int c)
    {
        Vector3Int cell = new Vector3Int(c.x, c.y, 0);
        bool ice = iceZoneMap != null && Obstacles.Ice.Contains(c);
        Sprite ground = ice ? IceSprite(c) : GroundSprite(Layout, c.x, c.y, LevelLayout.CellCenter(Layout.CupCell));
        groundMap.SetTile(cell, GroundTile(ground));
        if (ice)
        {
            iceZoneMap.SetTile(cell, zoneTile);
        }
        else if (ground == rough)
        {
            roughZoneMap.SetTile(cell, zoneTile);
        }

        RepaintEdges(c);
    }

    /// <summary>A tile's ground changed: draw its edge again, and those of its neighbours.</summary>
    private void RepaintEdges(Vector2Int c)
    {
        PaintEdge(Layout, Obstacles, c);
        foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
        {
            if (Layout.IsFloor(c + side))
            {
                PaintEdge(Layout, Obstacles, c + side);
            }
        }
    }

    /// <summary>The course has ice, so its ground can give way (<see cref="WeakenGround"/>).</summary>
    public bool HasThinIce => thinIceZoneMap != null;

    /// <summary>
    /// Solid floor becomes thin ice (the Emperor), for ShowCracks and then OpenThinIce or <see cref="MendThinIce"/>. From
    /// here on the ball doesn't count it as dry ground, so a splash can't put it back where there's water by then.
    /// </summary>
    public void WeakenGround(ICollection<Vector2Int> cells)
    {
        Obstacles.ThinIce.UnionWith(cells);
        foreach (Vector2Int c in cells)
        {
            Vector3Int cell = new Vector3Int(c.x, c.y, 0);
            decalMap.SetTile(cell, null);
            thinIceZoneMap.SetTile(cell, zoneTile);
            RepaintEdges(c);
        }
    }

    /// <summary>Weakened ground holds after all.</summary>
    public void MendThinIce(ICollection<Vector2Int> cells)
    {
        Obstacles.ThinIce.ExceptWith(cells);
        foreach (Vector2Int c in cells)
        {
            thinIceZoneMap.SetTile(new Vector3Int(c.x, c.y, 0), null);
            RestoreGround(c);
        }
    }

    /// <summary>Thin ice with this many cracks (Pit, the Emperor).</summary>
    public void ShowCracks(IEnumerable<Vector2Int> cells, int cracks)
    {
        foreach (Vector2Int c in cells)
        {
            groundMap.SetTile(new Vector3Int(c.x, c.y, 0), GroundTile(Art("ThinIce" + cracks)));
        }
    }

    /// <summary>Thin ice gives way: it's water for the rest of the hole (Pit, the Emperor).</summary>
    public void OpenThinIce(ICollection<Vector2Int> cells)
    {
        Obstacles.ThinIce.ExceptWith(cells);
        Obstacles.Water.UnionWith(cells);
        TileBase water = GroundTile(waterFrames[0]);
        if (!waterAnimator.IsPlaying(WaterTiles()))
        {
            waterAnimator.Add(waterTiles);
        }
        else
        {
            water = waterAnimator.Current(waterTiles);
        }

        foreach (Vector2Int c in cells)
        {
            Vector3Int cell = new Vector3Int(c.x, c.y, 0);
            groundMap.SetTile(cell, water);
            thinIceZoneMap.SetTile(cell, null);
            waterZoneMap.SetTile(cell, zoneTile);
        }

        foreach (Vector2Int c in cells)
        {
            RepaintEdges(c);
        }
    }

    /// <summary>
    /// Blow a snowdrift onto a tile, if it's plain open ground in the same room as <paramref name="from"/> (a
    /// snow cannon). Doorways, the green and the tee box stay clear.
    /// </summary>
    public bool TryAddDrift(Vector2Int c, Vector2Int from)
    {
        if (!IsPlainGround(c, from))
        {
            return false;
        }

        AddDrift(c);
        return true;
    }

    /// <summary>Heap snow on a floor tile, whatever its ground is (the Snowplow; others ask TryAddDrift).</summary>
    public void AddDrift(Vector2Int c)
    {
        Vector3Int cell = new Vector3Int(c.x, c.y, 0);
        Obstacles.Sand.Add(c);
        groundMap.SetTile(cell, GroundTile(sand));
        decalMap.SetTile(cell, null);
        roughZoneMap.SetTile(cell, null);
        sandZoneMap.SetTile(cell, zoneTile);
        RepaintEdges(c);
        SpriteFx.Spawn(DustFrames(), LevelLayout.CellCenter(c), 14f, "Player", 3);
    }

    /// <summary>Icicles come down on these tiles once, after their usual warning (the Snowplow's crash).</summary>
    public Icicles DropIcicles(RectInt tiles) =>
        Icicles.Drop(holeRoot, tiles, ball, ArtFrames("IcicleRow"), Art("IcicleShadow"), ArtFrames("IceChips"));

    /// <summary>
    /// Stand an ice block in a cell (a Yeti's throw), if it and all eight round it are plain open ground in the same
    /// room as <paramref name="from"/>, so no block can cut a room in two, and nothing is standing there. Otherwise null.
    /// </summary>
    public RottenLog TryAddIceBlock(Vector2Int c, Vector2Int from)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                Vector2Int near = c + new Vector2Int(x, y);
                if (!IsPlainGround(near, from) || Obstacles.Water.Contains(near) || Obstacles.ThinIce.Contains(near) || Obstacles.Chasm.Contains(near))
                {
                    return null;
                }
            }
        }

        if (System.Array.Exists(Physics2D.OverlapBoxAll(LevelLayout.CellCenter(c), Vector2.one, 0f), hit => hit.TryGetComponent(out HealthController _)))
        {
            return null; // the ball or an enemy
        }

        return StandIceBlock(c);
    }

    /// <summary>An empty ice block in a cell, which is in the way until it breaks.</summary>
    private RottenLog StandIceBlock(Vector2Int c)
    {
        Obstacles.Used.Add(c);
        Obstacles.Blocked.Add(c);
        RottenLog block = SpawnIceBlock(LevelLayout.CellCenter(c), false, false);
        block.Broken += () =>
        {
            Obstacles.Used.Remove(c);
            Obstacles.Blocked.Remove(c);
        };
        return block;
    }

    /// <summary>Open floor nothing is on, in the same room as <paramref name="from"/>: not the green, the tee box or a doorway.</summary>
    private bool IsPlainGround(Vector2Int c, Vector2Int from)
    {
        int room = Layout.RoomAt(c);
        if (room < 0 || room != Layout.RoomAt(from) || room == Layout.GreenRoom || !Layout.IsFloor(c)
            || Obstacles.Used.Contains(c) || Obstacles.Sand.Contains(c)
            || (Mathf.Abs(c.x - Layout.TeeCell.x) <= 1 && Mathf.Abs(c.y - Layout.TeeCell.y) <= 1))
        {
            return false;
        }

        foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
        {
            if (Layout.IsFloor(c + side) && Layout.RoomAt(c + side) != room)
            {
                return false; // right in a doorway
            }
        }

        return true;
    }

    private static bool IsWet(ObstaclePlan plan, Vector2Int c)
    {
        return plan.Water.Contains(c) || (plan.Creek.Contains(c) && !IsBridge(plan, c));
    }

    private static bool IsBridge(ObstaclePlan plan, Vector2Int c) => plan.Obstacles.Exists(o => o.Bridge.Contains(c));

    /// <summary>Sides (N=1, E=2, S=4, W=8) whose neighbour is floor but not <paramref name="same"/>.</summary>
    private static int EdgeMask(LevelLayout layout, Vector2Int c, System.Func<Vector2Int, bool> same)
    {
        int mask = 0;
        Vector2Int[] sides = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        for (int i = 0; i < 4; i++)
        {
            Vector2Int n = c + sides[i];
            if (layout.IsFloor(n) && !same(n))
            {
                mask |= 1 << i;
            }
        }

        return mask;
    }

    /// <summary>
    /// Flowers, clover, leaves, pebbles and ferns scattered over open turf (about DecalsPerRoom per
    /// room, one per FairwayTilesPerDecal fairway tiles between rooms), with the odd broken tee. Never on obstacles, hazards, the tee box, the putting green or a doorway.
    /// Seeded per hole on their own generator, so they never shift the layout.
    /// </summary>
    private void PaintDecals(LevelLayout layout, ObstaclePlan obstacles, Vector2 cup)
    {
        Sprite[] decals = ArtFrames("Decal");
        if (decals == null || CurrentHole <= 0)
        {
            return;
        }

        Sprite brokenTee = Art("DecalTee");
        System.Random rng = new System.Random(decorSeed);
        HashSet<Vector2Int> doorways = ObstaclePlanner.FindDoorways(layout);
        for (int x = 0; x < layout.Width; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                Vector2Int c = new Vector2Int(x, y);
                if (!layout.IsFloor(c) || obstacles.Used.Contains(c) || obstacles.Water.Contains(c) || obstacles.Sand.Contains(c)
                    || doorways.Contains(c) || (Mathf.Abs(x - layout.TeeCell.x) <= 1 && Mathf.Abs(y - layout.TeeCell.y) <= 1))
                {
                    continue;
                }

                int room = layout.RoomAt(c);
                if (room == layout.GreenRoom && Vector2.Distance(LevelLayout.CellCenter(c), cup) <= greenRadius + 0.5f)
                {
                    continue;
                }

                float chance = room >= 0
                    ? DecalsPerRoom / Mathf.Max(1f, layout.Rooms[room].width * layout.Rooms[room].height)
                    : 1f / FairwayTilesPerDecal;
                if (BossArena != null && room == layout.GreenRoom)
                {
                    chance *= 0.5f;
                }

                if (rng.NextDouble() >= chance)
                {
                    continue;
                }

                double roll = rng.NextDouble();
                Sprite pick = roll < 0.02 && brokenTee != null ? brokenTee : decals[rng.Next(decals.Length)];
                decalMap.SetTile(new Vector3Int(x, y, 0), GroundTile(pick));
            }
        }
    }

    /// <summary>A bench, ball washer, yardage post, bin or fence standing against a wall (solid, small), or a warming hut.</summary>
    private void SpawnFurniture(PlannedObstacle o)
    {
        string[] names = { "Bench", "BallWasher", "YardagePost", "Bin", "FrozenFence", "WarmingHut" };
        Sprite sprite = Art(names[Mathf.Clamp(o.Variant, 0, names.Length - 1)]);
        if (sprite == null)
        {
            return;
        }

        Vector2 centre = o.Area.center;
        GameObject go = new GameObject(names[Mathf.Clamp(o.Variant, 0, names.Length - 1)]);
        go.transform.SetParent(holeRoot, false);
        // Nudge it back against its wall.
        go.transform.position = centre - (Vector2)o.Direction * 0.15f;
        ObstacleUtil.MakeSolid(go);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, 1);
        if (o.Variant == 0 || o.Variant >= 4)
        {
            BoxCollider2D box = go.AddComponent<BoxCollider2D>();
            box.size = o.Variant == 5 ? new Vector2(1.7f, 1.5f) : new Vector2(0.85f, 0.45f);
        }
        else
        {
            go.AddComponent<CircleCollider2D>().radius = o.Variant == 2 ? 0.14f : 0.3f;
        }
    }

    /// <summary>A sign beside the tee box with the hole's number, par and title (may be empty).</summary>
    private void SpawnHoleSign(LevelLayout layout, string title, int holeNumber)
    {
        Sprite board = Art("HoleSign");
        if (board == null)
        {
            return;
        }

        Vector2Int[] offsets =
        {
            new Vector2Int(-2, 1), new Vector2Int(2, 1), new Vector2Int(-2, -1), new Vector2Int(2, -1),
            new Vector2Int(-2, 0), new Vector2Int(2, 0), new Vector2Int(0, 2), new Vector2Int(0, -2),
        };
        HashSet<Vector2Int> doorways = ObstaclePlanner.FindDoorways(layout);
        foreach (Vector2Int offset in offsets)
        {
            Vector2Int cell = layout.TeeCell + offset;
            if (!layout.IsFloor(cell) || Obstacles.Used.Contains(cell) || Obstacles.Water.Contains(cell) || doorways.Contains(cell)
                || layout.RoomAt(cell) != layout.TeeRoom || (IsPar3 && Ace.Lane.Contains(cell)))
            {
                continue;
            }

            GameObject go = new GameObject($"Hole Sign ({title})");
            go.transform.SetParent(holeRoot, false);
            go.transform.position = LevelLayout.CellCenter(cell) - new Vector2(0f, 0.4f);
            ObstacleUtil.MakeSolid(go);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = board;
            ObstacleUtil.SortOnGround(sr, 3);
            go.AddComponent<CircleCollider2D>().radius = 0.12f;

            WorldLabel.Create(go.transform, $"HOLE {holeNumber}  PAR {layout.Par}\n{title.ToUpperInvariant()}".TrimEnd(),
                              HoleSignTextCentre, HoleSignTextBox, sr, SignFont, WorldLabel.Ink);
            return;
        }
    }

    /// <summary>The board's writable area, relative to the sign's pivot (the foot of its post); matches the art.</summary>
    private static readonly Vector2 HoleSignTextCentre = new Vector2(0f, 1.125f);
    private static readonly Vector2 HoleSignTextBox = new Vector2(1.65f, 0.66f);

    /// <summary>A solid piece of scenery with a round collider (its centre is <paramref name="centre"/>).</summary>
    private void SpawnDecor(string name, Sprite sprite, Vector2 centre, Vector2 colliderOffset, float radius, int order, bool low = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(holeRoot, false);
        // The sprite's pivot can sit below the canopy (tree): line the canopy up with the footprint.
        go.transform.position = centre - colliderOffset;
        ObstacleUtil.MakeSolid(go, low);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, order);

        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.offset = colliderOffset;
        circle.radius = radius;
    }

    // ------------------------------------------------------------------ encounters

    private class EncounterPlan
    {
        public int Room;
        public bool OnRoute;
        public GameObject[][] Waves;
        public EliteTrait[][] Elites;
        public EnemyTeam[] Teams;
        public int Total;
        public int EliteCount;
        public RewardKind Reward;
    }

    /// <summary>
    /// Rolls which rooms lock with enemies inside (never the tee or green room) and adds par for
    /// the fights the shortest route can't avoid. Built later by BuildEncounters, once the
    /// obstacles are planned around them. A par 3 keeps its <paramref name="quietRooms"/> free too.
    /// </summary>
    private List<EncounterPlan> RollEncounters(LevelLayout layout, LevelSettings settings, System.Random rng, int maxRouteEncounters,
                                               System.Random eliteRng, System.Random rewardRng, System.Random teamRng,
                                               int setPieceRoom, EnemyKind bias,
                                               ICollection<int> quietRooms = null)
    {
        bool bonusHole = CurrentHole >= bonusFromHole;
        bool shackRolled = false;
        List<EncounterPlan> fights = new List<EncounterPlan>();
        if ((settings.enemies & ~EnemyKind.Tee) == 0)
        {
            return fights;
        }

        int routeEnemies = 0;
        int routeEncounters = 0;

        // Visit rooms in a shuffled order so the route cap doesn't always spare the same rooms.
        List<int> order = Enumerable.Range(0, layout.Rooms.Count).ToList();

        for (int k = order.Count - 1; k > 0; k--)
        {
            int j = rng.Next(k + 1);
            (order[k], order[j]) = (order[j], order[k]);
        }

        foreach (int i in order)
        {
            if (i == layout.TeeRoom || i == layout.GreenRoom || rng.NextDouble() >= settings.encounterChance || i == setPieceRoom
                || (quietRooms != null && quietRooms.Contains(i)))
            {
                continue;
            }

            bool onRoute = layout.RouteRooms.Contains(i);
            if (onRoute && routeEncounters >= maxRouteEncounters)
            {
                continue;
            }

            int waveCount = Mathf.Max(1, rng.Next(settings.minWaves, Mathf.Max(settings.minWaves, settings.maxWaves) + 1));
            GameObject[][] waves = new GameObject[waveCount][];
            EliteTrait[][] elites = new EliteTrait[waveCount][];
            EnemyTeam[] teams = new EnemyTeam[waveCount];
            int total = 0;
            int eliteCount = 0;
            for (int w = 0; w < waveCount; w++)
            {
                int max = Mathf.Max(settings.minEnemiesPerRoom, settings.maxEnemiesPerRoom);
                waves[w] = RollWave(Mathf.Max(1, rng.Next(settings.minEnemiesPerRoom, max + 1)), settings, rng, onRoute, bias);
                AddTeam(ref waves[w], out teams[w], settings, teamRng, onRoute, bias);
                elites[w] = RollElites(waves[w], settings, eliteRng, ref eliteCount);
                total += waves[w].Length;
            }

            RewardKind reward = RewardKind.None;
            if (!onRoute)
            {
                reward = RoomRewards.Roll(rewardRng, bonusHole, !shackRolled);
                shackRolled |= reward == RewardKind.CaddieShack;
            }

            fights.Add(new EncounterPlan
            {
                Room = i,
                OnRoute = onRoute,
                Waves = waves,
                Elites = elites,
                Teams = teams,
                Total = total,
                EliteCount = eliteCount,
                Reward = reward,
            });

            if (onRoute)
            {
                // An elite has 2.5x HP: it costs about one more enemy's worth of shots.
                routeEnemies += total + eliteCount;
                routeEncounters++;
            }
        }

        layout.RouteEnemies = routeEnemies;
        layout.Par = settings.ParFor(layout.RouteRooms.Count, routeEnemies);
        return fights;
    }

    /// <summary>
    /// With teamChance, swaps a random wave for one that opens with a team of the course's, filled up at random to the
    /// same number of enemies (so par doesn't change). <paramref name="team"/> is null if the wave stays as it was.
    /// </summary>
    private void AddTeam(ref GameObject[] wave, out EnemyTeam team, LevelSettings settings, System.Random rng, bool onRoute, EnemyKind bias)
    {
        team = null;
        if (rng.NextDouble() >= teamChance)
        {
            return;
        }

        int count = wave.Length;
        List<EnemyTeam> open = course.teams.Where(t => t.fromHole <= CurrentHole && t.enemies.Length <= count && (onRoute || !t.routeOnly)).ToList();
        if (open.Count == 0)
        {
            return;
        }

        EnemyTeam pick = open[rng.Next(open.Count)];
        GameObject[] teamWave = RollWave(count, settings, rng, onRoute, bias, pick);
        if (teamWave.Length == count) // early on, the few kinds there are can run out first
        {
            wave = teamWave;
            team = pick;
        }
    }

    /// <summary>
    /// The enemies of one wave: <paramref name="team"/> first, if there is one, then a mix of the kinds the band allows, at most MaxPerKind of each and
    /// one Umbrella Caddie or Curling Sweeper (they help the others, so they never come alone), one Rake Knight, one Magpie, one Robo-Mower, one Yeti and, on the route, one Marshal. Geese take two places side
    /// by side. The wave ends up shorter than <paramref name="count"/> if every kind is used up.
    /// </summary>
    private GameObject[] RollWave(int count, LevelSettings settings, System.Random rng, bool onRoute, EnemyKind bias, EnemyTeam team = null)
    {
        List<GameObject> kinds = new List<GameObject>();
        foreach (EnemyKind kind in WaveKinds)
        {
            AddKind(kinds, settings, kind, course.Prefab(kind));
        }

        // A hole card's favourite enemy (Rabbit Run: gophers): half the picks are that kind (or one of them).
        List<GameObject> biased = new List<GameObject>();
        foreach (EnemyKind kind in WaveKinds)
        {
            if ((bias & kind) != 0 && kind != EnemyKind.UmbrellaCaddie)
            {
                AddKind(biased, settings, kind, course.Prefab(kind));
            }
        }

        List<GameObject> wave = team != null ? team.enemies.Select(course.Prefab).ToList() : new List<GameObject>();
        while (wave.Count < count)
        {
            List<GameObject> open = kinds.FindAll(kind =>
            {
                int have = wave.FindAll(enemy => enemy == kind).Count;
                if (kind == umbrellaCaddiePrefab || kind == sweeperPrefab)
                {
                    return have == 0 && count > 1;
                }

                if (kind == marshalPrefab)
                {
                    return have == 0 && onRoute;
                }

                if (kind == rakeKnightPrefab || kind == magpiePrefab || kind == roboMowerPrefab || kind == yetiPrefab)
                {
                    return have == 0;
                }

                return kind == goosePrefab ? have == 0 && wave.Count + 2 <= count : have < MaxPerKind;
            });
            if (open.Count == 0)
            {
                break;
            }

            List<GameObject> favoured = open.FindAll(biased.Contains);
            List<GameObject> from = favoured.Count > 0 && rng.Next(2) == 0 ? favoured : open;
            GameObject pick = from[rng.Next(from.Count)];
            wave.Add(pick);
            if (pick == goosePrefab)
            {
                wave.Add(pick); // its mate
            }
        }

        return wave.ToArray();
    }

    /// <summary>
    /// Which enemies of a wave are elites: with the band's eliteChance the wave gets one (up to
    /// maxElitesPerWave, each rolled again), on a random enemy that can take a trait, with a random
    /// trait that suits it (EliteEnemy.Allows).
    /// </summary>
    private EliteTrait[] RollElites(GameObject[] wave, LevelSettings settings, System.Random rng, ref int count)
    {
        EliteTrait[] traits = new EliteTrait[wave.Length];
        float chance = settings.eliteChance + course.eliteChance; // the course's bonus on top of the band
        if (chance <= 0f || settings.maxElitesPerWave <= 0)
        {
            return traits;
        }

        for (int made = 0; made < settings.maxElitesPerWave && rng.NextDouble() < chance; made++)
        {
            List<int> candidates = Enumerable.Range(0, wave.Length)
                .Where(i => traits[i] == EliteTrait.None && EliteEnemy.Allows(wave[i], EliteTrait.Volatile)).ToList();

            if (candidates.Count == 0)
            {
                break;
            }

            int pick = candidates[rng.Next(candidates.Count)];
            List<EliteTrait> allowed = ((EliteTrait[])System.Enum.GetValues(typeof(EliteTrait)))
                .Where(trait => EliteEnemy.Allows(wave[pick], trait)).ToList();

            traits[pick] = allowed[rng.Next(allowed.Count)];
            count++;
        }

        return traits;
    }

    private static void AddKind(List<GameObject> kinds, LevelSettings settings, EnemyKind kind, GameObject prefab)
    {
        if ((settings.enemies & kind) != 0 && prefab != null)
        {
            kinds.Add(prefab);
        }
    }

    /// <summary>A RoomController per planned fight, with a rake gate on each of its doorways.</summary>
    private void BuildEncounters(LevelLayout layout, List<EncounterPlan> fights, System.Random rng)
    {
        foreach (EncounterPlan fight in fights)
        {
            RectInt room = layout.Rooms[fight.Room];
            GameObject roomGo = new GameObject($"Room {fight.Room} ({(fight.OnRoute ? "route" : "side")}, {fight.Total} enemies)");
            roomGo.transform.SetParent(holeRoot, false);
            RoomController controller = roomGo.AddComponent<RoomController>();
            controller.Setup(fight.Room, room, fight.OnRoute, fight.Waves, BuildGates(layout, room, roomGo.transform),
                             ball, spawnFrames, holeRoot, rng.Next(), Obstacles, EnemyHealthMultiplierFor(CurrentHole),
                             fight.Elites, fight.Reward, fight.Teams);
            if (!fight.OnRoute)
            {
                controller.SidePar = Mathf.RoundToInt(SettingsFor(CurrentHole).parPerEnemy * (fight.Total + fight.EliteCount));
            }

            if (fight.Reward != RewardKind.None)
            {
                BuildRewardSigns(layout, room, fight.Reward, roomGo.transform);
            }

            encounters.Add(controller);
        }
    }

    /// <summary>
    /// A sign on the wall beside each of the room's doorways, showing its reward. A doorway is a run
    /// of fairway cells touching the room from outside; the sign stands on the wall cell at one end
    /// of the run (the upper end for doorways in the side walls, so the board doesn't hang over it).
    /// </summary>
    private void BuildRewardSigns(LevelLayout layout, RectInt room, RewardKind reward, Transform parent)
    {
        foreach (int y in new[] { room.yMin - 1, room.yMax })
        {
            foreach (Vector2Int run in DoorRuns(layout, room.xMin, room.xMax, x => new Vector2Int(x, y)))
            {
                PlaceSign(layout, parent, reward, new Vector2Int(run.x - 1, y), new Vector2Int(run.y + 1, y));
            }
        }

        foreach (int x in new[] { room.xMin - 1, room.xMax })
        {
            foreach (Vector2Int run in DoorRuns(layout, room.yMin, room.yMax, y => new Vector2Int(x, y)))
            {
                PlaceSign(layout, parent, reward, new Vector2Int(x, run.y + 1), new Vector2Int(x, run.x - 1));
            }
        }
    }

    /// <summary>Runs (first, last) of fairway cells along one side of a room, from <paramref name="from"/> up to <paramref name="to"/>.</summary>
    private static List<Vector2Int> DoorRuns(LevelLayout layout, int from, int to, System.Func<int, Vector2Int> cellAt)
    {
        List<Vector2Int> runs = new List<Vector2Int>();
        int start = int.MinValue;
        for (int i = from; i <= to; i++)
        {
            Vector2Int cell = cellAt(i);
            bool floor = i < to && layout.IsFloor(cell.x, cell.y);
            if (floor && start == int.MinValue)
            {
                start = i;
            }
            else if (!floor && start != int.MinValue)
            {
                runs.Add(new Vector2Int(start, i - 1));
                start = int.MinValue;
            }
        }

        return runs;
    }

    private static void PlaceSign(LevelLayout layout, Transform parent, RewardKind reward, Vector2Int first, Vector2Int second)
    {
        foreach (Vector2Int cell in new[] { first, second })
        {
            if (!layout.IsFloor(cell.x, cell.y) && cell.x >= 0 && cell.y >= 0 && cell.x < layout.Width && cell.y < layout.Height)
            {
                RewardSign.Create(parent, LevelLayout.CellCenter(cell), reward);
                return;
            }
        }
    }

    // ------------------------------------------------------------------ boss arena

    /// <summary>The arena map's sand and ice ('s' and 'i' cells), placed in the arena room.</summary>
    private void AddArenaGround(RectInt arena, ArenaMap map)
    {
        Obstacles.Sand.UnionWith(map.Sand.Select(cell => arena.min + cell));
        Obstacles.Ice.UnionWith(map.Ice.Select(cell => arena.min + cell));
    }

    /// <summary>
    /// Gates on the arena's door and the BossRoom that runs the fight (it hides the cup). A two-boss fight
    /// gives each of its bosses the same arena, the map's spot for it, and a share of the experience.
    /// </summary>
    private void BuildBossRoom(LevelLayout layout, BossHole boss, List<BossKind> kinds, ArenaMap map)
    {
        RectInt arena = layout.Rooms[layout.GreenRoom];
        GameObject roomGo = new GameObject($"Boss Arena ({string.Join(" + ", kinds)}{(boss.hard ? ", hard" : "")})");
        roomGo.transform.SetParent(holeRoot, false);
        List<ArenaPillar> pillars = ArenaPillar.BuildAll(map, arena, holeRoot);
        map.Blocks.ForEach(cell => StandIceBlock(arena.min + cell));
        List<BossContext> contexts = new List<BossContext>();
        // A boss hole come round again (CourseDefinition.BossFor): its health grows as the enemies' does. The listed
        // health leaves out the endless part, so that counts from hole 19 even the first time round.
        float growth = EnemyHealthMultiplierFor(CurrentHole) / EnemyHealthMultiplierFor(boss.hole) * Endless(EndlessHealth, boss.hole);
        for (int i = 0; i < kinds.Count; i++)
        {
            contexts.Add(new BossContext
            {
                Kind = kinds[i],
                Arena = arena,
                Anchor = i < map.Anchors.Count ? (Vector2)arena.position + map.Anchors[i] : arena.center,
                Map = map,
                PropRoot = holeRoot,
                TeePrefab = teePrefab,
                GopherPrefab = gopherPrefab,
                SpawnFrames = spawnFrames,
                TeeHealthMultiplier = EnemyHealthMultiplierFor(CurrentHole),
                Obstacles = Obstacles,
                Hard = boss.hard,
                Finale = kinds.Count > 1,
                Health = boss.health * bossHealthScale * growth,
                BossHealthScale = bossHealthScale,
                Experience = boss.experience / kinds.Count,
                Pillars = pillars,
            });
        }

        BossArena = roomGo.AddComponent<BossRoom>();
        BossArena.Setup(contexts, BuildGates(layout, arena, roomGo.transform), ball, CurrentCup, boss.gold);
    }

    /// <summary>A gate on every fairway tile touching the room from outside (its doorways).</summary>
    private List<RakeGate> BuildGates(LevelLayout layout, RectInt room, Transform parent)
    {
        List<RakeGate> gates = new List<RakeGate>();

        for (int x = room.xMin; x < room.xMax; x++)
        {
            if (layout.IsFloor(x, room.yMin - 1))
            {
                gates.Add(RakeGate.Create(parent, new Vector2(x + 0.5f, room.yMin - 0.5f), false, rakeGateFrames));
            }

            if (layout.IsFloor(x, room.yMax))
            {
                gates.Add(RakeGate.Create(parent, new Vector2(x + 0.5f, room.yMax + 0.5f), false, rakeGateFrames));
            }
        }

        for (int y = room.yMin; y < room.yMax; y++)
        {
            if (layout.IsFloor(room.xMin - 1, y))
            {
                gates.Add(RakeGate.Create(parent, new Vector2(room.xMin - 0.5f, y + 0.5f), true, rakeGateFrames));
            }

            if (layout.IsFloor(room.xMax, y))
            {
                gates.Add(RakeGate.Create(parent, new Vector2(room.xMax + 0.5f, y + 0.5f), true, rakeGateFrames));
            }
        }

        return gates;
    }

    private void UpdateCameraBounds(LevelLayout layout)
    {
        cameraBounds.pathCount = 1;
        cameraBounds.SetPath(0, new[]
        {
            new Vector2(0f, 0f),
            new Vector2(layout.Width, 0f),
            new Vector2(layout.Width, layout.Height),
            new Vector2(0f, layout.Height),
        });

        if (CameraRig.Instance != null)
        {
            CameraRig.Instance.SetBounds(cameraBounds);
        }
    }
}
