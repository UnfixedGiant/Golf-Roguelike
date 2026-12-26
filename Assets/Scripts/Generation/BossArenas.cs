using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A boss arena drawn as a text map, like the clubhouse grounds. Rows run top to bottom, one
/// character per tile, and every row has the same length:
///   '.' floor   '#' wall   's' sand   'i' ice   'P' pillar   'B' ice block   'o' burrow   'C' the cup (one, else the default spot)
/// Cells are stored arena-local: (0, 0) is the bottom-left tile.
/// Burrows are only listed here: the boss that uses them builds them. Pillars come in 2x2 blocks of
/// 'P' cells, and CourseGenerator builds them with the hole (ArenaPillar), so they stand before the fight. So do the ice blocks.
/// </summary>
public class ArenaMap
{
    public string Name;
    public Vector2Int Size;
    public readonly HashSet<Vector2Int> Walls = new HashSet<Vector2Int>();
    public readonly List<Vector2Int> Sand = new List<Vector2Int>();
    /// <summary>The 'i' cells, and in an arena with any, under its sand (snow) and ice blocks as well.</summary>
    public readonly List<Vector2Int> Ice = new List<Vector2Int>();
    public readonly List<Vector2Int> Pillars = new List<Vector2Int>();
    public readonly List<Vector2Int> Burrows = new List<Vector2Int>();
    /// <summary>One-tile ice blocks (on a course that has them): cover that breaks after two hard hits.</summary>
    public readonly List<Vector2Int> Blocks = new List<Vector2Int>();
    /// <summary>The cup's cell, or null for the default (4 tiles in from the right wall, middle row).</summary>
    public Vector2Int? Cup;

    public static ArenaMap Parse(string name, string[] rows)
    {
        ArenaMap map = new ArenaMap { Name = name, Size = new Vector2Int(rows[0].Length, rows.Length) };
        for (int r = 0; r < rows.Length; r++)
        {
            if (rows[r].Length != map.Size.x)
            {
                Debug.LogError($"ArenaMap {name}: row {r} is {rows[r].Length} wide, expected {map.Size.x}.");
            }

            int y = rows.Length - 1 - r;
            for (int x = 0; x < rows[r].Length; x++)
            {
                Vector2Int cell = new Vector2Int(x, y);
                switch (rows[r][x])
                {
                    case '#': map.Walls.Add(cell); break;
                    case 's': map.Sand.Add(cell); break;
                    case 'i': map.Ice.Add(cell); break;
                    case 'P': map.Pillars.Add(cell); break;
                    case 'B': map.Blocks.Add(cell); break;
                    case 'o': map.Burrows.Add(cell); break;
                    case 'C': map.Cup = cell; break;
                }
            }
        }

        if (map.Ice.Count > 0)
        {
            map.Ice.AddRange(map.Sand);
            map.Ice.AddRange(map.Blocks);
        }

        return map;
    }

    public Vector2Int CupCell => Cup ?? new Vector2Int(Size.x - 4, Size.y / 2);

    /// <summary>
    /// Finale maps only: each boss's spot (BossContext.Anchor), arena-local in tiles, in the order
    /// the bosses were given to BossArenas.Finale. Empty on the ordinary arenas (their middle).
    /// </summary>
    public readonly List<Vector2> Anchors = new List<Vector2>();
}

/// <summary>The boss arenas, by name (BossCatalog.ArenaFor picks one per boss).</summary>
public static class BossArenas
{
    public const string Standard = "Standard";
    public const string Burrows = "Burrows";
    public const string Pillars = "Pillars";
    public const string Rink = "Rink";
    public const string SmallRink = "SmallRink";

    /// <summary>
    /// The Golf Cart's (and Tee Rex's, The Windsock's and The Snow Baron's) 20x12 arena: open turf with a 2x2 bunker tucked into each
    /// corner, one tile off the rails. The door is in the middle of the left wall.
    /// </summary>
    private static readonly string[] StandardRows =
    {
        "....................",
        ".ss..............ss.",
        ".ss..............ss.",
        "....................",
        "....................",
        "................C...",
        "....................",
        "....................",
        "....................",
        ".ss..............ss.",
        ".ss..............ss.",
        "....................",
    };

    /// <summary>
    /// The Gopher Queen's 20x12 arena: open turf with 6 burrows in a ring round the middle. The
    /// door is in the middle of the left wall.
    /// </summary>
    private static readonly string[] BurrowsRows =
    {
        "....................",
        "....................",
        "..........o.........",
        "....o..........o....",
        "....................",
        "................C...",
        "....................",
        "....................",
        "....o..........o....",
        "..........o.........",
        "....................",
        "....................",
    };

    /// <summary>
    /// The Lighthouse's 20x12 arena: four 2x2 stone pillars round the middle (where the lighthouse
    /// stands) give cover from its beams, and the corners keep the standard bunkers. The door is in
    /// the middle of the left wall.
    /// </summary>
    private static readonly string[] PillarsRows =
    {
        "....................",
        ".ss..............ss.",
        ".ss.PP........PP.ss.",
        "....PP........PP....",
        "....................",
        "................C...",
        "....................",
        "....................",
        "....PP........PP....",
        ".ss.PP........PP.ss.",
        ".ss..............ss.",
        "....................",
    };

    /// <summary>The Snowplow's 22x13 arena: all ice, with a snowdrift in each corner. The door is in the middle of the left wall.</summary>
    private static readonly string[] RinkRows =
    {
        "ssiiiiiiiiiiiiiiiiiiss",
        "siiiiiiiiiiiiiiiiiiiis",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiiiii",
        "siiiiiiiiiiiiiiiiiiiis",
        "ssiiiiiiiiiiiiiiiiiiss",
    };

    /// <summary>The Emperor's 20x12 arena: all ice, with two ice blocks off the middle to hide behind and bounce off. The door is in the middle of the left wall.</summary>
    private static readonly string[] SmallRinkRows =
    {
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiBiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiBiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
        "iiiiiiiiiiiiiiiiiiii",
    };

    private const int FinaleWidth = 24;
    private const int FinaleHeight = 14;

    /// <summary>
    /// The two-boss fight's 24x14 arena for two enemy bosses, built from what the pair needs:
    ///  - the corner bunkers, as in the standard arena;
    ///  - a boss that stands still (The Windsock, The Lighthouse, The Snow Baron) gets the
    ///    middle; two of them get a side each, 10 tiles apart, The Lighthouse
    ///    on the right (away from the door, which is in the middle of the left wall);
    ///  - four 2x2 pillars round The Lighthouse's spot, as in its own arena;
    ///  - six burrows for the Gopher Queen, out by the corners and near the long walls (only one boss that stands still ever shares her arena, in the middle).
    /// The cup goes where nothing stands: 4 in from the right wall, or top middle with two still bosses.
    /// </summary>
    public static ArenaMap Finale(BossKind first, BossKind second)
    {
        string name = $"Finale {first}+{second}";
        if (Cache.TryGetValue(name, out ArenaMap cached))
        {
            return cached;
        }

        char[,] grid = new char[FinaleWidth, FinaleHeight];
        for (int x = 0; x < FinaleWidth; x++)
        {
            for (int y = 0; y < FinaleHeight; y++)
            {
                grid[x, y] = '.';
            }
        }

        foreach (int bx in new[] { 1, FinaleWidth - 3 })
        {
            foreach (int by in new[] { 1, FinaleHeight - 3 })
            {
                Fill(grid, bx, by, 's');
            }
        }

        Vector2 middle = new Vector2(FinaleWidth * 0.5f, FinaleHeight * 0.5f);
        Vector2 firstAnchor = middle, secondAnchor = middle;
        bool firstStill = BossCatalog.StandsStill(first), secondStill = BossCatalog.StandsStill(second);
        Vector2Int cup = new Vector2Int(FinaleWidth - 4, FinaleHeight / 2);
        if (firstStill && secondStill)
        {
            Vector2 left = middle + Vector2.left * 5f, right = middle + Vector2.right * 5f;
            bool firstRight = first == BossKind.Lighthouse;
            firstAnchor = firstRight ? right : left;
            secondAnchor = firstRight ? left : right;
            cup = new Vector2Int(FinaleWidth / 2, FinaleHeight - 2);
        }

        if (first == BossKind.Lighthouse)
        {
            AddPillars(grid, firstAnchor);
        }
        else if (second == BossKind.Lighthouse)
        {
            AddPillars(grid, secondAnchor);
        }

        if (first == BossKind.GopherQueen || second == BossKind.GopherQueen)
        {
            Vector2Int[] burrows =
            {
                new Vector2Int(4, 3), new Vector2Int(4, FinaleHeight - 4),
                new Vector2Int(FinaleWidth - 5, 3), new Vector2Int(FinaleWidth - 5, FinaleHeight - 4),
                // Off the middle column, clear of the cup at the top middle.
                new Vector2Int(FinaleWidth / 2 - 4, FinaleHeight - 2), new Vector2Int(FinaleWidth / 2 + 3, 1),
            };
            foreach (Vector2Int burrow in burrows)
            {
                if (grid[burrow.x, burrow.y] == '.')
                {
                    grid[burrow.x, burrow.y] = 'o';
                }
            }
        }

        if (grid[cup.x, cup.y] == '.')
        {
            grid[cup.x, cup.y] = 'C';
        }

        string[] rows = new string[FinaleHeight];
        for (int r = 0; r < FinaleHeight; r++)
        {
            char[] row = new char[FinaleWidth];
            for (int x = 0; x < FinaleWidth; x++)
            {
                row[x] = grid[x, FinaleHeight - 1 - r];
            }

            rows[r] = new string(row);
        }

        ArenaMap map = ArenaMap.Parse(name, rows);
        map.Anchors.Add(firstAnchor);
        map.Anchors.Add(secondAnchor);
        Cache[name] = map;
        return map;
    }

    /// <summary>A 2x2 block with its bottom-left cell at (x, y).</summary>
    private static void Fill(char[,] grid, int x, int y, char c)
    {
        for (int dx = 0; dx < 2; dx++)
        {
            for (int dy = 0; dy < 2; dy++)
            {
                grid[x + dx, y + dy] = c;
            }
        }
    }

    /// <summary>
    /// The Lighthouse arena's four pillars round <paramref name="anchor"/> (a tile corner): 3 tiles
    /// out on each side and 2 above and below, like the Pillars map round its middle.
    /// </summary>
    private static void AddPillars(char[,] grid, Vector2 anchor)
    {
        int ax = Mathf.RoundToInt(anchor.x), ay = Mathf.RoundToInt(anchor.y);
        foreach (int px in new[] { ax - 5, ax + 3 })
        {
            foreach (int py in new[] { ay - 4, ay + 2 })
            {
                Fill(grid, px, py, 'P');
            }
        }
    }

    private static readonly Dictionary<string, ArenaMap> Cache = new Dictionary<string, ArenaMap>();

    public static ArenaMap Get(string name)
    {
        if (Cache.TryGetValue(name, out ArenaMap map))
        {
            return map;
        }

        switch (name)
        {
            case Burrows:
                map = ArenaMap.Parse(Burrows, BurrowsRows);
                break;
            case Pillars:
                map = ArenaMap.Parse(Pillars, PillarsRows);
                break;
            case Rink:
                map = ArenaMap.Parse(Rink, RinkRows);
                break;
            case SmallRink:
                map = ArenaMap.Parse(SmallRink, SmallRinkRows);
                break;
            default:
                map = ArenaMap.Parse(Standard, StandardRows);
                break;
        }

        Cache[name] = map;
        return map;
    }
}
