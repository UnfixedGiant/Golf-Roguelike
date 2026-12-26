using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// One combat room of a hole (created by CourseGenerator for every room that has an encounter).
///   Waiting  -> the ball rolls into the room: rake gates rise on every doorway (LOCKED IN!)
///   Fighting -> enemies spawn in waves (a dust puff marks each spot first); the next wave comes
///               when the current one is dead
///   Cleared  -> gates sink back into the turf and the room pays out (see HoleManager)
/// Strokes keep counting while locked in, which is why encounter rooms on the route raise par.
/// Some waves open with a team (EnemyTeam): it arrives together, in formation.
/// Some enemies spawn as elites (EliteEnemy, rolled by CourseGenerator per wave), and a side room
/// can carry a reward (signs by its doorways; HoleManager puts it in the room once it's cleared).
/// </summary>
public class RoomController : MonoBehaviour
{
    public enum RoomState { Waiting, Fighting, Cleared }

    public static event Action<RoomController> OnRoomLocked;
    /// <summary>Raised when each wave starts spawning (wave number is 1-based).</summary>
    public static event Action<RoomController, int> OnWaveStarted;
    /// <summary>Raised when the last enemy of the last wave is dead and the gates open.</summary>
    public static event Action<RoomController> OnRoomCleared;
    /// <summary>Raised when an elite appears (HoleManager calls it out).</summary>
    public static event Action<RoomController, EliteEnemy> OnEliteSpawned;

    [Header("Spawning")]
    [Tooltip("How long the dust puff shows before the enemy appears.")]
    [SerializeField] private float spawnTelegraph = 0.45f;
    [Tooltip("Pause between the room locking and the first wave.")]
    [SerializeField] private float firstWaveDelay = 0.3f;
    [Tooltip("Pause between one wave dying and the next spawning.")]
    [SerializeField] private float waveGap = 0.6f;
    [Tooltip("Enemies never spawn closer than this to the ball (relaxed if the room is too small).")]
    [SerializeField] private float minDistanceFromBall = 3f;
    [Tooltip("Pause between the groups a wave arrives in.")]
    [SerializeField] private float groupGap = 1.5f;
    [Tooltip("An ambusher's telegraph (from hole 4): its puff keeps going this long before it appears.")]
    [SerializeField] private float ambushTelegraph = 1f;
    [Tooltip("An ambusher lands this many tiles (min, max) from where the ball will stop.")]
    [SerializeField] private Vector2 ambushDistance = new Vector2(3f, 4f);

    private const float AmbushPuffInterval = 0.3f;
    [SerializeField] private float lockShake = 0.2f;

    public int Index { get; private set; }
    public RectInt Rect { get; private set; }
    /// <summary>On the shortest route from tee to cup. Side rooms are optional and pay extra.</summary>
    public bool OnRoute { get; private set; }
    public RoomState State { get; private set; } = RoomState.Waiting;
    public int WaveCount => waves != null ? waves.Length : 0;
    public int TotalEnemies { get; private set; }
    /// <summary>What clearing it pays beyond the usual (side rooms only).</summary>
    public RewardKind Reward { get; private set; }

    /// <summary>The side room's reward has been picked up (the minimap stops showing it).</summary>
    public bool RewardCollected { get; set; }

    /// <summary>Par added when this room locks (side rooms only: the hole's par already counts the route's fights).</summary>
    public int SidePar { get; set; }

    /// <summary>Slow-play strokes marshals have called in this room (at most Marshal.MaxPenalties).</summary>
    public int SlowPlays { get; set; }

    /// <summary>One enemy to spawn: its prefab and its elite trait (None for most).</summary>
    private struct SpawnEntry
    {
        public GameObject Prefab;
        public EliteTrait Trait;
    }

    /// <summary>The prefab of every enemy in every wave (tees and flags).</summary>
    private GameObject[][] waves;
    private EliteTrait[][] elites;
    /// <summary>Each wave's team or null. A team's enemies are the first ones of its wave.</summary>
    private EnemyTeam[] teams;
    private List<RakeGate> gates;
    private Ball ball;
    private Sprite[] spawnFrames;
    private Transform enemyParent;
    private System.Random rng;
    private ObstaclePlan obstacles;
    private float healthMultiplier = 1f;

    private readonly List<HealthController> alive = new List<HealthController>();
    private AngryGoose unpairedGoose; // spawned, waiting for its mate
    private int waveIndex = -1;
    private bool spawning;

    public void Setup(int index, RectInt rect, bool onRoute, GameObject[][] waveEnemies,
                      List<RakeGate> doorGates, Ball player, Sprite[] spawnFx, Transform enemies, int seed,
                      ObstaclePlan obstaclePlan = null, float enemyHealthMultiplier = 1f,
                      EliteTrait[][] waveElites = null, RewardKind reward = RewardKind.None,
                      EnemyTeam[] waveTeams = null)
    {
        teams = waveTeams;
        healthMultiplier = enemyHealthMultiplier;
        elites = waveElites;
        Reward = reward;
        Index = index;
        Rect = rect;
        OnRoute = onRoute;
        waves = waveEnemies;
        gates = doorGates;
        ball = player;
        spawnFrames = spawnFx;
        enemyParent = enemies;
        rng = new System.Random(seed);
        obstacles = obstaclePlan;

        TotalEnemies = waves.Sum(wave => wave.Length);
    }

    private void Update()
    {
        switch (State)
        {
            case RoomState.Waiting:
                if (ball != null && !ball.IsFrozen && IsWellInside(Rect, ball.transform.position))
                {
                    Lock();
                }

                break;

            case RoomState.Fighting:
                if (spawning)
                {
                    break;
                }

                alive.RemoveAll(Gone);
                if (alive.Count > 0)
                {
                    break;
                }

                if (waveIndex + 1 < waves.Length)
                {
                    StartCoroutine(SpawnWave(waveIndex + 1, waveGap));
                }
                else
                {
                    Clear();
                }

                break;
        }
    }

    /// <summary>
    /// The ball has to be a full tile inside the room (not on the doorway or the room's edge row),
    /// so a gate can never close on top of it.
    /// </summary>
    public static bool IsWellInside(RectInt room, Vector2 p)
    {
        return p.x > room.xMin + 1f && p.x < room.xMax - 1f
            && p.y > room.yMin + 1f && p.y < room.yMax - 1f;
    }

    private static readonly System.Predicate<HealthController> Gone = IsGone; // kept, so checking every frame doesn't allocate

    private static bool IsGone(HealthController enemy)
    {
        return enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy;
    }

    private void Lock()
    {
        State = RoomState.Fighting;

        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(true);
        }

        GameFeel.Shake(lockShake);
        OnRoomLocked?.Invoke(this);
        StartCoroutine(SpawnWave(0, firstWaveDelay));
    }

    private void Clear()
    {
        State = RoomState.Cleared;

        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(false);
        }

        OnRoomCleared?.Invoke(this);
    }

    /// <summary>
    /// A wave arrives in groups (2 for 3-4 enemies, 3 for 5+), <see cref="groupGap"/> apart, so one
    /// blessing tick can't wipe out the whole wave at once. A team comes first, all together. The wave only counts as cleared once
    /// every group has spawned and died (Update skips the check while spawning).
    /// </summary>
    private IEnumerator SpawnWave(int index, float delay)
    {
        spawning = true;
        waveIndex = index;

        yield return new WaitForSeconds(delay);

        OnWaveStarted?.Invoke(this, index + 1);
        List<SpawnEntry> entries = new List<SpawnEntry>();
        for (int i = 0; i < waves[index].Length; i++)
        {
            EliteTrait trait = elites != null && index < elites.Length && elites[index] != null && i < elites[index].Length
                ? elites[index][i] : EliteTrait.None;
            entries.Add(new SpawnEntry { Prefab = waves[index][i], Trait = trait });
        }

        int teamSize = teams?[index]?.enemies.Length ?? 0;
        List<List<SpawnEntry>> groups = SplitIntoGroups(entries.GetRange(teamSize, entries.Count - teamSize));
        groups.Insert(0, entries.GetRange(0, teamSize));
        groups.RemoveAll(group => group.Count == 0);
        for (int g = 0; g < groups.Count; g++)
        {
            if (g > 0)
            {
                yield return new WaitForSeconds(groupGap);
            }

            yield return SpawnGroup(groups[g], g == 0 && teamSize > 0);
        }

        spawning = false;
    }

    private static List<List<SpawnEntry>> SplitIntoGroups(List<SpawnEntry> prefabs)
    {
        int count = prefabs.Count(entry => entry.Prefab != null);

        int groupCount = count >= 5 ? 3 : count >= 3 ? 2 : 1;
        List<List<SpawnEntry>> groups = new List<List<SpawnEntry>>();
        for (int g = 0; g < groupCount; g++)
        {
            groups.Add(new List<SpawnEntry>());
        }

        // Dealt round like cards, so the wave's specials end up in different groups (but a pair of
        // geese, side by side in the wave, arrives together).
        int next = 0;
        bool mateNext = false;
        foreach (SpawnEntry entry in prefabs)
        {
            if (entry.Prefab != null)
            {
                groups[(mateNext ? next - 1 : next++) % groupCount].Add(entry);
                mateNext = !mateNext && entry.Prefab.GetComponent<AngryGoose>() != null;
            }
        }

        return groups;
    }

    /// <summary>
    /// Telegraph: a dust puff on each spot, then the enemy pops out of it. From hole 4
    /// (EnemyDifficulty.Ambushes) one enemy of the group instead lands 3-4 tiles from where the
    /// ball will stop, after a longer telegraph (the puff keeps going for a full second).
    /// A team stands in formation, and its Umbrella Caddie guards the first kind it lists.
    /// </summary>
    private IEnumerator SpawnGroup(List<SpawnEntry> prefabs, bool isTeam)
    {
        HealthController[] spawned = new HealthController[prefabs.Count];
        int ambusher = EnemyDifficulty.Ambushes ? PickAmbusher(prefabs, isTeam) : -1;
        Vector2 ambushPoint = Vector2.zero;
        if (ambusher >= 0 && !TryPickAmbushPoint(out ambushPoint))
        {
            ambusher = -1;
        }

        Vector2? reserved = ambusher >= 0 ? ambushPoint : (Vector2?)null;
        List<Vector2> points = PickSpawnPoints(prefabs.Count - (ambusher >= 0 ? 1 : 0), reserved);
        if (isTeam)
        {
            FormUp(prefabs.Where((_, i) => i != ambusher).Select(entry => entry.Prefab).ToList(), points, reserved);
        }

        foreach (Vector2 point in points)
        {
            SpriteFx.Spawn(spawnFrames, point, 12f, "Enemy", 5);
        }

        float ambushPuffAt = 0f;
        if (ambusher >= 0)
        {
            SpriteFx.Spawn(spawnFrames, ambushPoint, 12f, "Enemy", 5);
            ambushPuffAt = AmbushPuffInterval;
        }

        float elapsed = 0f;
        bool groupSpawned = false;
        float end = ambusher >= 0 ? Mathf.Max(spawnTelegraph, ambushTelegraph) : spawnTelegraph;
        while (true)
        {
            if (!groupSpawned && elapsed >= spawnTelegraph)
            {
                groupSpawned = true;
                int p = 0;
                for (int i = 0; i < prefabs.Count && p < points.Count; i++)
                {
                    if (i != ambusher)
                    {
                        spawned[i] = SpawnEnemy(prefabs[i].Prefab, points[p++], prefabs[i].Trait);
                    }
                }
            }

            if (elapsed >= end)
            {
                break;
            }

            if (ambusher >= 0 && elapsed >= ambushPuffAt && ambushPuffAt < ambushTelegraph - 0.2f)
            {
                SpriteFx.Spawn(spawnFrames, ambushPoint, 12f, "Enemy", 5);
                ambushPuffAt += AmbushPuffInterval;
            }

            yield return null;
            elapsed += Time.deltaTime;
        }

        if (ambusher >= 0)
        {
            spawned[ambusher] = SpawnEnemy(prefabs[ambusher].Prefab, ambushPoint, prefabs[ambusher].Trait);
        }

        if (isTeam)
        {
            foreach (HealthController enemy in spawned)
            {
                if (enemy != null && enemy.TryGetComponent(out UmbrellaCaddie caddie))
                {
                    caddie.Guard(spawned.Where((other, i) => other != null && prefabs[i].Prefab == prefabs[0].Prefab));
                }
            }
        }
    }

    /// <summary>
    /// The ambusher: the group's first enemy that attacks, so no Umbrella Caddie or Marshal, nor one that has
    /// its place in a team's formation (-1: none).
    /// </summary>
    private static int PickAmbusher(List<SpawnEntry> prefabs, bool isTeam) => prefabs.FindIndex(
        entry => entry.Prefab.GetComponent<UmbrellaCaddie>() == null && entry.Prefab.GetComponent<Marshal>() == null
                 && !(isTeam && (entry.Prefab.GetComponent<PlantedEnemy>() != null || entry.Prefab.GetComponent<RakeKnight>() != null)));

    /// <summary>
    /// Moves a team's <paramref name="points"/> into formation: planted enemies at the back but in reach of the ball, side
    /// by side; a Rake Knight in front of them (or of the team's first enemy); an Umbrella Caddie behind the ones it guards.
    /// Everyone else stays where a random enemy would.
    /// </summary>
    private void FormUp(List<GameObject> team, List<Vector2> points, Vector2? reserved)
    {
        if (points.Count < team.Count)
        {
            return; // no room for it
        }

        Vector2 rest = ball != null ? ClampInside(ball.PredictRestPosition()) : Rect.center;
        int planted = team.FindIndex(enemy => enemy.GetComponent<PlantedEnemy>() != null);
        for (int i = 0; i < team.Count; i++)
        {
            if (!team[i].TryGetComponent(out PlantedEnemy flag))
            {
                continue;
            }

            float sway = (float)rng.NextDouble() * 2f; // not always the very last tile
            MovePoint(points, i, reserved, cell =>
            {
                float d = Vector2.Distance(cell, rest);
                return i != planted ? Vector2.Distance(cell, points[planted])
                    : (d > flag.Reach ? (d - flag.Reach) * 10f : Mathf.Abs(flag.Reach - d - sway)) + (EnemyNav.IsClear(cell, rest, 0f) ? 0f : 3f);
            });
        }

        int knight = team.FindIndex(enemy => enemy.GetComponent<RakeKnight>() != null);
        int behindKnight = planted >= 0 ? planted : 0;
        if (knight >= 0 && knight != behindKnight && (planted >= 0 || team[0].GetComponent<Marshal>() != null))
        {
            Vector2 front = points[behindKnight] + (rest - points[behindKnight]).normalized * 2f;
            MovePoint(points, knight, reserved, cell => Vector2.Distance(cell, front));
        }

        int caddie = team.FindIndex(enemy => enemy.GetComponent<UmbrellaCaddie>() != null);
        if (caddie >= 0)
        {
            List<Vector2> charges = points.Where((_, i) => team[i] == team[0]).ToList();
            Vector2 middle = charges.Aggregate((a, b) => a + b) / charges.Count;
            Vector2 behind = middle + (middle - rest).normalized;
            MovePoint(points, caddie, reserved, cell => Vector2.Distance(cell, behind));
        }
    }

    /// <summary>Moves one spawn point to the cheapest free cell that isn't near the ball's way or on another enemy.</summary>
    private void MovePoint(List<Vector2> points, int index, Vector2? reserved, Func<Vector2, float> cost)
    {
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        Vector2 restPos = ball != null ? ClampInside(ball.PredictRestPosition()) : ballPos;
        float best = float.MaxValue;
        Vector2 to = points[index];
        foreach (Vector2 cell in FreeCells())
        {
            if (DistanceToSegment(cell, ballPos, restPos) < minDistanceFromBall || NearAliveEnemy(cell, 1f)
                || (reserved.HasValue && Vector2.Distance(cell, reserved.Value) < 1f)
                || points.Where((other, i) => i != index && Vector2.Distance(cell, other) < 1f).Any())
            {
                continue;
            }

            float c = cost(cell);
            if (c < best)
            {
                best = c;
                to = cell;
            }
        }

        points[index] = to;
    }

    /// <summary>A free cell <see cref="ambushDistance"/> tiles from where the ball will stop (a little looser if none fits).</summary>
    private bool TryPickAmbushPoint(out Vector2 point)
    {
        point = Vector2.zero;
        if (ball == null)
        {
            return false;
        }

        Vector2 rest = ClampInside(ball.PredictRestPosition());
        float[] slack = { 0f, 0.75f };
        foreach (float s in slack)
        {
            List<Vector2> candidates = new List<Vector2>();
            foreach (Vector2 cell in FreeCells())
            {
                float d = Vector2.Distance(cell, rest);
                if (d >= ambushDistance.x - s && d <= ambushDistance.y + s && !NearAliveEnemy(cell, 1f))
                {
                    candidates.Add(cell);
                }
            }

            if (candidates.Count > 0)
            {
                point = candidates[rng.Next(candidates.Count)];
                return true;
            }
        }

        return false;
    }

    private HealthController SpawnEnemy(GameObject prefab, Vector2 point, EliteTrait trait = EliteTrait.None)
    {
        if (prefab == null)
        {
            return null;
        }

        GameObject enemy = Instantiate(prefab, point, FacingBall(point), enemyParent);
        enemy.SetActive(true);
        if (enemy.TryGetComponent(out HealthController health))
        {
            // Later holes: more HP (IncreaseMaximumHealth heals by the same amount).
            if (healthMultiplier > 1f)
            {
                health.IncreaseMaximumHealth(health.MaximumHealth * (healthMultiplier - 1f));
            }

            alive.Add(health);
            EliteEnemy elite = EliteEnemy.Make(enemy, prefab, trait, this, enemyParent);
            if (elite != null)
            {
                OnEliteSpawned?.Invoke(this, elite);
            }
        }

        if (enemy.TryGetComponent(out Marshal marshal))
        {
            marshal.Room = this;
        }

        if (enemy.TryGetComponent(out Magpie magpie))
        {
            magpie.Room = this;
        }

        if (enemy.TryGetComponent(out IceWisp wisp))
        {
            wisp.Room = this;
        }

        if (enemy.TryGetComponent(out RoboMower mower))
        {
            mower.Room = this;
        }

        if (enemy.TryGetComponent(out AngryGoose goose))
        {
            if (unpairedGoose != null)
            {
                AngryGoose.Pair(unpairedGoose, goose);
                unpairedGoose = null;
            }
            else
            {
                unpairedGoose = goose;
            }
        }

        return health;
    }

    /// <summary>
    /// A Splitter elite's copies: <paramref name="count"/> ordinary enemies of its kind, smaller and
    /// at <paramref name="maxHealth"/> HP, on the free cells nearest where it died. They count as
    /// part of the wave, so the room stays locked until they're beaten too.
    /// </summary>
    public void SpawnSplit(GameObject prefab, Vector2 near, float maxHealth, int count)
    {
        if (prefab == null || State != RoomState.Fighting)
        {
            return;
        }

        List<Vector2> cells = FreeCells();
        cells.Sort((a, b) => (a - near).sqrMagnitude.CompareTo((b - near).sqrMagnitude));
        int spawned = 0;
        foreach (Vector2 cell in cells)
        {
            if (spawned >= count)
            {
                break;
            }

            if (Vector2.Distance(cell, near) < 0.5f || NearAliveEnemy(cell, 0.9f))
            {
                continue; // not on top of the body, nor of another copy
            }

            GameObject enemy = Instantiate(prefab, cell, FacingBall(cell), enemyParent);
            enemy.transform.localScale *= 0.8f;
            enemy.SetActive(true);
            SpriteFx.Spawn(spawnFrames, cell, 12f, "Enemy", 5);
            if (enemy.TryGetComponent(out HealthController health))
            {
                health.SetMaximumHealth(maxHealth, true);
                alive.Add(health);
            }

            spawned++;
        }
    }

    /// <summary>The free cell (off obstacles, a tile in from the walls) nearest <paramref name="near"/>.</summary>
    public Vector2 NearestFreeCell(Vector2 near)
    {
        Vector2 best = ClampInside(near);
        float bestDistance = float.MaxValue;
        foreach (Vector2 cell in FreeCells())
        {
            float d = (cell - near).sqrMagnitude;
            if (d < bestDistance)
            {
                bestDistance = d;
                best = cell;
            }
        }

        return best;
    }

    /// <summary>
    /// Where a Magpie puts down a ball it picks up at <paramref name="from"/>: a free cell 3-4 tiles
    /// away (2-5 if there's none) with nothing solid on the way, in sand or beside another enemy if possible.
    /// </summary>
    public bool TryPickDropPoint(Vector2 from, HealthController carrier, out Vector2 point)
    {
        for (int slack = 0; slack <= 1; slack++)
        {
            List<Vector2> cells = FreeCells().FindAll(cell =>
            {
                float d = Vector2.Distance(cell, from);
                return d >= 3f - slack && d <= 4f + slack && EnemyNav.IsClear(from, cell, 0.24f);
            });
            List<Vector2> nasty = cells.FindAll(cell =>
                (obstacles != null && obstacles.Sand.Contains(Vector2Int.FloorToInt(cell)))
                || alive.Exists(enemy => enemy != carrier && !IsGone(enemy) && Vector2.Distance(cell, enemy.transform.position) < 1.5f));
            if (cells.Count > 0)
            {
                List<Vector2> picks = nasty.Count > 0 ? nasty : cells;
                point = picks[rng.Next(picks.Count)];
                return true;
            }
        }

        point = from;
        return false;
    }

    /// <summary>Grass: no sand, no creek.</summary>
    public bool IsTurf(Vector2Int cell) => obstacles == null || (!obstacles.Sand.Contains(cell) && !obstacles.Creek.Contains(cell));

    /// <summary>
    /// A Robo-Mower's way, tile by tile, to one of the room's corners (0-3, going round), a tile in
    /// from the walls and round bunkers, water and anything solid. If the corner itself can't be
    /// reached it ends at the nearest tile that can.
    /// </summary>
    public List<Vector2> MowPath(Vector2 from, int corner)
    {
        HashSet<Vector2Int> mowable = new HashSet<Vector2Int>();
        Vector2Int start = Vector2Int.FloorToInt(from);
        float nearest = float.MaxValue;
        foreach (Vector2 free in FreeCells())
        {
            Vector2Int cell = Vector2Int.FloorToInt(free);
            if (obstacles != null && obstacles.Sand.Contains(cell))
            {
                continue;
            }

            mowable.Add(cell);
            float d = (free - from).sqrMagnitude;
            if (d < nearest)
            {
                nearest = d;
                start = cell;
            }
        }

        Vector2Int target = new Vector2Int(corner == 0 || corner == 3 ? Rect.xMin + 1 : Rect.xMax - 2,
                                           corner < 2 ? Rect.yMin + 1 : Rect.yMax - 2);
        Dictionary<Vector2Int, Vector2Int> cameFrom = new Dictionary<Vector2Int, Vector2Int> { { start, start } };
        Queue<Vector2Int> open = new Queue<Vector2Int>();
        open.Enqueue(start);
        Vector2Int best = start;
        while (open.Count > 0)
        {
            Vector2Int cell = open.Dequeue();
            if ((cell - target).sqrMagnitude < (best - target).sqrMagnitude)
            {
                best = cell;
            }

            foreach (Vector2Int side in new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down })
            {
                if (mowable.Contains(cell + side) && cameFrom.TryAdd(cell + side, cell))
                {
                    open.Enqueue(cell + side);
                }
            }
        }

        List<Vector2> path = new List<Vector2>();
        for (Vector2Int cell = best; cell != start; cell = cameFrom[cell])
        {
            path.Add(LevelLayout.CellCenter(cell));
        }

        path.Add(LevelLayout.CellCenter(start));
        path.Reverse();
        return path;
    }

    /// <summary>Where a side room's reward appears once it's cleared: the free cell nearest its middle.</summary>
    public Vector2 PickupPoint() => NearestFreeCell(Rect.center);

    private bool NearAliveEnemy(Vector2 cell, float distance) =>
        alive.Exists(enemy => !IsGone(enemy) && Vector2.Distance(cell, enemy.transform.position) < distance);

    /// <summary>Tees move tip-first along -transform.up, so point the tip at the ball (flags stand upright).</summary>
    private Quaternion FacingBall(Vector2 point)
    {
        if (ball == null)
        {
            return Quaternion.identity;
        }

        Vector2 d = (Vector2)ball.transform.position - point;
        return Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
    }

    /// <summary>
    /// Random cells at least one tile in from the room's edges, away from the ball and spread apart,
    /// never on a tree, bumper or other solid obstacle.
    /// Constraints are relaxed step by step if a small room can't satisfy them.
    /// </summary>
    private List<Vector2> PickSpawnPoints(int count, Vector2? reserved = null)
    {
        List<Vector2> cells = FreeCells();

        // Fisher-Yates with the room's own seeded RNG.
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }

        // The room usually locks while the ball is still rolling in, and the player keeps shooting
        // between waves, so keep clear of the whole stretch the ball has left to roll, not just
        // where it is right now.
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        Vector2 restPos = ball != null ? ClampInside(ball.PredictRestPosition()) : ballPos;
        List<Vector2> chosen = new List<Vector2>(count);
        float[] ballDistances = { minDistanceFromBall, 2f, 0f };
        float[] spacings = { 1.5f, 1f, 0f };

        for (int pass = 0; pass < ballDistances.Length && chosen.Count < count; pass++)
        {
            foreach (Vector2 cell in cells)
            {
                if (chosen.Count >= count)
                {
                    break;
                }

                if (DistanceToSegment(cell, ballPos, restPos) < ballDistances[pass] || chosen.Contains(cell))
                {
                    continue;
                }

                // Keep apart from each other, from the ambush spot and from the earlier groups.
                bool crowded = NearAliveEnemy(cell, spacings[pass])
                               || (reserved.HasValue && Vector2.Distance(cell, reserved.Value) < Mathf.Max(1f, spacings[pass]));
                foreach (Vector2 other in chosen)
                {
                    if (crowded || Vector2.Distance(cell, other) < spacings[pass])
                    {
                        crowded = true;
                        break;
                    }
                }

                if (!crowded)
                {
                    chosen.Add(cell);
                }
            }
        }

        return chosen;
    }

    /// <summary>Cell centres at least one tile in from the room's edges, off every solid or wet obstacle.</summary>
    private List<Vector2> FreeCells()
    {
        List<Vector2> cells = new List<Vector2>();
        for (int x = Rect.xMin + 1; x < Rect.xMax - 1; x++)
        {
            for (int y = Rect.yMin + 1; y < Rect.yMax - 1; y++)
            {
                if (obstacles != null && obstacles.IsNoSpawn(new Vector2Int(x, y)))
                {
                    continue;
                }

                cells.Add(new Vector2(x + 0.5f, y + 0.5f));
            }
        }

        return cells;
    }

    /// <summary>The ball bounces off the room's rails, so its predicted stop never leaves the room.</summary>
    private Vector2 ClampInside(Vector2 point)
    {
        return new Vector2(Mathf.Clamp(point.x, Rect.xMin + 0.5f, Rect.xMax - 0.5f),
                           Mathf.Clamp(point.y, Rect.yMin + 0.5f, Rect.yMax - 0.5f));
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 0.0001f)
        {
            return Vector2.Distance(point, a);
        }

        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSq);
        return Vector2.Distance(point, a + ab * t);
    }
}
