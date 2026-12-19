using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>
/// Turns a BSP LevelLayout into a playable hole:
///  - builds its own Grid + tilemaps (fairway, walls with collider, rail corner trim)
///  - paints mown fairway stripes, rough edges, the tee box and the putting green
///  - auto-tiles the white mini-golf rails on every wall touching the fairway
///  - places the cup + flag
///  - turns some rooms into locked encounters (RoomController + a RakeGate on every doorway)
///    and raises par for the enemies on the route; rolls elites per wave (the band's eliteChance)
///    and a reward for every side room, shown on signs by its doorways (Phase 7b)
///  - places golf obstacles around them (ObstaclePlanner): sand, water and slopes are painted,
///    with invisible trigger tilemaps carrying their SurfaceZone; trees, bushes, bumpers,
///    windmills, sprinklers and mowers are spawned as objects
///  - on boss holes (9 and 18) the green is the Golf Cart's arena (BossRoom): a big hand-built room
///    with a sand bunker in each corner, the cup hidden until the cart is wrecked
///  - hands the map bounds to the camera
/// It also paints hand-made layouts (BuildHandMade), such as the clubhouse menu level.
/// If the scene has no CourseGenerator, one is loaded from Resources/CourseGenerator at startup and
/// the hand-made test level in the scene is switched off (the scene file itself is not modified).
/// </summary>
public class CourseGenerator : MonoBehaviour
{
    [Header("Fairway Tiles")]
    [SerializeField] private Sprite fairwayLight;
    [SerializeField] private Sprite fairwayDark;
    [SerializeField] private Sprite rough;
    [SerializeField] private Sprite puttingGreen;
    [SerializeField] private Sprite teeBox;
    [Tooltip("Width of the mown stripes, in tiles.")]
    [SerializeField] private int stripeWidth = 2;
    [SerializeField] private float greenRadius = 3.5f;

    [Header("Wall Tiles")]
    [Tooltip("16 sprites indexed by fairway neighbours: N=1, E=2, S=4, W=8.")]
    [SerializeField] private Sprite[] wallEdges = new Sprite[16];
    [Tooltip("16 overlays for diagonal-only fairway neighbours: NE=1, SE=2, SW=4, NW=8.")]
    [SerializeField] private Sprite[] wallCorners = new Sprite[16];
    [Tooltip("Extra out-of-bounds tiles drawn around the map so the screen edge never shows the void.")]
    [SerializeField] private int outOfBoundsPadding = 10;

    [Header("Hole")]
    [SerializeField] private Sprite cupSprite;
    [SerializeField] private Sprite[] flagFrames;
    [SerializeField] private Sprite[] ballSinkFrames;

    [Header("Encounters")]
    [SerializeField] private GameObject teePrefab;
    [SerializeField] private GameObject windFlagPrefab;
    [SerializeField] private GameObject laserFlagPrefab;
    [SerializeField] private GameObject gopherPrefab;
    [SerializeField] private GameObject ballMachinePrefab;
    [SerializeField] private GameObject umbrellaCaddiePrefab;
    [Tooltip("Rake gate frames: closed, half, open.")]
    [SerializeField] private Sprite[] rakeGateFrames;
    [Tooltip("Puff shown where an enemy is about to appear.")]
    [SerializeField] private Sprite[] spawnFrames;

    [Header("Surfaces")]
    [SerializeField] private Sprite sand;
    [Tooltip("Water ripple frames (painted tiles, animated).")]
    [SerializeField] private Sprite[] waterFrames;
    [Tooltip("Arrow overlay frames, drawn pointing up (+y) and scrolling uphill-to-downhill.")]
    [SerializeField] private Sprite[] slopeArrowFrames;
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
    [SerializeField] private Sprite treeSprite;
    [SerializeField] private Sprite bushSprite;
    [Tooltip("Bumper frames: idle, hit, rebound.")]
    [SerializeField] private Sprite[] bumperFrames;
    [SerializeField] private Sprite windmillBase;
    [SerializeField] private Sprite windmillBlades;
    [Tooltip("Sprinkler head frames pointing right, down, left, up.")]
    [SerializeField] private Sprite[] sprinklerFrames;
    [SerializeField] private Sprite[] sprayFrames;
    [SerializeField] private Sprite[] mowerFrames;
    [Tooltip("Push along the sprinkler jet (units/s²).")]
    [SerializeField] private float sprinklerPush = 6f;
    [SerializeField] private float mowerDamage = 10f;

    [Header("Boss Holes")]
    [Tooltip("A boss every 3 holes. A pool of one boss is fixed (the Golf Cart on 9 and 18); a bigger pool deals " +
             "a boss that is built and not yet fought this run, else the hole is an ordinary one.")]
    [SerializeField] private BossHole[] bossHoles =
    {
        new BossHole { hole = 3, pool = new[] { BossKind.TeeRex, BossKind.GopherQueen, BossKind.Windsock },
                       health = 900f, extraPar = 8, gold = 8, experience = 100f },
        new BossHole { hole = 6, pool = AllEnemyBosses, health = 1300f, extraPar = 9, gold = 10, experience = 130f },
        new BossHole(),
        new BossHole { hole = 12, pool = AllEnemyBosses, health = 2000f, extraPar = 12, gold = 14, experience = 180f },
        new BossHole { hole = 15, pool = AllEnemyBosses, health = 2300f, extraPar = 14, gold = 16, experience = 200f },
        new BossHole { hole = 18, hard = true, health = 2600f, extraPar = 18, gold = 20, experience = 220f },
        // The finale: each boss at 60% of a lone hole-23 boss's 2800.
        new BossHole { hole = 23, pool = AllEnemyBosses, bosses = 2, health = 1680f, extraPar = 18, gold = 30, experience = 300f },
    };

    private static readonly BossKind[] AllEnemyBosses =
    {
        BossKind.TeeRex, BossKind.GopherQueen, BossKind.Windsock, BossKind.Lighthouse, BossKind.RangeMaster,
    };

    [Header("Difficulty Bands")]
    [SerializeField] private LevelSettings[] bands = { new LevelSettings() };
    [Tooltip("Enemy HP grows by this much every hole: 1 + this x (hole - 1), times the band's own multiplier " +
             "(0.07: x1.56 on hole 9, x2.2 on hole 18, about x2.5 on the bonus holes).")]
    [SerializeField] private float enemyHealthPerHole = 0.07f;
    [Tooltip("Every enemy's HP (and the tees and gophers bosses call in) is multiplied by this, on top of the band " +
             "and per-hole growth. 2 = double.")]
    [SerializeField] private float enemyHealthScale = 2f;
    [Tooltip("Every boss's HP (the BossHole health values) is multiplied by this. 2 = double.")]
    [SerializeField] private float bossHealthScale = 2f;
    [Tooltip("0 = random every run. Any other value makes every run identical (handy for debugging).")]
    [SerializeField] private int seed = 0;
    [Tooltip("First bonus hole: side rooms there roll better rewards.")]
    [SerializeField] private int bonusFromHole = 19;

    [Header("Scene")]
    [Tooltip("Switch off other tilemap grids, enemies and the old TeeSpawner when the generator starts.")]
    [SerializeField] private bool replaceSceneLevel = true;

    public LevelLayout Layout { get; private set; }
    public Cup CurrentCup { get; private set; }
    public int CurrentHole { get; private set; }
    public IReadOnlyList<RoomController> Encounters => encounters;
    /// <summary>This hole's boss arena, or null on an ordinary hole.</summary>
    public BossRoom BossArena { get; private set; }
    /// <summary>Where this hole's obstacles went (also tells rooms where enemies may not spawn).</summary>
    public ObstaclePlan Obstacles { get; private set; }

    private Grid grid;
    private Tilemap groundMap;
    private Tilemap wallMap;
    private Tilemap trimMap;
    private Tilemap slopeMap;
    private Tilemap roughZoneMap;
    private Tilemap sandZoneMap;
    private Tilemap waterZoneMap;
    private TileAnimator waterAnimator;
    private TileAnimator slopeAnimator;
    private Tile zoneTile;
    private TileBase[] waterTiles;
    private readonly Dictionary<Vector2Int, TileBase[]> slopeTiles = new Dictionary<Vector2Int, TileBase[]>();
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
        if (FindObjectOfType<CourseGenerator>() != null || FindObjectOfType<Ball>() == null)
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
        ball = FindObjectOfType<Ball>();
        ballVisuals = ball != null ? ball.GetComponent<BallVisuals>() : null;
        runSeed = seed != 0 ? seed : System.Environment.TickCount;

        if (replaceSceneLevel)
        {
            DisableSceneLevel();
        }

        BuildGrid();
    }

    // ------------------------------------------------------------------ public API

    /// <summary>Generate and build hole number <paramref name="holeNumber"/> (1-based).</summary>
    public LevelLayout Generate(int holeNumber)
    {
        CurrentHole = holeNumber;
        LevelSettings settings = SettingsFor(holeNumber);
        if (ball != null && ball.TryGetComponent(out HealthController ballHealth))
        {
            ballHealth.DifficultyMultiplier = settings.enemyDamageMultiplier;
        }

        if (ball != null && ball.TryGetComponent(out DamageInvin ballInvincibility))
        {
            ballInvincibility.Duration = settings.ballInvincibility;
        }

        EnemyDifficulty.Apply(settings);
        int holeSeed = unchecked(runSeed * 7919 + holeNumber * 104729);
        BossHole boss = BossFor(holeNumber);
        List<BossKind> bossKinds = new List<BossKind>();
        if (boss != null && !(boss.bosses > 1 ? PickFinale(boss, holeSeed, bossKinds) : PickBoss(boss, holeSeed, bossKinds)))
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

        // Decide everything first (fights, then obstacles around them), then build. Elites and
        // rewards use their own generators, so they don't shift the layout's own rolls.
        int routeCap = boss != null ? Mathf.Min(settings.maxRouteEncounters, boss.maxRouteEncounters) : settings.maxRouteEncounters;
        List<EncounterPlan> fights = RollEncounters(Layout, settings, rng, routeCap,
                                                    new System.Random(holeSeed ^ 0x1b873593), new System.Random(holeSeed ^ 0x68e31da4));
        HashSet<int> fightRooms = new HashSet<int>();
        foreach (EncounterPlan fight in fights)
        {
            fightRooms.Add(fight.Room);
        }

        Obstacles = ObstaclePlanner.Plan(Layout, settings, fightRooms, rng);
        if (boss != null)
        {
            Layout.Par += boss.extraPar;
            AddArenaSand(Layout.Rooms[Layout.GreenRoom], arenaMap);
            foreach (BossKind kind in bossKinds)
            {
                RunState.RecordBossDealt(kind);
            }
        }

        Paint(Layout);
        SpawnHoleObjects(Layout, fights, rng);
        if (boss != null)
        {
            BuildBossRoom(Layout, boss, bossKinds, arenaMap);
        }
        UpdateCameraBounds(Layout);
        return Layout;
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
            foreach (Vector2Int cell in sandCells)
            {
                Obstacles.Sand.Add(cell);
            }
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
        SpawnDecor("Bush", bushSprite, centre, Vector2.zero, 0.36f, 0);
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
    /// one of the pool's bosses that are built and haven't been dealt yet this run (none: false).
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
            return false;
        }

        kinds.Add(open[new System.Random(holeSeed ^ 0x2c1b3c6d).Next(open.Count)]);
        return true;
    }

    /// <summary>
    /// The finale's pair: a boss from the pool not met this run (holes 3-15 deal four of the five,
    /// so there's normally exactly one), then a rematch with one that was. Short of either, it
    /// fills up from the rest of the pool.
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
    private static List<BossKind> PoolBosses(BossHole boss, bool met)
    {
        List<BossKind> list = new List<BossKind>();
        foreach (BossKind candidate in boss.pool)
        {
            if (BossCatalog.IsBuilt(candidate) && RunState.BossDealt(candidate) == met && !list.Contains(candidate))
            {
                list.Add(candidate);
            }
        }

        return list;
    }

    /// <summary>The boss fight on hole <paramref name="holeNumber"/>, or null.</summary>
    public BossHole BossFor(int holeNumber)
    {
        if (bossHoles != null)
        {
            foreach (BossHole boss in bossHoles)
            {
                if (boss != null && boss.hole == holeNumber)
                {
                    return boss;
                }
            }
        }

        return null;
    }

    public LevelSettings SettingsFor(int holeNumber)
    {
        LevelSettings chosen = bands[0];
        foreach (LevelSettings band in bands)
        {
            if (band.fromHole <= holeNumber)
            {
                chosen = band;
            }
        }

        return chosen;
    }

    /// <summary>What every enemy's HP is multiplied by on hole <paramref name="holeNumber"/>.</summary>
    public float EnemyHealthMultiplierFor(int holeNumber)
    {
        return enemyHealthScale * SettingsFor(holeNumber).enemyHealthMultiplier *
               (1f + enemyHealthPerHole * Mathf.Max(0, holeNumber - 1));
    }

    // ------------------------------------------------------------------ scene setup

    private void DisableSceneLevel()
    {
        foreach (Grid other in FindObjectsOfType<Grid>())
        {
            other.gameObject.SetActive(false);
        }

        foreach (TeeSpawner spawner in FindObjectsOfType<TeeSpawner>())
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

        waterAnimator = groundMap.gameObject.AddComponent<TileAnimator>();
        waterAnimator.Setup(groundMap, 4f);
        slopeAnimator = slopeMap.gameObject.AddComponent<TileAnimator>();
        slopeAnimator.Setup(slopeMap, 8f);

        // Invisible trigger tilemaps the ball reads its surface from (see SurfaceZone).
        zoneTile = ScriptableObject.CreateInstance<Tile>();
        zoneTile.sprite = sand != null ? sand : rough;
        zoneTile.colliderType = Tile.ColliderType.Grid;
        roughZoneMap = CreateZoneMap("Rough Zone", SurfaceZone.SurfaceKind.Rough, roughDrag, 1f, null, null);
        sandZoneMap = CreateZoneMap("Sand Zone", SurfaceZone.SurfaceKind.Sand, sandDrag, sandShotPower, sandPuffFrames, null);
        waterZoneMap = CreateZoneMap("Water Zone", SurfaceZone.SurfaceKind.Water, 1f, 1f, null, splashFrames);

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
                    if (obstacles.Water.Contains(c) && water != null)
                    {
                        tile = water;
                        waterCells.Add(cell);
                    }
                    else if (obstacles.Sand.Contains(c) && sand != null)
                    {
                        tile = GroundTile(sand);
                        sandCells.Add(cell);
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
        if (waterCells.Count > 0)
        {
            waterAnimator.Add(waterTiles);
        }

        PaintSlopes(obstacles);
    }

    private void FillZone(Tilemap map, List<Vector3Int> cells)
    {
        TileBase[] tiles = new TileBase[cells.Count];
        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i] = zoneTile;
        }

        map.SetTiles(cells.ToArray(), tiles);
    }

    private TileBase[] WaterTiles()
    {
        if (waterTiles == null && waterFrames != null && waterFrames.Length > 0)
        {
            waterTiles = new TileBase[waterFrames.Length];
            for (int i = 0; i < waterFrames.Length; i++)
            {
                waterTiles[i] = GroundTile(waterFrames[i]);
            }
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
        roughZoneMap.ClearAllTiles();
        sandZoneMap.ClearAllTiles();
        waterZoneMap.ClearAllTiles();
        waterAnimator.Clear();
        slopeAnimator.Clear();
        encounters.Clear();
        handMadeGreens.Clear();

        for (int i = holeRoot.childCount - 1; i >= 0; i--)
        {
            Destroy(holeRoot.GetChild(i).gameObject);
        }

        CurrentCup = null;
        BossArena = null;
    }

    private void SpawnHoleObjects(LevelLayout layout, List<EncounterPlan> fights, System.Random rng)
    {
        CurrentCup = SpawnFlag(LevelLayout.CellCenter(layout.CupCell));
        SpawnObstacles(rng);
        BuildEncounters(layout, fights, rng);
    }

    // ------------------------------------------------------------------ obstacles

    /// <summary>The solid and moving obstacles (sand, water and slopes are painted in Paint).</summary>
    private void SpawnObstacles(System.Random rng)
    {
        if (Obstacles == null)
        {
            return;
        }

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
                    SpawnDecor("Bush", bushSprite, centre, Vector2.zero, 0.36f, 0);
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
            }
        }
    }

    /// <summary>A solid piece of scenery with a round collider (its centre is <paramref name="centre"/>).</summary>
    private void SpawnDecor(string name, Sprite sprite, Vector2 centre, Vector2 colliderOffset, float radius, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(holeRoot, false);
        // The sprite's pivot can sit below the canopy (tree): line the canopy up with the footprint.
        go.transform.position = centre - colliderOffset;
        ObstacleUtil.MakeSolid(go);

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
        public int Total;
        public int EliteCount;
        public RewardKind Reward;
    }

    /// <summary>
    /// Rolls which rooms lock with enemies inside (never the tee or green room) and adds par for
    /// the fights the shortest route can't avoid. Built later by BuildEncounters, once the
    /// obstacles are planned around them.
    /// </summary>
    private List<EncounterPlan> RollEncounters(LevelLayout layout, LevelSettings settings, System.Random rng, int maxRouteEncounters,
                                               System.Random eliteRng, System.Random rewardRng)
    {
        bool bonusHole = CurrentHole >= bonusFromHole;
        bool shackRolled = false;
        List<EncounterPlan> fights = new List<EncounterPlan>();
        if (teePrefab == null)
        {
            return fights;
        }

        int routeEnemies = 0;
        int routeEncounters = 0;

        // Visit rooms in a shuffled order so the route cap doesn't always spare the same rooms.
        List<int> order = new List<int>();
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            order.Add(i);
        }

        for (int k = order.Count - 1; k > 0; k--)
        {
            int j = rng.Next(k + 1);
            (order[k], order[j]) = (order[j], order[k]);
        }

        foreach (int i in order)
        {
            if (i == layout.TeeRoom || i == layout.GreenRoom || rng.NextDouble() >= settings.encounterChance)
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
            int total = 0;
            int eliteCount = 0;
            for (int w = 0; w < waveCount; w++)
            {
                int max = Mathf.Max(settings.minEnemiesPerRoom, settings.maxEnemiesPerRoom);
                waves[w] = RollWave(Mathf.Max(1, rng.Next(settings.minEnemiesPerRoom, max + 1)), settings, rng);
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
                Room = i, OnRoute = onRoute, Waves = waves, Elites = elites, Total = total, EliteCount = eliteCount, Reward = reward,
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
    /// The enemies of one wave: each is a special with the band's specialChance (up to
    /// maxSpecialsPerWave, picked evenly from the special kinds the band allows), otherwise a tee.
    /// A wave has at most one Umbrella Caddie, and never only caddies (it shelters others).
    /// </summary>
    private GameObject[] RollWave(int count, LevelSettings settings, System.Random rng)
    {
        List<GameObject> specialKinds = new List<GameObject>();
        AddKind(specialKinds, settings, EnemyKind.WindFlag, windFlagPrefab);
        AddKind(specialKinds, settings, EnemyKind.LaserFlag, laserFlagPrefab);
        AddKind(specialKinds, settings, EnemyKind.Gopher, gopherPrefab);
        AddKind(specialKinds, settings, EnemyKind.BallMachine, ballMachinePrefab);
        AddKind(specialKinds, settings, EnemyKind.UmbrellaCaddie, umbrellaCaddiePrefab);

        bool tees = (settings.enemies & EnemyKind.Tee) != 0 || specialKinds.Count == 0;
        GameObject[] wave = new GameObject[count];
        int specials = 0;
        bool hasCaddie = false;
        for (int i = 0; i < count; i++)
        {
            bool special = specialKinds.Count > 0 && specials < settings.maxSpecialsPerWave
                           && (!tees || rng.NextDouble() < settings.specialChance);
            GameObject pick = special ? specialKinds[rng.Next(specialKinds.Count)] : null;
            if (pick != null && pick == umbrellaCaddiePrefab && (hasCaddie || count < 2))
            {
                pick = specialKinds.Count > 1 ? specialKinds[(specialKinds.IndexOf(pick) + 1) % specialKinds.Count] : null;
                special = pick != null;
            }

            if (special)
            {
                wave[i] = pick;
                hasCaddie |= pick == umbrellaCaddiePrefab;
                specials++;
            }
            else
            {
                wave[i] = teePrefab;
            }
        }

        return wave;
    }

    /// <summary>
    /// Which enemies of a wave are elites: with the band's eliteChance the wave gets one (up to
    /// maxElitesPerWave, each rolled again), on a random enemy that can take a trait, with a random
    /// trait that suits it (EliteEnemy.Allows).
    /// </summary>
    private static EliteTrait[] RollElites(GameObject[] wave, LevelSettings settings, System.Random rng, ref int count)
    {
        EliteTrait[] traits = new EliteTrait[wave.Length];
        if (settings.eliteChance <= 0f || settings.maxElitesPerWave <= 0)
        {
            return traits;
        }

        for (int made = 0; made < settings.maxElitesPerWave && rng.NextDouble() < settings.eliteChance; made++)
        {
            List<int> candidates = new List<int>();
            for (int i = 0; i < wave.Length; i++)
            {
                if (traits[i] == EliteTrait.None && EliteEnemy.Allows(wave[i], EliteTrait.Shielded))
                {
                    candidates.Add(i);
                }
            }

            if (candidates.Count == 0)
            {
                break;
            }

            int pick = candidates[rng.Next(candidates.Count)];
            List<EliteTrait> allowed = new List<EliteTrait>();
            foreach (EliteTrait trait in (EliteTrait[])System.Enum.GetValues(typeof(EliteTrait)))
            {
                if (EliteEnemy.Allows(wave[pick], trait))
                {
                    allowed.Add(trait);
                }
            }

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
                             fight.Elites, fight.Reward);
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

    /// <summary>The arena map's sand ('s' cells), placed in the arena room.</summary>
    private void AddArenaSand(RectInt arena, ArenaMap map)
    {
        foreach (Vector2Int cell in map.Sand)
        {
            Obstacles.Sand.Add(new Vector2Int(arena.xMin + cell.x, arena.yMin + cell.y));
        }
    }

    /// <summary>
    /// Gates on the arena's door and the BossRoom that runs the fight (it hides the cup). The finale
    /// gives each of its bosses the same arena, the map's spot for it, and a share of the experience.
    /// </summary>
    private void BuildBossRoom(LevelLayout layout, BossHole boss, List<BossKind> kinds, ArenaMap map)
    {
        RectInt arena = layout.Rooms[layout.GreenRoom];
        GameObject roomGo = new GameObject($"Boss Arena ({string.Join(" + ", kinds)}{(boss.hard ? ", hard" : "")})");
        roomGo.transform.SetParent(holeRoot, false);
        List<ArenaPillar> pillars = ArenaPillar.BuildAll(map, arena, holeRoot);
        List<BossContext> contexts = new List<BossContext>();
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
                Health = boss.health * bossHealthScale,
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
