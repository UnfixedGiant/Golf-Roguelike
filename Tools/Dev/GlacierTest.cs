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
/// AddComponent and Begin()): builds holes 1-23 for Seeds seeds and checks each one, then tries the ice, drifts, ice
/// blocks, melting and every hazard with the real ball and enemies. Results go to Temp/GlacierTest.txt, one PASS or FAIL line each.
/// </summary>
public class GlacierTest : MonoBehaviour
{
    public int Seeds = 20;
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
        foreach (System.Func<IEnumerator> part in new System.Func<IEnumerator>[] { Holes, Surfaces, ThinIce, Chasms, Jumps, Springs, IcicleRows, Snow, Loot, Frost, Snowmen })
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
            for (int hole = 1; hole <= 23; hole++)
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
                foreach (Vector2Int c in plan.Ice)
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

                iceTiles += plan.Ice.Count;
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
                    if (!plan.Obstacles.Any(o => o.Room == plan.SetPieceRoom && o.Kind == Signature[hole]))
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
        { 20, ObstacleKind.SkiJump }, { 21, ObstacleKind.Icicles }, { 22, ObstacleKind.Crevasse },
    };

    private PlannedObstacle found;

    /// <summary>Build seeds of a hole until one has this obstacle outside every fight.</summary>
    private IEnumerator Find(ObstacleKind kind, int hole, System.Predicate<PlannedObstacle> fits = null)
    {
        found = null;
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
