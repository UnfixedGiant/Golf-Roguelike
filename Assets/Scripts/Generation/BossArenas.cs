using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A boss arena drawn as a text map, like the clubhouse grounds. Rows run top to bottom, one
/// character per tile, and every row has the same length:
///   '.' floor   '#' wall   's' sand   'P' pillar   'o' burrow   'C' the cup (one, else the default spot)
/// Cells are stored arena-local: (0, 0) is the bottom-left tile.
/// Burrows are only listed here: the boss that uses them builds them. Pillars come in 2x2 blocks of
/// 'P' cells, and CourseGenerator builds them with the hole (ArenaPillar), so they stand before the fight.
/// </summary>
public class ArenaMap
{
    public string Name;
    public Vector2Int Size;
    public readonly HashSet<Vector2Int> Walls = new HashSet<Vector2Int>();
    public readonly List<Vector2Int> Sand = new List<Vector2Int>();
    public readonly List<Vector2Int> Pillars = new List<Vector2Int>();
    public readonly List<Vector2Int> Burrows = new List<Vector2Int>();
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
                    case 'P': map.Pillars.Add(cell); break;
                    case 'o': map.Burrows.Add(cell); break;
                    case 'C': map.Cup = cell; break;
                }
            }
        }

        return map;
    }

    public Vector2Int CupCell => Cup ?? new Vector2Int(Size.x - 4, Size.y / 2);
}

/// <summary>The boss arenas, by name (BossCatalog.ArenaFor picks one per boss).</summary>
public static class BossArenas
{
    public const string Standard = "Standard";
    public const string Burrows = "Burrows";
    public const string Pillars = "Pillars";

    /// <summary>
    /// The Golf Cart's (and Tee Rex's, The Windsock's and The Range Master's) 20x12 arena: open turf with a 2x2 bunker tucked into each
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
            default:
                map = ArenaMap.Parse(Standard, StandardRows);
                break;
        }

        Cache[name] = map;
        return map;
    }
}
