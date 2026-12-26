using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev to run, start a Glacier run that saves nothing, then
/// AddComponent and Begin()): builds holes 1-30 for Seeds seeds and checks each one, then tries the ice, drifts, ice
/// blocks, melting and every hazard with the real ball and enemies. Results go to Temp/GlacierTest.txt, one PASS or FAIL line each.
/// </summary>
public class GlacierTest : MonoBehaviour
{
    public int Seeds = 20;
    private const int LastHole = 30;
    public string OutFile = "Temp/GlacierTest.txt";
    /// <summary>Run just the parts whose names this contains (such as "ChasmsJumps"); empty runs them all.</summary>
    public string Only = "";
    public bool Done;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private readonly StringBuilder log = new StringBuilder();
    private CourseGenerator gen;
    private Ball ball;
    private int hazards;
    private const int Penalty = 60; // steps until a splash is over: the ball is frozen, then put back

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        string state = ok ? "" : $"   [ball {ball.Body.position} v {ball.Body.velocity} frozen {ball.IsFrozen} air {ball.IsAirborne} drag {ball.Body.drag:0.00}, time x{Time.timeScale}, cards {ChoiceScreen.AnyOpen}]";
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}{state}");
        File.WriteAllText(OutFile, log.ToString());
    }

    private T Field<T>(string name) => (T)typeof(CourseGenerator).GetField(name, Hidden).GetValue(gen);

    private void Build(int seed, int hole)
    {
        typeof(RunState).GetField("bossesDealt", Hidden).FieldType.GetMethod("Clear").Invoke(typeof(RunState).GetField("bossesDealt", Hidden).GetValue(null), null);
        typeof(CourseGenerator).GetField("runSeed", Hidden).SetValue(gen, seed);
        gen.Generate(hole);
    }

    private static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    private IEnumerator Run()
    {
        Time.captureDeltaTime = Time.fixedDeltaTime;
        QualitySettings.vSyncCount = 0; // as fast as it can: the physics steps stay the same
        Application.targetFrameRate = -1;
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false;
        manager.StopAllCoroutines();
        ball.GetComponent<HealthController>().SetMaximumHealth(100000f, true);
        Check("Course", gen.Course.id == "Glacier" && gen.Course.bay == 2, gen.Course.id);

        ball.OnHazard += zone => hazards++;
        foreach (System.Func<IEnumerator> part in new System.Func<IEnumerator>[] { Holes, Surfaces, ThinIce, Chasms, Jumps, Springs, IcicleRows, Snow, Loot, Frost, Snowmen, Penguins, FrostTees, Sweepers, Wisps, Yetis, Icebound })
        {
            if (Only != "" && !Only.Contains(part.Method.Name)) continue;
            int splashes = hazards;
            yield return part();
            log.AppendLine($"      {part.Method.Name}: {hazards - splashes} splashes");
            yield return Steps(Penalty); // or a late splash would reset the ball in the next part
        }

        if (Only.Contains("Shots")) yield return Shots();

        log.AppendLine("DONE");
        File.WriteAllText(OutFile, log.ToString());
        Done = true;
    }

    private IEnumerator Holes()
    {
        int holes = 0, cutOff = 0, nearDoor = 0, overlap = 0, unpainted = 0, noSprite = 0, fights = 0, icyFights = 0, cards = 0, whole = 0, bare = 0, split = 0, noTile = 0;
        int tiles = 0, iceTiles = 0;
        SortedDictionary<int, int> early = new SortedDictionary<int, int>();
        Dictionary<ObstacleKind, int> kinds = new Dictionary<ObstacleKind, int>();
        string worst = "", shorts = "", unsigned = "";
        for (int seed = 1; seed <= Seeds; seed++)
        {
            for (int hole = 1; hole <= LastHole; hole++)
            {
                Build(seed, hole);
                holes++;
                LevelLayout layout = gen.Layout;
                ObstaclePlan plan = gen.Obstacles;
                if (!ObstaclePlanner.AllFairwayReachable(layout, plan)) { cutOff++; worst += $" cut {seed}/{hole}"; }
                foreach (RoomController room in gen.Encounters)
                {
                    if (!ObstaclePlanner.RoomStaysWhole(layout, plan, room.Index)) { split++; worst += $" split {seed}/{hole}"; }
                }
                HashSet<Vector2Int> doors = ObstaclePlanner.FindDoorways(layout);
                Tilemap ground = Field<Tilemap>("groundMap"), zone = Field<Tilemap>("iceZoneMap");
                List<Vector2Int> sheets = plan.Ice.Where(c => gen.BossArena == null || !gen.BossArena.Rect.Contains(c)).ToList(); // not the Snowplow's rink
                foreach (Vector2Int c in sheets)
                {
                    Vector3Int cell = new Vector3Int(c.x, c.y, 0);
                    if (plan.Water.Contains(c) || plan.Sand.Contains(c) || plan.Obstacles.Any(o => o.Kind == ObstacleKind.Slope && o.Cells.Contains(c))) overlap++;
                    if (doors.Any(d => Mathf.Abs(d.x - c.x) < 3 && Mathf.Abs(d.y - c.y) < 3)) nearDoor++;
                    if (zone.GetTile(cell) == null || !ground.GetSprite(cell).name.StartsWith("Ice")) unpainted++;
                }

                foreach (Vector2Int c in plan.ThinIce.Concat(plan.Chasm))
                {
                    if (doors.Any(d => Mathf.Abs(d.x - c.x) < 3 && Mathf.Abs(d.y - c.y) < 3)) nearDoor++;
                }

                for (int x = 0; x < layout.Width; x++)
                {
                    for (int y = 0; y < layout.Height; y++)
                    {
                        if (layout.IsFloor(x, y) && ground.GetSprite(new Vector3Int(x, y, 0)) == null) noTile++;
                    }
                }

                iceTiles += sheets.Count;
                foreach (RectInt room in layout.Rooms) tiles += room.width * room.height;
                foreach (PlannedObstacle o in plan.Obstacles)
                {
                    kinds.TryGetValue(o.Kind, out int n);
                    kinds[o.Kind] = n + 1;
                    if ((gen.SettingsFor(hole).obstacles & o.Kind) == 0 && o.Kind != ObstacleKind.Furniture && o.Room != plan.SetPieceRoom)
                    {
                        early.TryGetValue(hole, out int e);
                        early[hole] = e + 1;
                    }
                }

                foreach (RoomController room in gen.Encounters)
                {
                    fights++;
                    if (plan.Ice.Any(room.Rect.Contains)) icyFights++;
                }

                if (gen.Card != null)
                {
                    cards++;
                    if (plan.SetPiecePlaced * 2 < plan.SetPieceParts) { bare++; worst += $" bare {seed}/{hole} {layout.Rooms[plan.SetPieceRoom].size}"; }
                    if (!plan.Obstacles.Any(o => o.Room == plan.SetPieceRoom && o.Kind == Signature[gen.Card.Hole]))
                    {
                        RectInt r = layout.Rooms[plan.SetPieceRoom];
                        unsigned += $" {seed}/{hole} {r.size} top wall ";
                        for (int x = r.xMin; x < r.xMax; x++)
                        {
                            Vector2Int c = new Vector2Int(x, r.yMax - 1);
                            unsigned += layout.IsFloor(c + Vector2Int.up) ? "o" : doors.Any(d => Mathf.Abs(d.x - c.x) < 2 && Mathf.Abs(d.y - c.y) < 2) ? "d" : "_";
                        }
                    }
                    if (plan.SetPiecePlaced == plan.SetPieceParts) whole++;
                    else shorts += $" {hole}:{plan.SetPiecePlaced}/{plan.SetPieceParts}";
                }

                foreach (SpriteRenderer sr in Field<Transform>("holeRoot").GetComponentsInChildren<SpriteRenderer>())
                {
                    if (sr.sprite == null && sr.enabled) { noSprite++; if (noSprite < 6) worst += " " + sr.name; }
                }

                if (hole % 3 == 0) yield return null; // the old holes' objects go at the end of the frame
            }
        }

        Check("Every hole can be finished", cutOff == 0 && split == 0, $"{cutOff} of {holes} cut off, {split} fight rooms split{worst}");
        Check("Ground painted", noTile == 0, $"{noTile} floor tiles without a sprite");
        Check("Ice placement", nearDoor == 0 && overlap == 0 && unpainted == 0, $"{nearDoor} by doorways, {overlap} on water, drifts or slopes, {unpainted} unpainted");
        Check("Bands", early.Count == 0, early.Count == 0 ? "nothing outside its band" : string.Join(", ", early.Select(e => $"hole {e.Key}: {e.Value}")));
        Check("Sprites", noSprite == 0, $"{noSprite} missing{worst}");
        Check("Ice in fights", icyFights > fights * 0.4f, $"{icyFights} of {fights} fight rooms, {100f * iceTiles / tiles:0.0}% of all room tiles");
        Check("Named features", unsigned == "", unsigned == "" ? "every card has what it's named for" : "missing on" + unsigned);
        Check("Set pieces", bare * 50 <= cards, // a few biggest rooms are too small for the trimmings
             $"{bare} of {cards} without half their parts, {whole} complete{shorts}");
        log.AppendLine("      " + string.Join(", ", kinds.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}")));
    }

    /// <summary>A cell the ball can lie on outside every fight room, with <paramref name="clear"/> open cells to its left.</summary>
    private Vector2Int? Spot(IEnumerable<Vector2Int> cells, int clear = 0)
    {
        foreach (Vector2Int c in cells)
        {
            if (gen.Encounters.Any(r => r.Rect.Contains(c))) continue;
            bool open = true;
            for (int i = 1; i <= clear; i++) open &= gen.Obstacles.IsWalkable(gen.Layout, c + Vector2Int.left * i);
            if (open) return c;
        }

        return null;
    }

    private IEnumerator Put(Vector2Int cell)
    {
        ball.SetFrozen(false);
        ball.Teleport(LevelLayout.CellCenter(cell));
        yield return Steps(3);
    }

    /// <summary>What each card is named for: it must be in its set piece room.</summary>
    private static readonly Dictionary<int, ObstacleKind> Signature = new Dictionary<int, ObstacleKind>
    {
        { 1, ObstacleKind.Sand }, { 2, ObstacleKind.ThinIce }, { 4, ObstacleKind.SkiJump }, { 5, ObstacleKind.Icicles }, { 7, ObstacleKind.IceSheet },
        { 8, ObstacleKind.SnowCannon }, { 10, ObstacleKind.HotSpring }, { 11, ObstacleKind.IceBlock }, { 13, ObstacleKind.Crevasse },
        { 14, ObstacleKind.SnowballLane }, { 16, ObstacleKind.IceSheet }, { 17, ObstacleKind.IceSheet }, { 19, ObstacleKind.ThinIce },
        { 20, ObstacleKind.SkiJump }, { 23, ObstacleKind.Icicles }, { 22, ObstacleKind.Crevasse },
    };

    private PlannedObstacle found;

    /// <summary>Build seeds of a hole until one has this obstacle outside every fight.</summary>
    private IEnumerator Find(ObstacleKind kind, int hole, System.Predicate<PlannedObstacle> fits = null)
    {
        found = null;
        ball.Teleport(new Vector2(-50f, -50f)); // off the map, or a new hole's fight room could lock on it
        for (int seed = 1; seed < 80 && found == null; seed++)
        {
            Build(seed, hole);
            yield return Steps(2);
            found = gen.Obstacles.Obstacles.Find(o => o.Kind == kind && !gen.Encounters.Any(r => r.Index == o.Room) && (fits == null || fits(o)));
        }

        if (found == null) Check($"Find {kind}", false, "none in 79 seeds");
    }

    private bool Open(Vector2Int c) => gen.Obstacles.IsWalkable(gen.Layout, c);

    private HealthController Spawn(EnemyKind kind, Vector2 at)
    {
        GameObject go = Instantiate(gen.Course.Prefab(kind), at, Quaternion.identity, Field<Transform>("holeRoot"));
        go.SetActive(true);
        HealthController health = go.GetComponent<HealthController>();
        health.SetMaximumHealth(5000f, true);
        return health;
    }

    private void Roll(Vector2 from, Vector2 velocity)
    {
        ball.Teleport(from);
        ball.Body.velocity = velocity;
    }

    private string Ground(Vector2Int c) => Field<Tilemap>("groundMap").GetSprite(new Vector3Int(c.x, c.y, 0)).name;

    private IEnumerator ThinIce()
    {
        yield return Find(ObstacleKind.ThinIce, 2, o => o.Room == gen.Obstacles.SetPieceRoom);
        if (found == null) yield break;
        Vector2Int c = found.Cells[found.Cells.Count / 2];
        Pit pit = FindObjectsOfType<Pit>().First(p => Vector2.Distance(p.transform.position, found.Area.center) < 0.6f);
        string states = "";
        foreach (float speed in new[] { 6f, 11f, 11f, 11f })
        {
            Roll(LevelLayout.CellCenter(c), Vector2.right * speed);
            yield return Steps(8);
            states += Ground(c) + " ";
        }

        // Parked on it as it gives way.
        ball.Teleport(LevelLayout.CellCenter(c));
        int before = hazards;
        yield return Steps(45);
        Check("Thin ice cracks and opens", states == "ThinIce0 ThinIce1 ThinIce2 ThinIce3 " && pit.IsOpen && !Ground(c).StartsWith("ThinIce")
              && gen.Obstacles.Water.Contains(c) && !gen.Obstacles.ThinIce.Contains(c), $"{states}then {Ground(c)}");
        Check("The ball falls in once", hazards == before + 1, $"{hazards - before} splashes");
        Vector2Int back = Vector2Int.FloorToInt(ball.RespawnPosition);
        yield return Steps(Penalty);
        Check("Respawn is dry", !gen.Obstacles.Water.Contains(back) && gen.Layout.IsFloor(back), $"{back}");

        // An enemy in the water dies; one a tile off doesn't.
        ball.Teleport(TeeSpot());
        HealthController wet = Spawn(EnemyKind.RakeKnight, LevelLayout.CellCenter(c));
        yield return Steps(5);
        Check("Enemies drown", wet == null || wet.IsDead, "a Rake Knight in the water");

        // A goose charging across cracks it.
        yield return Find(ObstacleKind.ThinIce, 2, o => o.Room == gen.Obstacles.SetPieceRoom && o.Cells.Count > 8);
        if (found == null) yield break;
        bool wide = found.Area.width >= found.Area.height;
        Vector2 across = wide ? Vector2.up : Vector2.right;
        float half = (wide ? found.Area.height : found.Area.width) * 0.5f;
        ball.Teleport(found.Area.center + across * (half + 0.5f));
        Spawn(EnemyKind.Goose, found.Area.center - across * (half + 0.5f));
        Vector2Int middle = Vector2Int.FloorToInt(found.Area.center);
        int steps = 0;
        for (; steps < 500 && Ground(middle) == "ThinIce0"; steps++) yield return new WaitForFixedUpdate();
        Check("A charge cracks it", Ground(middle) != "ThinIce0", $"{Ground(middle)} after {steps * 0.02f:0.0} s");
    }

    private Vector2 TeeSpot() => LevelLayout.CellCenter(gen.Layout.TeeCell);

    /// <summary>A chasm cell on its lower or left side with open ground either side of the drop, a tile or more from a bridge.</summary>
    private Vector2Int? LowSide(PlannedObstacle o)
    {
        Vector2Int step = o.Direction.x != 0 ? Vector2Int.up : Vector2Int.right;
        foreach (Vector2Int k in o.Cells)
        {
            if (o.Cells.Contains(k + step) && Open(k - step) && Open(k + step * 2)
                && !new[] { k, k + o.Direction, k - o.Direction }.Any(o.Bridge.Contains)) return k;
        }

        return null;
    }

    private IEnumerator Chasms()
    {
        yield return Find(ObstacleKind.Crevasse, 13, o => LowSide(o) != null);
        if (found == null) yield break;
        // The ball just past the middle of one side, a knight on the other: he must walk round by a bridge.
        Vector2 across = found.Direction.x != 0 ? Vector2.up : Vector2.right;
        Vector2Int step = Vector2Int.RoundToInt(across);
        Vector2Int? low = LowSide(found);
        ball.Teleport(LevelLayout.CellCenter(low.Value + step * 2));
        HealthController knight = Spawn(EnemyKind.RakeKnight, LevelLayout.CellCenter(low.Value - step));
        float closest = 99f;
        int steps = 0;
        for (; steps < 1500 && knight != null && !knight.IsDead && closest > 1.4f; steps++)
        {
            yield return new WaitForFixedUpdate();
            if (knight != null) closest = Vector2.Distance(knight.transform.position, ball.Body.position);
        }

        Check("A walker goes round by the bridge", knight != null && !knight.IsDead && closest <= 1.4f, $"alive {knight != null && !knight.IsDead}, got within {closest:0.0} in {steps * 0.02f:0.0} s");
        int before = hazards;
        EnemyShove.Push(knight, -across, 0.1f, 0.02f, 0f, null, null); // makes sure one is there to test with
        HealthController shoved = Spawn(EnemyKind.RakeKnight, LevelLayout.CellCenter(low.Value - step));
        EnemyShove.Push(shoved, across, 1.5f, 0.2f, 1f, null, null);
        yield return Steps(20);
        Check("A shove into the crevasse kills", shoved == null || shoved.IsDead, "a Rake Knight pushed 1.5 tiles");
        Roll(LevelLayout.CellCenter(low.Value + step * 2), -across * 5f);
        yield return Steps(25);
        Check("The ball falls into the crevasse", hazards == before + 1, $"{hazards - before} falls");
        yield return Steps(Penalty);

        // Locked in a fight, with the last shot taken outside: it must come back inside.
        RoomController room = null;
        for (int seed = 1; seed < 60 && room == null; seed++)
        {
            Build(seed, 11);
            yield return Steps(2);
            room = gen.Encounters.FirstOrDefault();
        }

        Vector2 inside = room.NearestFreeCell(room.Rect.center);
        ball.Teleport(inside);
        yield return Steps(10);
        typeof(Ball).GetProperty("LastShotPosition").GetSetMethod(true).Invoke(ball, new object[] { TeeSpot() });
        Vector2 back = ball.RespawnPosition;
        Check("Respawn stays in a locked room", room.State == RoomController.RoomState.Fighting && room.Rect.Contains(Vector2Int.FloorToInt(back)),
              $"{room.State}, {back} in {room.Rect}");
        room.StopAllCoroutines();
    }

    private IEnumerator Jumps()
    {
        yield return Find(ObstacleKind.SkiJump, 4, o => o.Wet.Count > 0 && Open(Vector2Int.FloorToInt(o.Area.center) - o.Direction * 2)
                          && Open(Vector2Int.FloorToInt(o.Area.center) + o.Direction * 5));
        if (found == null) yield break;
        Vector2 d = found.Direction, start = found.Area.center - d * 1.4f + new Vector2(Mathf.Abs(d.y), Mathf.Abs(d.x)) * 0.5f;
        string log = "";
        bool fine = true;
        foreach (float speed in new[] { 7f, 9f, 14f, 5f })
        {
            int before = hazards;
            Roll(start, d * speed);
            float landed = float.NaN;
            bool flew = false;
            float lip = 0f;
            for (int i = 0; i < 90 && float.IsNaN(landed) && hazards == before; i++)
            {
                yield return new WaitForFixedUpdate();
                if (flew && !ball.IsAirborne) landed = Vector2.Dot(ball.Body.position - found.Area.center, d) - 1f;
                if (!flew) lip = Vector2.Dot(ball.Body.velocity, d);
                flew |= ball.IsAirborne;
            }

            bool over = !float.IsNaN(landed) && landed > 2.6f && landed < 3.6f && hazards == before;
            fine &= speed > 6f ? over : !flew && hazards == before + 1;
            if (hazards != before) yield return Steps(Penalty);
            log += $"{speed} u/s ({lip:0.0} at the end): {(flew ? $"{landed:0.0} tiles past the lip" : "rolled into the pond")}; ";
        }

        Check("Ski jump clears its pond", fine, log);
    }

    private IEnumerator Springs()
    {
        yield return Find(ObstacleKind.HotSpring, 10);
        if (found == null) yield break;
        HealthController health = ball.GetComponent<HealthController>();
        health.SetMaximumHealth(100f, true);
        typeof(HealthController).GetField("currentHealth", Hidden).SetValue(health, 20f);
        ball.Teleport(found.Area.center);
        yield return Steps(100);
        float early = health.CurrentHealth;
        bool soaking = HotSpring.IsSoaking;
        yield return Steps(700);
        Check("Hot spring heals", Mathf.Abs(early - 26f) <= 1.6f && Mathf.Abs(health.CurrentHealth - 50f) < 0.1f && soaking && !HotSpring.IsSoaking,
              $"20 HP, {early:0.0} after 2 s, {health.CurrentHealth:0.0} after 16 s");
        health.SetMaximumHealth(100000f, true);
    }

    private IEnumerator IcicleRows()
    {
        yield return Find(ObstacleKind.Icicles, 5, o => Open(o.Cells[1] + Vector2Int.down) && Open(o.Cells[1]) && Open(o.Cells[1] + Vector2Int.down * 2));
        if (found == null) yield break;
        HealthController health = ball.GetComponent<HealthController>();
        Vector2 under = LevelLayout.CellCenter(found.Cells[1]);
        float full = health.CurrentHealth;
        Roll(under + Vector2.down, Vector2.up * 5f);
        yield return Steps(60);
        float slow = full - health.CurrentHealth;
        Roll(under + Vector2.down, Vector2.up * 12f);
        yield return Steps(8);
        ball.Teleport(under);
        HealthController knight = Spawn(EnemyKind.RakeKnight, LevelLayout.CellCenter(found.Cells[2]));
        health.IsInvincible = false;
        yield return Steps(45);
        float ballLost = full - slow - health.CurrentHealth, enemyLost = 5000f - knight.CurrentHealth;
        Check("Icicles fall on a hard hit", slow == 0f && ballLost >= 12f && ballLost < 40f && enemyLost > 11f, $"soft hit {slow:0} HP; hard hit: ball {ballLost:0.0} HP, enemy {enemyLost:0.0} HP");
    }

    private IEnumerator Snow()
    {
        yield return Find(ObstacleKind.SnowballLane, 14);
        if (found == null) yield break;
        HealthController health = ball.GetComponent<HealthController>();
        ball.Teleport(TeeSpot());
        // Something standing on the lane is flattened, and so is the ball.
        Vector2 middle = LevelLayout.CellCenter(found.Cells[found.Cells.Count / 2]);
        HealthController flag = Spawn(EnemyKind.LaserFlag, middle);
        yield return Steps(330);
        float enemyLost = 5000f - flag.CurrentHealth;
        Destroy(flag.gameObject);
        float full = health.CurrentHealth;
        ball.Teleport(middle);
        Vector2 at = ball.Body.position;
        int steps = 0;
        for (; steps < 400 && health.CurrentHealth >= full; steps++) yield return new WaitForFixedUpdate();
        yield return Steps(15);
        Check("Snowballs", enemyLost > 29f && health.CurrentHealth < full && Vector2.Distance(at, ball.Body.position) > 0.5f,
              $"enemy {enemyLost:0.0} HP, ball {full - health.CurrentHealth:0.0} HP and knocked {Vector2.Distance(at, ball.Body.position):0.0} tiles");

        yield return Find(ObstacleKind.SnowCannon, 8);
        if (found == null) yield break;
        ball.Teleport(TeeSpot());
        int before = gen.Obstacles.Sand.Count;
        int cannons = FindObjectsOfType<SnowCannon>().Length;
        yield return Steps(1500);
        int drifts = gen.Obstacles.Sand.Count - before;
        Check("Snow cannon builds drifts", drifts > 0 && drifts <= SnowCannon.MaxDrifts * cannons && ObstaclePlanner.AllFairwayReachable(gen.Layout, gen.Obstacles),
              $"{drifts} from {cannons} cannons in 30 s");

        Build(1, 17);
        yield return Steps(3);
        ball.Teleport(TeeSpot());
        at = ball.Body.position;
        float pushed = 0f;
        for (int i = 0; i < 350; i++)
        {
            yield return new WaitForFixedUpdate();
            pushed = Mathf.Max(pushed, ball.WindPush.magnitude);
        }

        float moved = Vector2.Distance(at, ball.Body.position);
        Build(1, 16);
        yield return Steps(3);
        Check("Blizzard", pushed > 0f && moved > 0.3f && ball.WindPush == Vector2.zero, $"push {pushed:0.0}, a ball at rest moved {moved:0.0} tiles, none left on the next hole");
    }

    /// <summary>Screenshots of the named holes' set pieces (Temp/PlaytestShots/glacier_*.png), to look at.</summary>
    private IEnumerator Shots()
    {
        Directory.CreateDirectory("Temp/PlaytestShots");
        foreach (int hole in Signature.Keys)
        {
            yield return Find(Signature[hole], hole, o => o.Room == gen.Obstacles.SetPieceRoom || Signature[hole] == ObstacleKind.ThinIce);
            RectInt room = gen.Layout.Rooms[found.Room];
            Vector2Int spot = room.allPositionsWithin.ToArrayOf().Where(c => Open(c) && !gen.Obstacles.Used.Contains(c)).OrderBy(c => Vector2.Distance(c, room.center)).First();
            ball.Teleport(LevelLayout.CellCenter(spot));
            yield return Steps(hole == 17 ? 275 : 120);
            ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/glacier_{hole:00}.png");
            yield return Steps(3);
        }
    }

    /// <summary>A tee-room floor cell with open ground for <paramref name="right"/> cells to its right, clear of ice and drifts.</summary>
    private Vector2 Lane(int right)
    {
        foreach (Vector2Int c in gen.Layout.Rooms[gen.Layout.TeeRoom].allPositionsWithin)
        {
            if (Enumerable.Range(-1, right + 2).All(i => Open(c + Vector2Int.right * i) && !gen.Obstacles.Used.Contains(c + Vector2Int.right * i)
                                                         && !gen.Obstacles.Ice.Contains(c + Vector2Int.right * i) && !gen.Obstacles.Sand.Contains(c + Vector2Int.right * i)))
            {
                return LevelLayout.CellCenter(c);
            }
        }

        throw new System.Exception("no lane");
    }

    private IEnumerator Frost()
    {
        Build(1, 1);
        yield return Steps(3);
        HealthController health = ball.GetComponent<HealthController>();
        ball.Teleport(Lane(5));
        yield return Steps(10);
        float Hit() { health.IsInvincible = false; float before = health.CurrentHealth; health.TakeDamage(10f); return before - health.CurrentHealth; }
        float normal = Hit();
        BallFrost.Add(ball, 40f);
        BallFrost frost = ball.GetComponent<BallFrost>();
        yield return Steps(80);
        float held = frost.Amount;
        yield return Steps(150);
        Check("Frost drains", held > 39.9f && frost.Amount == 0f && ball.IsReady, $"40, {held:0} after 1.6 s, {frost.Amount:0} after 4.6 s");

        for (int i = 0; i < 3; i++) BallFrost.Add(ball, 35f);
        bool iced = ball.IsIced && !ball.IsReady;
        float hard = Hit();
        yield return Steps(70);
        bool still = ball.IsIced;
        yield return Steps(10);
        Check("Ball freezes", iced && still && !ball.IsIced && ball.IsReady && frost.Amount == 0f && Mathf.Abs(hard / normal - 0.7f) < 0.01f,
              $"frozen {iced}, still at 1.4 s {still}, thawed at 1.6 s {!ball.IsIced}, a hit of {normal:0.0} takes {hard:0.0}");

        BallFrost.Add(ball, 200f);
        ball.Teleport(ball.Body.position);
        Check("Teleport thaws", !ball.IsIced && frost.Amount == 0f, $"{frost.Amount:0}");

        EnemyStatus status = EnemyStatus.Of(Spawn(EnemyKind.Gopher, ball.Body.position + Vector2.right * 4f));
        status.Freeze(2f);
        AbilityDefinition fire = Resources.LoadAll<AbilityDefinition>("Blessings").First(b => b.Element == BlessingElement.Fire);
        AbilityDefinition ice = Resources.LoadAll<AbilityDefinition>("Blessings").First(b => b.Element == BlessingElement.Winter);
        float melt = RelicEffects.BlessingDamageMultiplier(fire) / RelicEffects.BlessingDamageMultiplier(ice);
        Check("Winter-born", !status.IsIced && status.IsChilled && status.SpeedMultiplier == 0.5f && Mathf.Abs(melt - 1.25f) < 0.001f, $"speed x{status.SpeedMultiplier}, fire x{melt}");
        Destroy(status.gameObject);

        yield return Find(ObstacleKind.HotSpring, 10);
        if (found == null) yield break;
        ball.Teleport(found.Area.center);
        yield return Steps(5);
        BallFrost.Add(ball, 60f);
        yield return Steps(3);
        Check("Hot spring clears frost", frost.Amount == 0f, $"{frost.Amount:0}");
    }

    private IEnumerator Snowmen()
    {
        HealthController health = ball.GetComponent<HealthController>();
        foreach (int hole in new[] { 1, 4, 10 })
        {
            Build(1, hole);
            yield return Steps(3);
            ball.Teleport(Lane(5));
            health.IsInvincible = false;
            float full = health.CurrentHealth, most = 0f;
            int drifts = gen.Obstacles.Sand.Count, balls = 0;
            HealthController man = Spawn(EnemyKind.Snowman, ball.Body.position + Vector2.right * 3f);
            for (int i = 0; i < 260; i++)
            {
                yield return new WaitForFixedUpdate();
                balls = Mathf.Max(balls, FindObjectsOfType<LobbedSnowball>().Length);
                most = Mathf.Max(most, ball.IsIced ? 100f : ball.TryGetComponent(out BallFrost f) ? f.Amount : 0f);
                if (Only.Contains("Snowmen") && hole == 10 && (i == 130 || ball.IsIced && balls < 100))
                {
                    ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/snowman_{(ball.IsIced ? "iced" : "lob")}.png");
                    if (ball.IsIced) balls += 100;
                }
            }

            float want = hole == 1 ? 35f : hole == 4 ? 70f : 100f;
            Check($"Snowman volley, hole {hole}", health.CurrentHealth < full && Mathf.Abs(most - want) < 3f, $"{full - health.CurrentHealth:0.0} HP off a still ball, frost {most:0}, {gen.Obstacles.Sand.Count - drifts} drifts");

            // Beaten, its head rolls away from the ball into whatever is behind it, and leaves the ball alone.
            HealthController behind = Spawn(EnemyKind.LaserFlag, (Vector2)man.transform.position + Vector2.right * 2f);
            foreach (LobbedSnowball lob in FindObjectsOfType<LobbedSnowball>()) Destroy(lob.gameObject);
            typeof(PlantedEnemy).GetField("experience", Hidden).SetValue(man.GetComponent<PlantedEnemy>(), null); // a level-up would pause the test
            man.TakeDamage(1e6f, true);
            yield return Steps(60);
            Check($"Head rolls, hole {hole}", 5000f - behind.CurrentHealth > 29f, $"{5000f - behind.CurrentHealth:0.0} to the enemy behind");
            Destroy(behind.gameObject);
        }
    }

    private IEnumerator Penguins()
    {
        // Which holes have them.
        GameObject penguin = gen.Course.Prefab(EnemyKind.Penguin), goose = gen.Course.Prefab(EnemyKind.Goose), frostTee = gen.Course.Prefab(EnemyKind.FrostTee);
        int[] fights = new int[24], birds = new int[24], tees = new int[24];
        int geese = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            foreach (int hole in new[] { 1, 2, 4, 7, 10, 16, 20 })
            {
                Build(seed, hole);
                foreach (RoomController room in gen.Encounters)
                {
                    GameObject[] all = ((GameObject[][])typeof(RoomController).GetField("waves", Hidden).GetValue(room)).SelectMany(w => w).ToArray();
                    fights[hole] += all.Length;
                    birds[hole] += all.Count(e => e == penguin);
                    tees[hole] += all.Count(e => e == frostTee);
                    geese += all.Count(e => e == goose);
                }
            }

            yield return null;
        }

        Check("Penguin waves", birds[1] == 0 && geese == 0 && new[] { 2, 4, 7, 10, 16, 20 }.All(h => birds[h] > 0) && new[] { 1, 2, 4, 7, 10, 16, 20 }.All(h => tees[h] > 0),
              string.Join(", ", new[] { 1, 2, 4, 7, 10, 16, 20 }.Select(h => $"hole {h}: {birds[h]} and {tees[h]} frost tees of {fights[h]}")) + $", {geese} geese");

        HealthController health = ball.GetComponent<HealthController>();
        System.Type type = typeof(Penguin);
        string State(HealthController p) => type.GetField("state", Hidden).GetValue(p.GetComponent<Penguin>()).ToString();
        bool shots = Only.Contains("Penguins");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");

        // The ball leaves as it winds up, and a flag stands in its way: it must keep to its dots all the same.
        float worst = 0f, longest = 0f;
        int most = 0, done = 0;
        string ends = "";
        for (int seed = 1; seed <= 6; seed++)
        {
            Build(seed, 1);
            yield return Steps(3);
            Vector2 lane = Lane(5);
            ball.Teleport(gen.Layout.Rooms[gen.Layout.TeeRoom].allPositionsWithin.ToArrayOf().Where(Open).Select(LevelLayout.CellCenter)
                .Where(at => Mathf.Abs(at.x - lane.x) > 1.5f && Mathf.Abs(at.y - lane.y) > 0.5f && EnemyNav.IsClear(lane, at, 0.4f))
                .OrderByDescending(at => Vector2.Distance(at, lane)).First()); // a slanted shot, for proper bounces
            HealthController bird = Spawn(EnemyKind.Penguin, lane);
            int steps = 0;
            for (; steps < 300 && State(bird) != "WindingUp"; steps++) yield return new WaitForFixedUpdate();
            List<Vector2> path = new List<Vector2>(((SlidePath)type.GetField("path", Hidden).GetValue(bird.GetComponent<Penguin>())).Points);
            HealthController flag = Spawn(EnemyKind.LaserFlag, Vector2.MoveTowards(path[0], path[1], 1.5f));
            yield return Steps(5);
            if (shots && seed == 1) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/penguin_windup.png"); yield return Steps(2); }
            ball.Teleport(new Vector2(-50f, -50f));
            for (steps = 0; steps < 100 && State(bird) == "WindingUp"; steps++) yield return new WaitForFixedUpdate();
            for (steps = 0; steps < 400 && State(bird) == "Sliding"; steps++)
            {
                Vector2 at = bird.GetComponent<Rigidbody2D>().position;
                worst = Mathf.Max(worst, Enumerable.Range(1, path.Count - 1).Min(i => Vector2.Distance(at, Geometry.ClosestOnSegment(at, path[i - 1], path[i]))));
                yield return new WaitForFixedUpdate();
            }

            longest = Mathf.Max(longest, steps * Time.fixedDeltaTime);
            most = Mathf.Max(most, path.Count - 2);
            Vector2 stop = bird.transform.position;
            bool there = Vector2.Distance(stop, path[path.Count - 1]) < 0.1f && State(bird) == "Dizzy";
            for (steps = 0; steps < 200 && State(bird) == "Dizzy"; steps++) yield return new WaitForFixedUpdate();
            float dizzy = steps * Time.fixedDeltaTime;
            if (there && Mathf.Abs(dizzy - 1.2f) < 0.07f && bird.transform.rotation == Quaternion.identity) done++;
            else ends += $" seed {seed}: at {stop} for {path[path.Count - 1]}, dizzy {dizzy:0.00}";
            Destroy(bird.gameObject);
            Destroy(flag.gameObject);
        }

        Check("Penguin keeps to its dots", worst < 0.06f && most == 3 && done == 6, $"{worst:0.000} tiles off at most, up to {most} bounces, longest {longest:0.0} s, {done} of 6 ended dizzy where shown{ends}");

        // A still ball is hurt once per slide; then the dizzy bird goes down to a hit.
        Build(1, 7);
        yield return Steps(3);
        Vector2 spot = Lane(5);
        ball.Teleport(spot + Vector2.right * 3f);
        health.IsInvincible = false;
        float full = health.CurrentHealth;
        HealthController hitter = Spawn(EnemyKind.Penguin, spot);
        bool snapped = false;
        for (int i = 0; i < 500 && State(hitter) != "Dizzy"; i++)
        {
            if (shots && !snapped && State(hitter) == "Sliding") { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/penguin_slide.png"); snapped = true; }
            yield return new WaitForFixedUpdate();
        }

        float lost = full - health.CurrentHealth, scale = gen.SettingsFor(7).enemyDamageMultiplier * gen.Course.enemyDamage;
        Check("Penguin hits once a slide", Mathf.Abs(lost - 12f * scale) < 0.1f, $"{lost:0.0} HP, wanted {12f * scale:0.0}");
        if (shots) { ball.Teleport((Vector2)hitter.transform.position + Vector2.up * 1.5f); yield return Steps(12); ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/penguin_dizzy.png"); yield return Steps(2); }
        Destroy(hitter.gameObject);

        yield return Find(ObstacleKind.Crevasse, 13);
        if (found == null) yield break;
        ball.Teleport(TeeSpot());
        HealthController wet = Spawn(EnemyKind.Penguin, LevelLayout.CellCenter(found.Cells[found.Cells.Count / 2]));
        typeof(Penguin).GetField("experience", Hidden).SetValue(wet.GetComponent<Penguin>(), null); // a level-up would pause the test
        yield return Steps(5);
        Check("Penguins fall into crevasses", wet == null || wet.IsDead, "one put over the drop");
        yield return Steps(2);
        Check("Its dots go with it", GameObject.Find("Penguin Path") == null || !GameObject.Find("Penguin Path").GetComponentsInChildren<SpriteRenderer>().Any(d => d.enabled), "none left showing");
    }

    private IEnumerator FrostTees()
    {
        HealthController health = ball.GetComponent<HealthController>();
        bool shots = Only.Contains("FrostTees");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");

        // On snow: a dash of its usual length, one hit's frost, and a streak the ball slides on.
        Build(1, 1);
        yield return Steps(3);
        Vector2 lane = Lane(6);
        ball.Teleport(lane + Vector2.right * 1.9f);
        health.IsInvincible = false;
        TeeEnemy tee = Spawn(EnemyKind.FrostTee, lane).GetComponent<TeeEnemy>();
        bool dashed = false;
        tee.Dashed += (from, way) => dashed = true;
        FrostStreak streak = null;
        float frost = 0f;
        for (int i = 0; i < 100 && !dashed; i++) yield return new WaitForFixedUpdate();
        for (int i = 0; i < 25; i++)
        {
            yield return new WaitForFixedUpdate();
            frost = Mathf.Max(frost, ball.TryGetComponent(out BallFrost f) ? f.Amount : 0f);
        }

        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/frosttee_streak.png"); yield return Steps(2); }
        streak = FindObjectOfType<FrostStreak>();
        float ran = tee.transform.position.x - lane.x, length = streak != null ? streak.GetComponent<BoxCollider2D>().size.x : 0f;
        Destroy(tee.gameObject);
        ball.Teleport(lane + Vector2.right * 0.5f);
        yield return Steps(2);
        float onStreak = ball.SurfaceDragMultiplier;
        int life = 27;
        for (; life < 300 && streak != null; life++) yield return new WaitForFixedUpdate();
        yield return Steps(2);
        Check("Frost Tee dash", Mathf.Abs(ran - 1.8f) < 0.35f && Mathf.Abs(frost - 15f) < 0.1f, $"ran {ran:0.00} tiles on snow, {frost:0} frost");
        Check("Frost streak", length == 4f && Mathf.Abs(onStreak / ball.SurfaceDragMultiplier - 0.25f) < 0.01f && Mathf.Abs(life * 0.02f - 4f) < 0.15f,
              $"{length} tiles, drag x{onStreak} against x{ball.SurfaceDragMultiplier}, {life * 0.02f:0.0} s");

        // On ice: it can't stop, and a wall stuns it.
        Vector2Int right = Vector2Int.right;
        Vector2Int? open = null, wall = null;
        bool Clear(Vector2Int c, int n) => Enumerable.Range(0, n).All(i => gen.Obstacles.Ice.Contains(c + right * i) && Open(c + right * i))
            && !gen.Encounters.Any(r => gen.Layout.Rooms[r.Index].Contains(c));
        ball.Teleport(new Vector2(-50f, -50f)); // as in Find
        for (int seed = 1; seed < 60 && (open == null || wall == null); seed++)
        {
            Build(seed, 7);
            yield return Steps(2);
            Vector2Int? a = gen.Obstacles.Ice.Where(c => Clear(c, 7)).Cast<Vector2Int?>().FirstOrDefault();
            Vector2Int? b = gen.Obstacles.Ice.Where(c => Clear(c, 4) && !gen.Layout.IsFloor(c + right * 4)).Cast<Vector2Int?>().FirstOrDefault();
            if (a == null || b == null) continue;
            open = a;
            wall = b;
        }

        if (open == null) { Check("Find ice rows", false, "none"); yield break; }
        string log = "";
        float[] went = new float[2];
        bool[] stunned = new bool[2], slid = new bool[2];
        bool easier = false, usual = true;
        float reach = 0f;
        PlayerDamage bowl = ball.GetComponentInChildren<PlayerDamage>();
        for (int k = 0; k < 2; k++)
        {
            Vector2 from = LevelLayout.CellCenter(k == 0 ? open.Value : wall.Value);
            ball.Teleport(from + Vector2.right * 1.9f);
            TeeEnemy slider = Spawn(EnemyKind.FrostTee, from).GetComponent<TeeEnemy>();
            bool gone = false;
            slider.Dashed += (at, way) => gone = true;
            for (int i = 0; i < 100 && !gone; i++) yield return new WaitForFixedUpdate();
            ball.Teleport(new Vector2(-50f, -50f)); // out of its way
            for (int i = 0; i < 60; i++)
            {
                yield return new WaitForFixedUpdate();
                slid[k] |= slider.IsSliding;
                ball.Body.velocity = Vector2.up * (EnemyDifficulty.BowlThroughSpeed - 1.5f);
                if (slider.IsSliding) easier |= bowl.Overpowers(slider.GetComponent<HealthController>());
                else usual &= !bowl.Overpowers(slider.GetComponent<HealthController>());
                if (!stunned[k] && EnemyStatus.IsFrozenNow(slider) && shots)
                {
                    ball.Teleport(from);
                    yield return Steps(8);
                    ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/frosttee_stun.png");
                    yield return Steps(2);
                    ball.Teleport(new Vector2(-50f, -50f));
                }

                stunned[k] |= EnemyStatus.IsFrozenNow(slider);
                went[k] = Mathf.Max(went[k], slider.transform.position.x - from.x);
            }

            BoxCollider2D box = FindObjectsOfType<FrostStreak>().Select(f => f.GetComponent<BoxCollider2D>()).OrderBy(f => Vector2.Distance(f.transform.position, from)).FirstOrDefault();
            if (k == 1 && box != null) reach = box.bounds.max.x - (wall.Value.x + 4);
            if (k == 1) Check("A wall cuts the streak short", box != null && box.size.x < 4f && reach < 0.05f, $"{(box != null ? box.size.x : 0f):0.0} tiles, ends {-reach:0.00} before the wall");
            log += $"{(k == 0 ? "open ice" : "a wall")}: {went[k]:0.0} tiles, stunned {stunned[k]}; ";
            Destroy(slider.gameObject);
        }

        Check("Tees slide on ice", slid[0] && !stunned[0] && went[0] > 4f && slid[1] && stunned[1], log);

        Check("Easier to bowl through while sliding", easier && usual, $"at 1.5 u/s under the usual speed: sliding {easier}, otherwise {!usual}");

        // Round a crevasse, not into it.
        yield return Find(ObstacleKind.Crevasse, 13, o => LowSide(o) != null);
        if (found == null) yield break;
        Vector2Int step = found.Direction.x != 0 ? Vector2Int.up : Vector2Int.right, low = LowSide(found).Value;
        ball.Teleport(LevelLayout.CellCenter(low + step * 2));
        HealthController walker = Spawn(EnemyKind.FrostTee, LevelLayout.CellCenter(low - step));
        float closest = 99f;
        int steps = 0;
        for (; steps < 2000 && walker != null && !walker.IsDead && closest > 1.9f; steps++)
        {
            yield return new WaitForFixedUpdate();
            if (walker != null) closest = Vector2.Distance(walker.transform.position, ball.Body.position);
        }

        Check("A tee goes round by the bridge", walker != null && !walker.IsDead && closest <= 1.9f, $"got within {closest:0.0} in {steps * 0.02f:0.0} s");
        if (walker != null) Destroy(walker.gameObject);
    }

    private IEnumerator Sweepers()
    {
        // Which holes have them: one a wave at most, never alone, in place of the Umbrella Caddie.
        GameObject prefab = gen.Course.Prefab(EnemyKind.CurlingSweeper), umbrella = gen.Course.Prefab(EnemyKind.UmbrellaCaddie);
        int[] holes = { 2, 4, 7, 10, 16, 20 }, met = new int[24];
        bool fair = true;
        for (int seed = 1; seed <= 6; seed++)
        {
            foreach (int hole in holes)
            {
                Build(seed, hole);
                foreach (GameObject[] wave in gen.Encounters.SelectMany(r => (GameObject[][])typeof(RoomController).GetField("waves", Hidden).GetValue(r)))
                {
                    int n = wave.Count(e => e == prefab);
                    met[hole] += n;
                    fair &= n <= 1 && (n == 0 || wave.Length > 1) && !wave.Contains(umbrella);
                }
            }

            yield return null;
        }

        Check("Sweeper waves", fair && met[2] == 0 && holes.Skip(1).All(h => met[h] > 0), string.Join(", ", holes.Select(h => $"hole {h}: {met[h]}")) + $", rules kept {fair}");

        bool shots = Only.Contains("Sweepers");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");
        HealthController health = ball.GetComponent<HealthController>();
        Vector2 away = new Vector2(-50f, -50f);
        Vector2 lane = Vector2.zero;
        ball.Teleport(away); // as in Find
        for (int seed = 1; seed < 60 && lane == Vector2.zero; seed++)
        {
            Build(seed, 4);
            yield return Steps(2);
            try { lane = Lane(9); } catch (System.Exception) { }
        }

        if (lane == Vector2.zero) { Check("Find a long lane", false, "none"); yield break; }
        ball.SetFrozen(false);

        // Its lane carries a dashing tee twice as far; a plain streak doesn't.
        FrostTee art = FrostTeePrefab();
        float[] ran = new float[2];
        for (int k = 0; k < 2; k++)
        {
            ball.Teleport(lane + Vector2.right * 1.9f);
            TeeEnemy tee = Spawn(EnemyKind.FrostTee, lane).GetComponent<TeeEnemy>();
            if (k == 1) FrostStreak.Create(Field<Transform>("holeRoot"), lane, Vector2.right, 6, StreakArt(art), 4f, true);
            bool dashed = false;
            float start = 0f;
            tee.Dashed += (from, way) => { if (!dashed) start = from.x; dashed = true; };
            for (int i = 0; i < 100 && !dashed; i++) yield return new WaitForFixedUpdate();
            ball.Teleport(away);
            for (int i = 0; i < 25; i++)
            {
                yield return new WaitForFixedUpdate();
                if (tee.IsDashing) ran[k] = Mathf.Max(ran[k], tee.transform.position.x - start); // not the steps it takes as it turns
            }

            Destroy(tee.gameObject);
            foreach (FrostStreak old in FindObjectsOfType<FrostStreak>()) Destroy(old.gameObject);
            yield return Steps(2);
        }

        Check("A lane carries a tee twice as far", Mathf.Abs(ran[1] / ran[0] - 2f) < 0.2f, $"{ran[0]:0.00} tiles, {ran[1]:0.00} down a lane");

        // Lanes start at the tee, or at its own feet with no tee about.
        System.Type type = typeof(CurlingSweeper);
        void Set(HealthController who, string field, float value) => type.GetField(field, Hidden).SetValue(who.GetComponent<CurlingSweeper>(), value);
        string log = "";
        bool right = true;
        for (int k = 0; k < 2; k++)
        {
            ball.Teleport(lane + Vector2.right * 6f);
            health.IsInvincible = false;
            HealthController sweeper = Spawn(EnemyKind.CurlingSweeper, lane);
            Set(sweeper, "stoneTimer", 99f);
            HealthController tee = k == 1 ? Spawn(EnemyKind.FrostTee, lane + Vector2.right * 2f) : null;
            if (tee != null) tee.GetComponent<TeeEnemy>().enabled = false; // stands still
            FrostStreak swept = null;
            int steps = 0;
            for (; steps < 300 && swept == null; steps++) { yield return new WaitForFixedUpdate(); swept = FindObjectOfType<FrostStreak>(); }
            float off = swept == null ? 99f : Vector2.Distance(swept.transform.position, tee != null ? (Vector2)tee.transform.position : (Vector2)sweeper.transform.position + Vector2.up * 0.35f);
            float size = swept == null ? 0f : swept.GetComponent<BoxCollider2D>().size.x;
            log += $"{(k == 0 ? "alone" : "with a tee")}: {size} tiles after {steps * 0.02f:0.0} s, {off:0.00} off its start; ";
            right &= size == 6f && off < 0.1f;
            yield return Steps(15);
            if (shots && k == 1) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/sweeper_lane.png"); yield return Steps(2); }
            Destroy(sweeper.gameObject);
            if (tee != null) Destroy(tee.gameObject);
            if (swept != null) Destroy(swept.gameObject);
            yield return Steps(2);
        }

        Check("Sweeps lanes from tees", right, log);

        // A stone: one hit, then it stays. Four throws leave three.
        ball.Teleport(lane + Vector2.right * 5.5f);
        HealthController thrower = Spawn(EnemyKind.CurlingSweeper, lane);
        Set(thrower, "laneTimer", 9999f);
        Set(thrower, "stoneTimer", 0f);
        yield return Steps(15);
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/sweeper_push.png"); yield return Steps(2); }
        float full = health.CurrentHealth, scale = gen.SettingsFor(4).enemyDamageMultiplier * gen.Course.enemyDamage;
        yield return Steps(150);
        CurlingStone stone = FindObjectOfType<CurlingStone>();
        float hurt = full - health.CurrentHealth;
        Check("A stone hits once and stays", stone != null && stone.GetComponent<Collider2D>().enabled && Mathf.Abs(hurt - 8f * scale) < 0.5f, $"{hurt:0.0} HP, wanted {8f * scale:0.0}, stone there {stone != null}");
        for (int i = 0; i < 3; i++)
        {
            type.GetField("aim", Hidden).SetValue(thrower.GetComponent<CurlingSweeper>(), Vector2.right);
            type.GetMethod("PushStone", Hidden).Invoke(thrower.GetComponent<CurlingSweeper>(), null); // the first stone may be in its way
            yield return Steps(100);
        }

        int left = FindObjectsOfType<CurlingStone>().Length;
        Check("At most three stones", left == 3, $"{left} after four throws");
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/sweeper_stones.png"); yield return Steps(2); }

        // It backs off from a ball that comes close.
        Destroy(thrower.gameObject);
        foreach (CurlingStone old in FindObjectsOfType<CurlingStone>()) Destroy(old.gameObject);
        yield return Steps(2);
        HealthController shy = Spawn(EnemyKind.CurlingSweeper, lane + Vector2.right * 3f);
        Set(shy, "laneTimer", 9999f);
        Set(shy, "stoneTimer", 9999f);
        ball.Teleport(lane + Vector2.right * 1f);
        yield return Steps(120);
        float gap = Vector2.Distance(shy.transform.position, ball.Body.position);
        Check("Backs away from the ball", gap > 4f, $"2.0 tiles, then {gap:0.0} after 2.4 s");
        Destroy(shy.gameObject);

        // At rest: a slow ball bounces off, a fast one launches it into the enemy behind.
        Sprite[] look = (Sprite[])type.GetField("stoneFrames", Hidden).GetValue(prefab.GetComponent<CurlingSweeper>());
        Sprite[] dust = (Sprite[])type.GetField("dustFrames", Hidden).GetValue(prefab.GetComponent<CurlingSweeper>());
        CurlingStone Stone(Vector2 at, Vector2 velocity) => CurlingStone.Create(Field<Transform>("holeRoot"), at, velocity, ball, 8f, 40f, look, dust);
        ball.Teleport(lane);
        CurlingStone rest = Stone(lane + Vector2.right * 1.5f, Vector2.zero);
        HealthController target = Spawn(EnemyKind.Snowman, lane + Vector2.right * 5f);
        target.GetComponent<Snowman>().enabled = false;
        yield return Steps(3);
        bool solid = rest.GetComponent<Collider2D>().enabled;
        ball.Body.velocity = Vector2.right * 5f;
        yield return Steps(25);
        float moved = Vector2.Distance(rest.transform.position, lane + Vector2.right * 1.5f), turned = ball.Body.velocity.x;
        Check("A slow ball bounces off a stone", solid && moved < 0.01f && turned <= 0f, $"solid {solid}, moved {moved:0.00}, ball vx {turned:0.0}");
        ball.Teleport(lane);
        yield return Steps(2);
        float before = target.CurrentHealth;
        ball.Body.velocity = Vector2.right * 9f;
        yield return Steps(75);
        float went = rest != null ? rest.transform.position.x - lane.x - 1.5f : 0f, dealt = before - target.CurrentHealth;
        Check("A fast ball launches it", dealt > 39f && dealt < 41f, $"{dealt:0.0} to the enemy behind, wanted 40.0; the stone ended {went:0.0} tiles on");
        Destroy(target.gameObject);
        if (rest != null) Destroy(rest.gameObject);
        yield return Steps(2);

        // On its way in: a ball rolling fast at it sends it back unhurt.
        ball.Teleport(lane);
        CurlingStone incoming = Stone(lane + Vector2.right * 5f, Vector2.left * 8f);
        yield return Steps(1);
        full = health.CurrentHealth;
        ball.Body.velocity = Vector2.right * 9f;
        yield return Steps(40);
        Check("A fast ball sends an incoming stone back", health.CurrentHealth == full && incoming.transform.position.x > lane.x + 3.5f, $"lost {full - health.CurrentHealth:0.0} HP, stone at {incoming.transform.position.x - lane.x:0.0}");
        Destroy(incoming.gameObject);

        // A crevasse swallows stones and stops lanes.
        yield return Find(ObstacleKind.Crevasse, 13, o => LowSide(o) != null);
        if (found == null) yield break;
        Vector2 across = found.Direction.x != 0 ? Vector2.up : Vector2.right, side = LevelLayout.CellCenter(LowSide(found).Value - Vector2Int.RoundToInt(across));
        CurlingStone lost = Stone(side, across * 8f);
        FrostStreak.Create(Field<Transform>("holeRoot"), side - across * 0.4f, across, 6, StreakArt(art), 4f, true);
        yield return Steps(40);
        Check("A crevasse swallows stones and stops lanes", lost == null && FindObjectOfType<FrostStreak>() == null, $"stone gone {lost == null}, lane {FindObjectOfType<FrostStreak>() != null}");
    }

    private IEnumerator Wisps()
    {
        // Which holes have them. The ball waits off the map, clear of the holes' water.
        ball.Teleport(new Vector2(-50f, -50f));
        GameObject prefab = gen.Course.Prefab(EnemyKind.IceWisp);
        int[] holes = { 1, 2, 4, 7, 10, 16, 20 }, met = new int[24];
        for (int seed = 1; seed <= 6; seed++)
        {
            foreach (int hole in holes)
            {
                Build(seed, hole);
                met[hole] += gen.Encounters.SelectMany(r => (GameObject[][])typeof(RoomController).GetField("waves", Hidden).GetValue(r)).Sum(w => w.Count(e => e == prefab));
            }

            yield return null;
        }

        Check("Wisp waves", prefab != null && holes.All(h => (h < 7) == (met[h] == 0)), string.Join(", ", holes.Select(h => $"hole {h}: {met[h]}")));

        bool shots = Only.Contains("Wisps");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");
        System.Type type = typeof(IceWisp);
        float Frosted() => ball.TryGetComponent(out BallFrost f) ? f.Amount : 0f;
        float LastFrost() => ball.TryGetComponent(out BallFrost f) ? (float)typeof(BallFrost).GetField("drainAt", Hidden).GetValue(f) : 0f;
        float Gap(HealthController w) => Vector2.Distance(w.GetComponent<Rigidbody2D>().position, ball.Body.position);
        IEnumerator Fresh()
        {
            ball.Teleport(new Vector2(-50f, -50f)); // as in Find
            Build(1, 7);
            yield return Steps(3);
            ball.Teleport(Lane(5));
            BallFrost.Clear(ball);
        }

        // A still ball: frost in the aura, none outside it. A second wisp adds nothing on top.
        yield return Fresh();
        Vector2 lane = ball.Body.position;
        HealthController one = Spawn(EnemyKind.IceWisp, lane + Vector2.right * 2.2f);
        int inside = 0, outside = 0, wrong = 0;
        for (int i = 0; i < 300; i++)
        {
            float gap = Gap(one), before = LastFrost();
            yield return new WaitForFixedUpdate();
            bool gained = LastFrost() > before; // not the amount: draining can cancel a step's gain
            if (gap <= 1.49f) inside++;
            if (gap >= 1.51f) outside++;
            if (gained ? gap >= 1.51f : gap <= 1.49f && !ball.IsIced) wrong++;
        }

        Check("Wisp aura", inside > 0 && outside > 0 && wrong == 0, $"{inside} steps inside, {outside} outside, {wrong} wrong");
        HealthController two = Spawn(EnemyKind.IceWisp, lane + Vector2.right * 1.2f);
        BallFrost.Clear(ball);
        yield return Steps(1);
        int both = 0;
        float most = 0f;
        for (int i = 0; i < 300; i++)
        {
            if (Gap(one) <= 1.49f && Gap(two) <= 1.49f) both++;
            float before = Frosted();
            yield return new WaitForFixedUpdate();
            most = Mathf.Max(most, Frosted() - before);
        }

        Check("Wisps don't stack", both > 0 && most < 0.41f, $"{both} steps with both in range, {most:0.00} frost a step at most");
        Destroy(one.gameObject);
        Destroy(two.gameObject);

        // The ball stops on its far side from where it was heading: it goes round, not through, a resting ball.
        yield return Fresh();
        HealthController passed = Spawn(EnemyKind.IceWisp, lane + Vector2.right * 1.5f);
        yield return Steps(20);
        ball.Teleport(lane + Vector2.right * 4f); // the lane is clear for 5
        Vector2 rest = ball.Body.position;
        float nearest = 9f;
        for (int i = 0; i < 400; i++)
        {
            yield return new WaitForFixedUpdate();
            nearest = Mathf.Min(nearest, Gap(passed));
        }

        Check("Wisp leaves a resting ball be", Vector2.Distance(rest, ball.Body.position) < 0.01f && nearest > 0.8f,
              $"ball moved {Vector2.Distance(rest, ball.Body.position):0.00}, nearest {nearest:0.00}");
        Destroy(passed.gameObject);

        // It blinks from a fast ball, and can be hit while it's spent.
        yield return Fresh();
        HealthController blinker = Spawn(EnemyKind.IceWisp, ball.Body.position + Vector2.right * 3f);
        yield return Steps(2);
        Vector2 was = blinker.transform.position;
        Roll(was + Vector2.left * 3f, Vector2.right * 20f);
        yield return Steps(3);
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/wisp_blink.png"); yield return Steps(2); }
        yield return Steps(12);
        Vector2 now = blinker.transform.position;
        Sprite[] spent = (Sprite[])type.GetField("spentFrames", Hidden).GetValue(blinker.GetComponent<IceWisp>());
        bool looksSpent = spent.Contains(blinker.GetComponent<SpriteRenderer>().sprite);
        Check("Wisp blinks", blinker.CurrentHealth == 5000f && Vector2.Distance(was, now) > 1.2f && looksSpent,
              $"moved {Vector2.Distance(was, now):0.0}, lost {5000f - blinker.CurrentHealth:0}, spent frames {looksSpent}");
        if (shots) { ball.Teleport(lane); yield return Steps(10); ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/wisp_spent.png"); yield return Steps(2); }
        now = blinker.transform.position;
        Vector2 back = (lane - now).normalized;
        Roll(now + back * 1.5f, -back * 20f);
        yield return Steps(15);
        Check("A second shot hits it", blinker.CurrentHealth < 5000f, $"{5000f - blinker.CurrentHealth:0} off");
        Destroy(blinker.gameObject);

        // Stunned, it takes the hit.
        yield return Fresh();
        HealthController dazed = Spawn(EnemyKind.IceWisp, ball.Body.position + Vector2.right * 3f);
        EnemyStatus.Of(dazed).Daze(3f);
        yield return Steps(2);
        was = dazed.transform.position;
        Roll(was + Vector2.left * 3f, Vector2.right * 20f);
        yield return Steps(15);
        Check("A stunned wisp doesn't blink", dazed.CurrentHealth < 5000f && Vector2.Distance(was, dazed.transform.position) < 0.01f, $"{5000f - dazed.CurrentHealth:0} off");
        Destroy(dazed.gameObject);

        // Patches: ice for the ball, never on anything solid or wet, left behind when it dies and gone in time.
        bool Bad(IcePatch p) => Physics2D.OverlapCircle(p.transform.position, 0.4f, Geometry.WallFilter.layerMask) != null
                                || gen.Obstacles.Water.Contains(Vector2Int.FloorToInt(p.transform.position));
        yield return Fresh();
        HealthController painter = Spawn(EnemyKind.IceWisp, ball.Body.position + Vector2.right * 2f);
        yield return Steps(150);
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/wisp_drift.png"); yield return Steps(2); }
        yield return Steps(100);
        IcePatch[] patches = FindObjectsOfType<IcePatch>();
        type.GetField("experience", Hidden).SetValue(painter.GetComponent<IceWisp>(), null); // a level-up would pause the test
        painter.TakeDamage(1e6f, true);
        ball.Teleport(patches.Length > 0 ? (Vector2)patches[0].transform.position : lane);
        yield return Steps(3);
        Check("Wisp patches are ice", patches.Length >= 3 && !patches.Any(Bad) && ball.SurfaceDragMultiplier < 0.5f, // ice on rough is a bit slower
              $"{patches.Length} patches, {patches.Count(Bad)} badly placed, drag x{ball.SurfaceDragMultiplier}");
        Check("Wisp dies, ice stays", !painter.gameObject.activeSelf && FindObjectsOfType<IcePatch>().Length > 0, $"{FindObjectsOfType<IcePatch>().Length} left");
        yield return Steps(420);
        Check("Patches melt", FindObjectsOfType<IcePatch>().Length == 0, $"{FindObjectsOfType<IcePatch>().Length} left after 8 s");

        // The ball far outside its room: it gets as close as the room lets it.
        yield return Fresh();
        ball.Teleport(new Vector2(-50f, -50f));
        RoomController room = gen.Encounters.First();
        HealthController kept = Spawn(EnemyKind.IceWisp, room.Rect.center);
        kept.GetComponent<IceWisp>().Room = room;
        float outBy = 0f;
        for (int i = 0; i < 400; i++)
        {
            yield return new WaitForFixedUpdate();
            Vector2 at = kept.transform.position;
            outBy = Mathf.Max(outBy, room.Rect.xMin + 0.5f - at.x, at.x - room.Rect.xMax + 0.5f, room.Rect.yMin + 0.5f - at.y, at.y - room.Rect.yMax + 0.5f);
        }

        patches = FindObjectsOfType<IcePatch>();
        Check("Wisp stays in its room", outBy < 0.01f && !patches.Any(Bad), $"{outBy:0.00} past the margin, {patches.Count(Bad)} of {patches.Length} patches badly placed");
        Destroy(kept.gameObject);

        yield return Find(ObstacleKind.Crevasse, 13);
        if (found == null) yield break;
        ball.Teleport(TeeSpot());
        Vector2 drop = LevelLayout.CellCenter(found.Cells[found.Cells.Count / 2]);
        HealthController over = Spawn(EnemyKind.IceWisp, drop);
        yield return Steps(150);
        patches = FindObjectsOfType<IcePatch>();
        Check("Wisps cross crevasses", over != null && !over.IsDead && Vector2.Distance(over.transform.position, drop) > 1f && !patches.Any(Bad),
              $"{(over != null ? Vector2.Distance(over.transform.position, drop) : 0f):0.0} tiles from over the drop, {patches.Count(Bad)} of {patches.Length} patches badly placed");
        if (over != null) Destroy(over.gameObject);
        BallFrost.Clear(ball);
    }

    private IEnumerator Yetis()
    {
        // Which holes have them. The ball waits off the map, clear of the holes' water.
        ball.Teleport(new Vector2(-50f, -50f));
        GameObject prefab = gen.Course.Prefab(EnemyKind.Yeti);
        int[] holes = { 1, 2, 4, 7, 10, 16, 20 }, met = new int[24];
        int twice = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            foreach (int hole in holes)
            {
                Build(seed, hole);
                foreach (GameObject[] wave in gen.Encounters.SelectMany(r => (GameObject[][])typeof(RoomController).GetField("waves", Hidden).GetValue(r)))
                {
                    int count = wave.Count(e => e == prefab);
                    met[hole] += count;
                    if (count > 1) twice++;
                }
            }

            yield return null;
        }

        Check("Yeti waves", prefab != null && twice == 0 && holes.All(h => (h < 10) == (met[h] == 0)),
              string.Join(", ", holes.Select(h => $"hole {h}: {met[h]}")) + $", {twice} waves with two");

        bool shots = Only.Contains("Yetis");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");
        HealthController health = ball.GetComponent<HealthController>();
        System.Type type = typeof(Yeti);
        T Get<T>(HealthController y, string name) => (T)type.GetField(name, Hidden).GetValue(y.GetComponent<Yeti>());
        string State(HealthController y) => Get<object>(y, "state").ToString();
        void Ready(HealthController y) => type.GetField("since", Hidden).SetValue(y.GetComponent<Yeti>(), 10f);
        float Frosted() => ball.TryGetComponent(out BallFrost f) ? f.Amount : 0f;
        Vector2 lane = Vector2.zero;
        HealthController yeti = null;
        IEnumerator Shot(string name)
        {
            if (!shots) yield break;
            ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/yeti_{name}.png");
            yield return Steps(2);
        }

        // A fresh hole 1, the ball still, and a Yeti three tiles to its right that starts to pound at once.
        IEnumerator Wind()
        {
            if (yeti != null) Destroy(yeti.gameObject);
            ball.Teleport(new Vector2(-50f, -50f)); // as in Find
            Build(1, 1);
            yield return Steps(3);
            ball.Teleport(lane = Lane(5));
            BallFrost.Clear(ball);
            yeti = Spawn(EnemyKind.Yeti, lane + Vector2.right * 3f);
            yield return Steps(1);
            Ready(yeti);
            yield return Steps(2);
        }

        float scale = 0f;
        IEnumerator Slam(System.Action place, string name, bool hurts)
        {
            yield return Wind();
            bool wound = State(yeti) == "PoundWindup";
            if (name == "") { yield return Steps(shots ? 20 : 0); yield return Shot("windup"); }
            place();
            health.IsInvincible = false;
            float full = health.CurrentHealth;
            for (int i = 0; i < 80 && State(yeti) == "PoundWindup"; i++) yield return new WaitForFixedUpdate();
            yield return Steps(20);
            if (name == "") yield return Shot("ring");
            yield return Steps(15);
            float lost = full - health.CurrentHealth, want = hurts ? 15f * scale : 0f;
            Check("Yeti ring " + (name == "" ? "hits a still ball once" : name),
                  wound && Mathf.Abs(lost - want) < 0.1f && Mathf.Abs(Frosted() - (hurts ? 40f : 0f)) < 0.1f,
                  $"{lost:0.0} HP, wanted {want:0.0}, frost {Frosted():0}");
            if (name == "") yield return Shot("recover");
        }

        scale = gen.SettingsFor(1).enemyDamageMultiplier * gen.Course.enemyDamage;
        yield return Slam(() => { }, "", true);
        yield return Slam(() => ball.Teleport((Vector2)yeti.transform.position + Get<Vector2>(yeti, "gap") * 2f), "misses in the gap", false);
        yield return Slam(() => ball.Teleport(gen.Layout.Rooms[gen.Layout.TeeRoom].allPositionsWithin.ToArrayOf().Where(Open).Select(LevelLayout.CellCenter)
            .First(at => Vector2.Distance(at, yeti.transform.position) > 4.2f && EnemyNav.IsClear(yeti.transform.position, at, 0f))), "stops short of 4.2 tiles", false);
        yield return Slam(() => RottenLog.Create(Field<Transform>("holeRoot"), Vector2.Lerp(ball.Body.position, yeti.transform.position, 0.5f), false, 1,
            gen.ArtFrames("IceBlock"), gen.ArtFrames("IceChips")), "is stopped by an ice block", false);

        yield return Wind();
        float nearest = 180f;
        for (int i = 0; i < 100; i++)
        {
            Vector2 way = (Vector2)type.GetMethod("PickGap", Hidden).Invoke(yeti.GetComponent<Yeti>(), null);
            nearest = Mathf.Min(nearest, Vector2.Angle(way, ball.Body.position - (Vector2)yeti.transform.position));
        }

        Check("Yeti gap is off the ball", nearest > 39f, $"{nearest:0} degrees from the ball at nearest, 100 picks");

        EnemyStatus.Of(yeti).Daze(3f);
        yield return Steps(2);
        Check("A daze stops the Yeti's wind-up", State(yeti) == "Walking" && !Get<SpriteRenderer>(yeti, "warn").enabled, State(yeti));

        // Ball hits during a wind-up from the front and from behind, and from the front once it's winded.
        // Each three times, keeping the lowest: any ball hit can be a critical one.
        float[] dealt = { 1e6f, 1e6f, 1e6f };
        for (int k = 0; k < 9; k++)
        {
            int i = k % 3;
            yield return Wind();
            if (i == 2) yield return Steps(90); // the slam and its ring
            Vector2 side = i == 1 ? Vector2.right : Vector2.left;
            float before = yeti.CurrentHealth;
            Roll((Vector2)yeti.transform.position + side * 1.3f, -side * 10f);
            yield return Steps(12);
            dealt[i] = Mathf.Min(dealt[i], before - yeti.CurrentHealth);
        }

        Check("Yeti takes half from the front while winding up",
              dealt[1] > 0f && Mathf.Abs(dealt[0] / dealt[1] - 0.5f) < 0.08f && Mathf.Abs(dealt[2] / dealt[1] - 1f) < 0.12f,
              $"front {dealt[0]:0}, behind {dealt[1]:0}, winded from the front {dealt[2]:0}");
        Destroy(yeti.gameObject);

        // A room outside every fight with space for four ice blocks and a Yeti four tiles from one.
        List<Vector2Int> cells = new List<Vector2Int>();
        Vector2Int from = default;
        for (int seed = 1; seed < 80 && cells.Count < 4; seed++)
        {
            ball.Teleport(new Vector2(-50f, -50f));
            Build(seed, 1);
            yield return Steps(2);
            for (int r = 0; r < gen.Layout.Rooms.Count && cells.Count < 4; r++)
            {
                if (gen.Encounters.Any(e => e.Index == r)) continue;
                RectInt rect = gen.Layout.Rooms[r];
                cells.Clear();
                foreach (Vector2Int c in rect.allPositionsWithin)
                {
                    if (cells.Any(o => Mathf.Abs(o.x - c.x) < 2 && Mathf.Abs(o.y - c.y) < 2)) continue;
                    RottenLog probe = gen.TryAddIceBlock(c, c);
                    if (probe == null) continue;
                    probe.Shatter(); // frees the cell; before Destroy, which switches its collider off
                    Destroy(probe.gameObject);
                    cells.Add(c);
                }

                if (cells.Count < 4) continue;
                Vector2 first = LevelLayout.CellCenter(cells[0]);
                Vector2Int? stand = rect.allPositionsWithin.ToArrayOf().Where(c => Open(c) && !gen.Obstacles.Used.Contains(c)
                    && Vector2.Distance(LevelLayout.CellCenter(c), first) > 3.8f && cells.All(o => Vector2.Distance(o, c) > 1.5f) && EnemyNav.IsClear(LevelLayout.CellCenter(c), first, 0f))
                    .Select(c => (Vector2Int?)c).FirstOrDefault();
                if (stand == null) cells.Clear();
                else from = stand.Value;
            }
        }

        Check("Room for Yeti blocks", cells.Count >= 4, $"{cells.Count} cells");
        if (cells.Count < 4) yield break;
        yield return Steps(2);
        Vector2 spot = LevelLayout.CellCenter(cells[0]);
        bool legal = Enumerable.Range(-1, 3).All(x => Enumerable.Range(-1, 3).All(y => Open(cells[0] + new Vector2Int(x, y))
            && !gen.Obstacles.Used.Contains(cells[0] + new Vector2Int(x, y))
            && gen.Layout.RoomAt(cells[0] + new Vector2Int(x, y)) == gen.Layout.RoomAt(from)));
        List<RottenLog> Standing() => Get<List<RottenLog>>(yeti, "blocks");

        // A real throw at a still ball, then one where the ball has left while the block is in the air.
        for (int i = 0; i < 2; i++)
        {
            ball.Teleport(spot);
            BallFrost.Clear(ball);
            yeti = Spawn(EnemyKind.Yeti, LevelLayout.CellCenter(from));
            yield return Steps(1);
            health.IsInvincible = false;
            float full = health.CurrentHealth;
            Ready(yeti);
            for (int s = 0; s < 80 && State(yeti) != "Thrown"; s++) yield return new WaitForFixedUpdate();
            yield return Steps(25);
            if (i == 1)
            {
                yield return Shot("throw");
                ball.Teleport(new Vector2(-50f, -50f));
            }

            yield return Steps(40);
            if (i == 0)
            {
                float lost = full - health.CurrentHealth, want = 10f * scale;
                Check("A block on the ball", Mathf.Abs(lost - want) < 0.1f && Frosted() == 0f && Standing().Count == 0,
                      $"{lost:0.0} HP, wanted {want:0.0}, frost {Frosted():0}, {Standing().Count} standing");
                Destroy(yeti.gameObject);
            }
        }

        EnemyStatus.Of(yeti).Daze(100f);
        bool landed = Standing().Count == 1 && legal && gen.Obstacles.Used.Contains(cells[0]);
        RottenLog block = landed ? Standing()[0] : null;
        Check("A block lands and stands", landed && block.name == "Ice Block" && Vector2.Distance(block.transform.position, spot) < 0.01f,
              $"{Standing().Count} standing, legal cell {legal}");
        if (!landed) yield break;
        ball.Teleport(spot + Vector2.left * 1.5f);
        yield return Steps(shots ? 40 : 5); // the camera's way there
        yield return Shot("block");
        for (int i = 0; i < 2; i++)
        {
            Roll(spot + Vector2.left, Vector2.right * 10f);
            yield return Steps(10);
        }

        Check("Two hits break it", !block.GetComponent<Collider2D>().enabled && !gen.Obstacles.Used.Contains(cells[0]) && Standing().Count == 0,
              $"solid {block.GetComponent<Collider2D>().enabled}, cell used {gen.Obstacles.Used.Contains(cells[0])}");

        ball.Teleport(new Vector2(-50f, -50f));
        yeti.transform.position = yeti.GetComponent<Rigidbody2D>().position = LevelLayout.CellCenter(from); // off the cells
        yield return Steps(2);
        MethodInfo land = type.GetMethod("Land", Hidden);
        RottenLog oldest = null;
        int most = 0;
        for (int i = 0; i < 4; i++)
        {
            land.Invoke(yeti.GetComponent<Yeti>(), new object[] { LevelLayout.CellCenter(cells[i]) });
            if (i == 0 && Standing().Count > 0) oldest = Standing()[0];
            most = Mathf.Max(most, Standing().Count);
        }

        Check("At most three blocks", most == 3 && Standing().Count == 3 && oldest != null && !oldest.GetComponent<Collider2D>().enabled
              && !gen.Obstacles.Used.Contains(cells[0]), $"{most} at most, {Standing().Count} now");
        Destroy(yeti.gameObject);

        yield return Find(ObstacleKind.Crevasse, 13);
        if (found == null) yield break;
        ball.Teleport(TeeSpot());
        HealthController wet = Spawn(EnemyKind.Yeti, LevelLayout.CellCenter(found.Cells[found.Cells.Count / 2]));
        type.GetField("experience", Hidden).SetValue(wet.GetComponent<Yeti>(), null); // a level-up would pause the test
        yield return Steps(5);
        Check("Yetis fall into crevasses", wet == null || wet.IsDead, "one put over the drop");
        BallFrost.Clear(ball);
    }

    private IEnumerator Icebound()
    {
        // Only on this course, and never on an enemy with a guard.
        GameObject penguin = gen.Course.Prefab(EnemyKind.Penguin);
        ball.Teleport(new Vector2(-50f, -50f));
        int rolled = 0;
        for (int seed = 1; seed <= 6; seed++)
        {
            foreach (int hole in new[] { 7, 10, 16, 20 })
            {
                Build(seed, hole);
                rolled += gen.Encounters.SelectMany(r => (EliteTrait[][])typeof(RoomController).GetField("elites", Hidden).GetValue(r)).Sum(w => w.Count(t => t == EliteTrait.Icebound));
            }

            yield return null;
        }

        LevelSettings settings = gen.SettingsFor(7);
        EnemyDifficulty.Apply(settings, false);
        bool forest = EliteEnemy.Allows(penguin, EliteTrait.Icebound);
        EnemyDifficulty.Apply(settings, true);
        Check("Icebound elites", rolled > 0 && !forest && EliteEnemy.Allows(penguin, EliteTrait.Icebound) && !EliteEnemy.Allows(gen.Course.Prefab(EnemyKind.Yeti), EliteTrait.Icebound)
              && !EliteEnemy.Allows(gen.Course.Prefab(EnemyKind.RakeKnight), EliteTrait.Icebound), $"{rolled} rolled, forest {forest}");

        Build(1, 7);
        yield return Steps(3);
        Vector2 lane = Lane(5);
        ball.Teleport(lane);
        bool shots = Only.Contains("Icebound");
        if (shots) Directory.CreateDirectory("Temp/PlaytestShots");
        FieldInfo shell = typeof(EliteEnemy).GetField("shell", Hidden);
        SpriteRenderer Shell(EliteEnemy e) => (SpriteRenderer)shell.GetValue(e);
        AbilityDefinition Blessing(BlessingElement element) => Resources.LoadAll<AbilityDefinition>("Blessings").First(b => b.Element == element);
        AbilityDefinition fire = Blessing(BlessingElement.Fire), winter = Blessing(BlessingElement.Winter);
        EliteEnemy elite = null;
        HealthController health = null;
        void Fresh()
        {
            if (elite != null) Destroy(elite.gameObject);
            health = Spawn(EnemyKind.Snowman, lane + Vector2.right * 3f); // it stands still
            elite = EliteEnemy.Make(health.gameObject, gen.Course.Prefab(EnemyKind.Snowman), EliteTrait.Icebound, null, Field<Transform>("holeRoot"));
            EnemyStatus.Of(health).Daze(100f);
        }

        IEnumerator Hit(float speed)
        {
            ball.Teleport(lane);
            yield return Steps(1);
            Roll((Vector2)health.GetComponent<Collider2D>().bounds.center + Vector2.left * 1.2f, Vector2.right * speed);
            yield return Steps(12);
            ball.Teleport(lane);
            yield return Steps(30); // its invincibility after a hit
        }

        Fresh();
        yield return Steps(shots ? 40 : 3);
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/icebound_whole.png"); yield return Steps(2); }
        float full = health.CurrentHealth;
        bool whole = Shell(elite) != null && Shell(elite).sprite.name == "IceShell0" && Shell(elite).enabled;
        AbilityUtil.Damage(health, 500f, source: winter);
        AbilityUtil.Damage(health, 500f);
        yield return Hit(8f);
        Check("The shell stops winter, stray damage and a slow ball", whole && health.CurrentHealth == full, $"{full - health.CurrentHealth:0} off");
        yield return Hit(14f);
        Check("A hard hit gets through", health.CurrentHealth < full && Shell(elite) != null, $"{full - health.CurrentHealth:0} off");

        float before = health.CurrentHealth;
        AbilityUtil.Damage(health, full * 0.14f, source: fire); // x1.25 here
        yield return Steps(2);
        Check("So does Fire, and it cracks", health.CurrentHealth < before && Shell(elite) != null && Shell(elite).sprite.name == "IceShell1", $"{health.RemainingHealthPercentage:0.00} left");
        if (shots) { ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/icebound_cracked.png"); yield return Steps(2); }

        health.SetMaximumHealth(full, true); // back to full, so a critical hit makes no difference
        health.TakeDamage(full * 0.31f, true);
        yield return Steps(2);
        before = health.CurrentHealth;
        bool gone = Shell(elite) == null && elite.transform.Find("Ice Shell") == null;
        AbilityUtil.Damage(health, 100f, source: winter);
        float cold = before - health.CurrentHealth;
        before = health.CurrentHealth;
        yield return Hit(8f);
        Check("Broken, it stops nothing", gone && cold > 0f && health.CurrentHealth < before, $"at 0.69: shell gone {gone}, winter {cold:0}, slow ball {before - health.CurrentHealth:0}");
        health.AddHealth(full);
        yield return Steps(2);
        Check("Healing doesn't bring it back", Shell(elite) == null && !elite.StopsHit(5f), $"{health.RemainingHealthPercentage:0.00} left");
        Destroy(elite.gameObject);
    }

    private FrostTee FrostTeePrefab() => gen.Course.Prefab(EnemyKind.FrostTee).GetComponent<FrostTee>();
    private static Sprite[] StreakArt(FrostTee tee) => (Sprite[])typeof(FrostTee).GetField("streakSprites", Hidden).GetValue(tee);

    private IEnumerator Loot()
    {
        Build(2, 11);
        yield return Steps(3);
        string Sprite(RottenLog b) => b.GetComponent<SpriteRenderer>().sprite.name;
        List<RottenLog> chests = FindObjectsOfType<RottenLog>().Where(b => Sprite(b).StartsWith("IceBlockChest")).ToList();
        RottenLog coins = FindObjectsOfType<RottenLog>().FirstOrDefault(b => Sprite(b).StartsWith("IceBlockGold"));
        for (int seed = 3; coins == null && seed < 20; seed++)
        {
            Build(seed, 11);
            yield return Steps(3);
            chests = FindObjectsOfType<RottenLog>().Where(b => Sprite(b).StartsWith("IceBlockChest")).ToList();
            coins = FindObjectsOfType<RottenLog>().FirstOrDefault(b => Sprite(b).StartsWith("IceBlockGold"));
        }

        int gold = RunState.Gold;
        coins.Shatter();
        coins.Shatter();
        gold = RunState.Gold - gold;
        ball.Teleport(TeeSpot());
        chests[0].Shatter();
        yield return Steps(3);
        int pickups = FindObjectsOfType<RewardPickup>().Length;
        Check("Frozen loot", chests.Count == 1 && gold >= 5 && pickups == 1, $"{chests.Count} chest block, +{gold} gold once, {pickups} chest dropped");
    }

    private IEnumerator Surfaces()
    {
        AimPreview aim = ball.GetComponent<AimPreview>();
        MethodInfo slide = typeof(AimPreview).GetMethod("Slide", Hidden);

        // The Rink: how fast 8 u/s is lost on ice and on the tee's snow, and how long the aim line gets.
        Build(1, 7);
        yield return Steps(3);
        float[] left = new float[2], line = new float[2];
        Vector2Int[] spots = { gen.Layout.TeeCell, gen.Obstacles.Ice.First(c => Enumerable.Range(0, 5).All(i => gen.Obstacles.Ice.Contains(c + Vector2Int.right * i)
            && !gen.Obstacles.Blocked.Contains(c + Vector2Int.right * i))) };
        for (int i = 0; i < 2; i++)
        {
            yield return Put(spots[i]);
            line[i] = (float)slide.Invoke(aim, new object[] { ball.Body.position, Vector2.right, 1f });
            ball.Body.velocity = Vector2.right * (i == 0 ? 2f : 8f);
            yield return Steps(15);
            left[i] = ball.Body.velocity.magnitude / (i == 0 ? 2f : 8f);
        }

        float ratio = Mathf.Log(left[1]) / Mathf.Log(left[0]);
        Check("Ice slides", Mathf.Abs(ratio - 0.25f) < 0.04f, $"speed kept after 0.3 s: snow {left[0]:0.000}, ice {left[1]:0.000} (drag x{ratio:0.00})");
        Check("Aim line on ice", Mathf.Abs(line[0] - 1f) < 0.01f && Mathf.Abs(line[1] - 4f) < 0.1f, $"snow {line[0]:0.00}, ice {line[1]:0.00}");

        // A drift: slow, weak shots; a Fire Explosion beside it melts it.
        BallAbilities abilities = ball.GetComponent<BallAbilities>();
        FireExplosionAbility fire = Resources.LoadAll<FireExplosionAbility>("Blessings")[0];
        Vector2Int? drift = null;
        for (int seed = 1; seed < 40 && drift == null; seed++)
        {
            Build(seed, 1);
            yield return Steps(2);
            drift = Spot(gen.Obstacles.Sand);
        }

        yield return Put(drift.Value);
        float drag = ball.SurfaceDragMultiplier, power = ball.SurfacePowerMultiplier;
        int before = gen.Obstacles.Sand.Count;
        fire.OnWallHit(abilities, 1, ball.Body.position, 10f);
        yield return Steps(5);
        string ground = Field<Tilemap>("groundMap").GetSprite(new Vector3Int(drift.Value.x, drift.Value.y, 0)).name;
        Check("Drift", drag == 4f && Mathf.Abs(power - 0.7f) < 0.01f, $"drag x{drag}, shot x{power}");
        Check("Fire melts a drift", gen.Obstacles.Sand.Count < before && ball.SurfaceDragMultiplier < 2f && ball.SurfacePowerMultiplier == 1f && ground != "Snowdrift",
              $"{before} > {gen.Obstacles.Sand.Count} tiles, now {ground}, drag x{ball.SurfaceDragMultiplier}");

        // Ice blocks: two hard hits break one; a blast breaks another.
        Vector2Int? cell = null;
        for (int seed = 1; seed < 60 && cell == null; seed++)
        {
            Build(seed, 8);
            yield return Steps(2);
            cell = Spot(gen.Obstacles.Obstacles.Where(o => o.Kind == ObstacleKind.IceBlock).Select(o => o.Cells[0]), 2);
        }

        RottenLog block = FindObjectsOfType<RottenLog>().First(b => Vector2.Distance(b.transform.position, LevelLayout.CellCenter(cell.Value)) < 0.1f);
        BoxCollider2D solid = block.GetComponent<BoxCollider2D>();
        string states = "";
        foreach (float speed in new[] { 6f, 12f, 12f })
        {
            yield return Put(cell.Value + Vector2Int.left * 2);
            ball.Body.velocity = Vector2.right * speed;
            yield return Steps(20);
            states += block.GetComponent<SpriteRenderer>().sprite.name + (solid.enabled ? " solid, " : " gone, ");
        }

        states = states.Replace("Gold", "").Replace("Chest", ""); // some hold loot
        Check("Ice block", states == "IceBlock0 solid, IceBlock1 solid, IceBlock2 gone, ", states);
        Build(3, 8);
        yield return Steps(2);
        for (int seed = 4; FindObjectOfType<RottenLog>() == null; seed++) { Build(seed, 8); yield return Steps(2); }
        block = FindObjectOfType<RottenLog>();
        AbilityUtil.ReportFireBlast((Vector2)block.transform.position + Vector2.right, 1.2f);
        Check("Fire shatters a block", !block.GetComponent<BoxCollider2D>().enabled, block.GetComponent<SpriteRenderer>().sprite.name);
    }
}

public static class GlacierTestCells
{
    public static List<Vector2Int> ToArrayOf(this RectInt.PositionEnumerator cells)
    {
        List<Vector2Int> list = new List<Vector2Int>();
        foreach (Vector2Int c in cells) list.Add(c);
        return list;
    }
}
