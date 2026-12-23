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
/// blocks and melting with the real ball. Results go to Temp/GlacierTest.txt, one PASS or FAIL line each.
/// </summary>
public class GlacierTest : MonoBehaviour
{
    public int Seeds = 20;
    public string OutFile = "Temp/GlacierTest.txt";
    public bool Done;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private readonly StringBuilder log = new StringBuilder();
    private CourseGenerator gen;
    private Ball ball;

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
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
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false;
        manager.StopAllCoroutines();
        ball.GetComponent<HealthController>().SetMaximumHealth(100000f, true);
        Check("Course", gen.Course.id == "Glacier" && gen.Course.bay == 2, gen.Course.id);

        yield return Holes();
        yield return Surfaces();
        Done = true;
    }

    private IEnumerator Holes()
    {
        int holes = 0, cutOff = 0, nearDoor = 0, overlap = 0, unpainted = 0, noSprite = 0, fights = 0, icyFights = 0, cards = 0, whole = 0, bare = 0;
        int tiles = 0, iceTiles = 0;
        Dictionary<ObstacleKind, int> kinds = new Dictionary<ObstacleKind, int>();
        string worst = "", shorts = "";
        for (int seed = 1; seed <= Seeds; seed++)
        {
            for (int hole = 1; hole <= 23; hole++)
            {
                Build(seed, hole);
                holes++;
                LevelLayout layout = gen.Layout;
                ObstaclePlan plan = gen.Obstacles;
                if (!ObstaclePlanner.AllFairwayReachable(layout, plan)) { cutOff++; worst += $" cut {seed}/{hole}"; }
                HashSet<Vector2Int> doors = ObstaclePlanner.FindDoorways(layout);
                Tilemap ground = Field<Tilemap>("groundMap"), zone = Field<Tilemap>("iceZoneMap");
                foreach (Vector2Int c in plan.Ice)
                {
                    Vector3Int cell = new Vector3Int(c.x, c.y, 0);
                    if (plan.Water.Contains(c) || plan.Sand.Contains(c) || plan.Obstacles.Any(o => o.Kind == ObstacleKind.Slope && o.Cells.Contains(c))) overlap++;
                    if (doors.Any(d => Mathf.Abs(d.x - c.x) < 3 && Mathf.Abs(d.y - c.y) < 3)) nearDoor++;
                    if (zone.GetTile(cell) == null || !ground.GetSprite(cell).name.StartsWith("Ice")) unpainted++;
                }

                iceTiles += plan.Ice.Count;
                foreach (RectInt room in layout.Rooms) tiles += room.width * room.height;
                foreach (PlannedObstacle o in plan.Obstacles)
                {
                    kinds.TryGetValue(o.Kind, out int n);
                    kinds[o.Kind] = n + 1;
                }

                foreach (RoomController room in gen.Encounters)
                {
                    fights++;
                    if (plan.Ice.Any(room.Rect.Contains)) icyFights++;
                }

                if (gen.Card != null)
                {
                    cards++;
                    RectInt set = layout.Rooms[plan.SetPieceRoom];
                    if (plan.SetPiecePlaced * 2 < plan.SetPieceParts || !plan.Ice.Any(set.Contains)) bare++;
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

        Check("Every hole can be finished", cutOff == 0, $"{cutOff} of {holes} cut off{worst}");
        Check("Ice placement", nearDoor == 0 && overlap == 0 && unpainted == 0, $"{nearDoor} by doorways, {overlap} on water, drifts or slopes, {unpainted} unpainted");
        Check("Sprites", noSprite == 0, $"{noSprite} missing{worst}");
        Check("Ice in fights", icyFights > fights * 0.4f, $"{icyFights} of {fights} fight rooms, {100f * iceTiles / tiles:0.0}% of all room tiles");
        Check("Set pieces", bare == 0, $"{bare} of {cards} without ice or half their parts, {whole} complete{shorts}");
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

        Check("Ice block", states == "IceBlock0 solid, IceBlock1 solid, IceBlock2 gone, ", states);
        Build(3, 8);
        yield return Steps(2);
        for (int seed = 4; FindObjectOfType<RottenLog>() == null; seed++) { Build(seed, 8); yield return Steps(2); }
        block = FindObjectOfType<RottenLog>();
        AbilityUtil.ReportFireBlast((Vector2)block.transform.position + Vector2.right, 1.2f);
        Check("Fire shatters a block", !block.GetComponent<BoxCollider2D>().enabled, block.GetComponent<SpriteRenderer>().sprite.name);
    }
}
