using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Dev check (PLAN.md 9a): generates holes 1-30 for seeds From..To and hashes everything each one
/// builds (layout, par, card, obstacles, every tilemap's sprites and tint, the hole's objects and
/// their sprites, each room's waves, elites and reward), so a refactor can prove it builds the same
/// holes. Kept in Tools/Dev; copy into Assets/Scripts/Dev to run. Start a run first, then
/// AddComponent, set fields and call Begin(). Writes Temp/GenHash_{Label}.txt (one line per hole).
/// Time is paused (timeScale 0) so nothing moves between building a hole and reading it.
/// </summary>
public class GenHashCheck : MonoBehaviour
{
    public int From = 1;
    public int To = 110;
    public string Label = "before";
    public int DumpSeed = 1;
    public bool Done;
    public int HolesDone;

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public void Begin()
    {
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Time.timeScale = 0f;
        FindObjectOfType<Ball>().Teleport(new Vector2(-1000f, -1000f)); // parked in a side room, it would lock it and raise par
        CourseGenerator gen = FindObjectOfType<CourseGenerator>();
        StringBuilder lines = new StringBuilder();
        StringBuilder dump = new StringBuilder();
        ulong total = 14695981039346656037UL;
        HashSet<BossKind> dealt = (HashSet<BossKind>)typeof(RunState).GetField("bossesDealt", Any).GetValue(null);
        FieldInfo seedField = typeof(CourseGenerator).GetField("runSeed", Any);
        for (int seed = From; seed <= To; seed++)
        {
            dealt.Clear();
            seedField.SetValue(gen, seed);
            for (int hole = 1; hole <= 30; hole++)
            {
                LevelLayout layout = gen.Generate(hole);
                yield return null; // the last hole's objects are destroyed at the end of the frame
                string text = Describe(gen, layout);
                ulong h = Fnv(text);
                total = (total ^ h) * 1099511628211UL;
                lines.Append(seed).Append(' ').Append(hole).Append(' ').Append(h.ToString("x16")).Append('\n');
                if (seed == DumpSeed)
                {
                    dump.Append("==== hole ").Append(hole).Append('\n').Append(text);
                }

                HolesDone++;
            }
        }

        lines.Append("TOTAL ").Append(total.ToString("x16")).Append('\n');
        Directory.CreateDirectory("Temp");
        File.WriteAllText($"Temp/GenHash_{Label}.txt", lines.ToString());
        File.WriteAllText($"Temp/GenHash_{Label}_dump.txt", dump.ToString());
        Done = true;
    }

    private static ulong Fnv(string s)
    {
        ulong h = 14695981039346656037UL;
        foreach (char c in s)
        {
            h = (h ^ c) * 1099511628211UL;
        }

        return h;
    }

    private static string F(float v) => v.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Describe(CourseGenerator gen, LevelLayout layout)
    {
        StringBuilder sb = new StringBuilder();
        if (layout == null)
        {
            return "null\n";
        }

        sb.Append("par ").Append(layout.Par).Append(" tee ").Append(layout.TeeCell).Append(" cup ").Append(layout.CupCell)
          .Append(" green ").Append(layout.GreenRoom).Append('\n');
        foreach (RectInt room in layout.Rooms)
        {
            sb.Append("room ").Append(room).Append('\n');
        }

        sb.Append("card ").Append(gen.Card != null ? gen.Card.Name : "-").Append('\n');
        if (gen.Obstacles != null)
        {
            foreach (PlannedObstacle o in gen.Obstacles.Obstacles)
            {
                sb.Append("obs ").Append(o.Kind).Append(' ').Append(o.Room).Append(' ').Append(o.Area).Append(' ')
                  .Append(o.Direction).Append(' ').Append(o.Variant).Append(' ').Append(o.Cells.Count).Append('\n');
            }
        }

        Grid grid = (Grid)typeof(CourseGenerator).GetField("grid", Any).GetValue(gen);
        foreach (Tilemap map in grid.GetComponentsInChildren<Tilemap>(true))
        {
            map.CompressBounds();
            BoundsInt b = map.cellBounds;
            StringBuilder cells = new StringBuilder();
            foreach (Vector3Int p in b.allPositionsWithin)
            {
                Sprite s = map.GetSprite(p);
                TileBase t = map.GetTile(p);
                if (t != null)
                {
                    cells.Append(s != null ? s.name : "#").Append(map.GetColliderType(p) == Tile.ColliderType.None ? "" : "c").Append(',');
                }
                else
                {
                    cells.Append('.');
                }
            }

            sb.Append("map ").Append(map.name).Append(' ').Append(b).Append(' ').Append(map.color).Append(' ')
              .Append(Fnv(cells.ToString()).ToString("x16")).Append('\n');
        }

        Transform root = (Transform)typeof(CourseGenerator).GetField("holeRoot", Any).GetValue(gen);
        Walk(root, sb, 0);
        return sb.ToString();
    }

    private static void Walk(Transform t, StringBuilder sb, int depth)
    {
        sb.Append(' ', depth).Append(t.name).Append(' ').Append(F(t.localPosition.x)).Append(',').Append(F(t.localPosition.y));
        SpriteRenderer sr = t.GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            sb.Append(" spr ").Append(sr.sprite != null ? sr.sprite.name : "-").Append(' ').Append(sr.color);
        }

        RoomController room = t.GetComponent<RoomController>();
        if (room != null)
        {
            GameObject[][] waves = (GameObject[][])typeof(RoomController).GetField("waves", Any).GetValue(room);
            EliteTrait[][] elites = (EliteTrait[][])typeof(RoomController).GetField("elites", Any).GetValue(room);
            sb.Append(" reward ").Append(room.Reward).Append(" hp ").Append(F((float)typeof(RoomController).GetField("healthMultiplier", Any).GetValue(room)));
            for (int w = 0; waves != null && w < waves.Length; w++)
            {
                sb.Append(" [");
                for (int i = 0; i < waves[w].Length; i++)
                {
                    sb.Append(waves[w][i] != null ? waves[w][i].name : "-");
                    if (elites != null && w < elites.Length && elites[w] != null && i < elites[w].Length)
                    {
                        sb.Append(':').Append(elites[w][i]);
                    }

                    sb.Append(' ');
                }

                sb.Append(']');
            }
        }

        BossRoom boss = t.GetComponent<BossRoom>();
        if (boss != null)
        {
            foreach (FieldInfo f in typeof(BossRoom).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object v = f.GetValue(boss);
                if (v is int || v is bool || v is string)
                {
                    sb.Append(' ').Append(f.Name).Append('=').Append(v);
                }
                else if (v is float fv)
                {
                    sb.Append(' ').Append(f.Name).Append('=').Append(F(fv));
                }
                else if (v is IEnumerable<BossContext> contexts)
                {
                    foreach (BossContext c in contexts)
                    {
                        sb.Append(" ctx ").Append(c.Kind).Append(' ').Append(F(c.Health)).Append(' ').Append(F(c.BossHealthScale))
                          .Append(' ').Append(F(c.TeeHealthMultiplier)).Append(' ').Append(F(c.Experience)).Append(' ').Append(c.Hard)
                          .Append(' ').Append(c.TeePrefab != null ? c.TeePrefab.name : "-")
                          .Append(' ').Append(c.GopherPrefab != null ? c.GopherPrefab.name : "-");
                    }
                }
            }
        }

        sb.Append('\n');
        for (int i = 0; i < t.childCount; i++)
        {
            Walk(t.GetChild(i), sb, depth + 1);
        }
    }
}
