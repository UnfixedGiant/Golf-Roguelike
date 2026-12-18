using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Obstacle types a difficulty band can use (LevelSettings.obstacles).</summary>
[Flags]
public enum ObstacleKind
{
    None = 0,
    Sand = 1 << 0,
    Water = 1 << 1,
    Tree = 1 << 2,
    Bush = 1 << 3,
    Bumper = 1 << 4,
    Slope = 1 << 5,
    Sprinkler = 1 << 6,
    Windmill = 1 << 7,
    Mower = 1 << 8,
}

/// <summary>One obstacle the planner decided on. Cells are tile coordinates (see LevelLayout).</summary>
public class PlannedObstacle
{
    public ObstacleKind Kind;
    public int Room;
    /// <summary>Bounding box of the footprint (sand / water / slope patch, 2x2 tree or windmill, mower lane).</summary>
    public RectInt Area;
    /// <summary>Slope: downhill. Mower: along its lane.</summary>
    public Vector2Int Direction;
    /// <summary>Every cell the obstacle covers (a bumper cluster leaves gaps between its bumpers).</summary>
    public readonly List<Vector2Int> Cells = new List<Vector2Int>();
}

public class ObstaclePlan
{
    public readonly List<PlannedObstacle> Obstacles = new List<PlannedObstacle>();
    /// <summary>Solid cells (trees, bushes, bumpers, windmills, sprinkler heads).</summary>
    public readonly HashSet<Vector2Int> Blocked = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Water = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Sand = new HashSet<Vector2Int>();

    /// <summary>Cells enemies must not spawn on: anything solid or wet.</summary>
    public bool IsNoSpawn(Vector2Int cell)
    {
        return Blocked.Contains(cell) || Water.Contains(cell);
    }

    /// <summary>Floor the ball can rest on: not solid and not water.</summary>
    public bool IsWalkable(LevelLayout layout, Vector2Int cell)
    {
        return layout.IsFloor(cell) && !Blocked.Contains(cell) && !Water.Contains(cell);
    }
}

/// <summary>
/// Decides where golf obstacles go in a generated hole. Pure logic (no Unity objects), so it can be
/// run over thousands of seeds in a test. Rules (PLAN.md, Phase 4):
///  - the tee and green rooms stay clear
///  - locked combat rooms get at most one piece of solid decor (tree, bush or bumper), never water
///  - other rooms are either hazard rooms (2-3 obstacles) or fairway rooms (0-1)
///  - obstacles stay inside the room, one tile in from its edge, clear of every doorway,
///    and never touch each other
///  - after every obstacle a flood fill checks that all open fairway is still reachable from the
///    tee; an obstacle that would cut anything off is taken back out
/// </summary>
public static class ObstaclePlanner
{
    /// <summary>Feature cells keep this Chebyshev distance (or more) from doorway cells.</summary>
    private const int DoorClearance = 3;
    private const int AttemptsPerFeature = 12;

    private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    public static ObstaclePlan Plan(LevelLayout layout, LevelSettings settings, ICollection<int> combatRooms, System.Random rng)
    {
        ObstaclePlan plan = new ObstaclePlan();
        if (layout == null || settings.obstacles == ObstacleKind.None)
        {
            return plan;
        }

        HashSet<Vector2Int> doorways = FindDoorways(layout);
        // Footprints grown by one tile: nothing new may overlap these.
        HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();

        ObstacleKind decorKinds = settings.obstacles & (ObstacleKind.Tree | ObstacleKind.Bush | ObstacleKind.Bumper);

        for (int room = 0; room < layout.Rooms.Count; room++)
        {
            if (room == layout.TeeRoom || room == layout.GreenRoom)
            {
                continue;
            }

            int count;
            ObstacleKind allowed;
            if (combatRooms != null && combatRooms.Contains(room))
            {
                count = rng.NextDouble() < settings.combatDecorChance ? 1 : 0;
                allowed = decorKinds;
            }
            else if (rng.NextDouble() < settings.hazardRoomChance)
            {
                count = rng.Next(settings.minHazardFeatures, Mathf.Max(settings.minHazardFeatures, settings.maxHazardFeatures) + 1);
                allowed = settings.obstacles;
            }
            else
            {
                count = rng.NextDouble() < settings.fairwayObstacleChance ? 1 : 0;
                allowed = settings.obstacles & ~ObstacleKind.Mower;
            }

            for (int i = 0; i < count && allowed != ObstacleKind.None; i++)
            {
                ObstacleKind kind = PickKind(allowed, rng);
                for (int attempt = 0; attempt < AttemptsPerFeature; attempt++)
                {
                    PlannedObstacle candidate = Propose(kind, layout, room, rng);
                    if (candidate != null && TryCommit(candidate, layout, plan, doorways, reserved))
                    {
                        break;
                    }
                }
            }
        }

        return plan;
    }

    // ------------------------------------------------------------------ choosing

    private static readonly ObstacleKind[] AllKinds =
    {
        ObstacleKind.Sand, ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.Bush, ObstacleKind.Bumper,
        ObstacleKind.Slope, ObstacleKind.Sprinkler, ObstacleKind.Windmill, ObstacleKind.Mower,
    };

    /// <summary>
    /// Relative weights: surfaces are the golf staples, so they come up the most. Combat rooms add
    /// plenty of trees, bushes and bumpers on their own (as cover), so those stay light here.
    /// </summary>
    private static int Weight(ObstacleKind kind)
    {
        switch (kind)
        {
            case ObstacleKind.Sand: return 8;
            case ObstacleKind.Water: return 6;
            case ObstacleKind.Slope: return 5;
            case ObstacleKind.Sprinkler: return 4;
            case ObstacleKind.Windmill: return 4;
            case ObstacleKind.Mower: return 4;
            case ObstacleKind.Tree: return 3;
            case ObstacleKind.Bumper: return 3;
            default: return 2; // bush
        }
    }

    private static ObstacleKind PickKind(ObstacleKind allowed, System.Random rng)
    {
        int total = 0;
        foreach (ObstacleKind kind in AllKinds)
        {
            if ((allowed & kind) != 0) total += Weight(kind);
        }

        int roll = rng.Next(total);
        foreach (ObstacleKind kind in AllKinds)
        {
            if ((allowed & kind) == 0) continue;
            roll -= Weight(kind);
            if (roll < 0) return kind;
        }

        return ObstacleKind.None;
    }

    /// <summary>A random footprint for <paramref name="kind"/> inside the room's interior (edge row excluded).</summary>
    private static PlannedObstacle Propose(ObstacleKind kind, LevelLayout layout, int room, System.Random rng)
    {
        RectInt r = layout.Rooms[room];
        RectInt inner = new RectInt(r.xMin + 1, r.yMin + 1, r.width - 2, r.height - 2);
        PlannedObstacle o = new PlannedObstacle { Kind = kind, Room = room };

        switch (kind)
        {
            case ObstacleKind.Sand:
            case ObstacleKind.Water:
            {
                int w = rng.Next(2, 5), h = rng.Next(2, 4);
                if (rng.Next(2) == 0) { int t = w; w = h; h = t; }
                if (!PlaceRect(inner, w, h, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                // Round the patch off: drop a corner or two on the bigger ones.
                if (w >= 3 && h >= 3)
                {
                    foreach (Vector2Int corner in Corners(o.Area))
                    {
                        if (rng.Next(2) == 0) o.Cells.Remove(corner);
                    }
                }

                break;
            }

            case ObstacleKind.Slope:
            {
                o.Direction = Dirs[rng.Next(4)];
                bool horizontal = o.Direction.x != 0;
                int along = rng.Next(3, 6), across = rng.Next(2, 4);
                if (!PlaceRect(inner, horizontal ? along : across, horizontal ? across : along, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;
            }

            case ObstacleKind.Tree:
            case ObstacleKind.Windmill:
                if (!PlaceRect(inner, 2, 2, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;

            case ObstacleKind.Bush:
            case ObstacleKind.Sprinkler:
                if (!PlaceRect(inner, 1, 1, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;

            case ObstacleKind.Bumper:
                if (rng.Next(3) == 0 || !PlaceRect(inner, 3, 3, rng, out o.Area))
                {
                    if (!PlaceRect(inner, 1, 1, rng, out o.Area)) return null;
                    AddRect(o, o.Area);
                }
                else
                {
                    // Triangle cluster with one-tile gaps the ball can thread.
                    Vector2Int b = o.Area.min;
                    bool pointUp = rng.Next(2) == 0;
                    o.Cells.Add(new Vector2Int(b.x, pointUp ? b.y : b.y + 2));
                    o.Cells.Add(new Vector2Int(b.x + 2, pointUp ? b.y : b.y + 2));
                    o.Cells.Add(new Vector2Int(b.x + 1, pointUp ? b.y + 2 : b.y));
                }

                break;

            case ObstacleKind.Mower:
            {
                bool horizontal = rng.Next(2) == 0;
                int length = rng.Next(4, 8);
                o.Direction = horizontal ? Vector2Int.right : Vector2Int.up;
                if (!PlaceRect(inner, horizontal ? length : 1, horizontal ? 1 : length, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;
            }

            default:
                return null;
        }

        return o;
    }

    private static bool PlaceRect(RectInt inner, int w, int h, System.Random rng, out RectInt rect)
    {
        rect = default;
        if (w > inner.width || h > inner.height || w <= 0 || h <= 0)
        {
            return false;
        }

        rect = new RectInt(inner.xMin + rng.Next(inner.width - w + 1), inner.yMin + rng.Next(inner.height - h + 1), w, h);
        return true;
    }

    private static void AddRect(PlannedObstacle o, RectInt rect)
    {
        for (int x = rect.xMin; x < rect.xMax; x++)
        {
            for (int y = rect.yMin; y < rect.yMax; y++)
            {
                o.Cells.Add(new Vector2Int(x, y));
            }
        }
    }

    private static IEnumerable<Vector2Int> Corners(RectInt r)
    {
        yield return new Vector2Int(r.xMin, r.yMin);
        yield return new Vector2Int(r.xMax - 1, r.yMin);
        yield return new Vector2Int(r.xMin, r.yMax - 1);
        yield return new Vector2Int(r.xMax - 1, r.yMax - 1);
    }

    // ------------------------------------------------------------------ validating

    private static bool TryCommit(PlannedObstacle o, LevelLayout layout, ObstaclePlan plan,
                                  HashSet<Vector2Int> doorways, HashSet<Vector2Int> reserved)
    {
        foreach (Vector2Int c in o.Cells)
        {
            if (!layout.IsFloor(c) || reserved.Contains(c) || c == layout.TeeCell || c == layout.CupCell
                || NearDoorway(c, doorways))
            {
                return false;
            }
        }

        // A slope must drain onto open fairway, or the ball would sit pinned against a rail.
        if (o.Kind == ObstacleKind.Slope)
        {
            foreach (Vector2Int c in o.Cells)
            {
                Vector2Int below = c + o.Direction;
                if (!o.Area.Contains(below) && (!plan.IsWalkable(layout, below) || reserved.Contains(below)))
                {
                    return false;
                }
            }
        }

        HashSet<Vector2Int> target = SolidOrWet(o, plan);
        List<Vector2Int> added = new List<Vector2Int>();
        if (target != null)
        {
            foreach (Vector2Int c in o.Cells)
            {
                if (target.Add(c)) added.Add(c);
            }

            if (!AllFairwayReachable(layout, plan))
            {
                foreach (Vector2Int c in added) target.Remove(c);
                return false;
            }
        }
        else if (o.Kind == ObstacleKind.Sand)
        {
            foreach (Vector2Int c in o.Cells) plan.Sand.Add(c);
        }

        foreach (Vector2Int c in Footprint(o))
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    reserved.Add(new Vector2Int(c.x + dx, c.y + dy));
                }
            }
        }

        plan.Obstacles.Add(o);
        return true;
    }

    /// <summary>The set an obstacle's cells go into if it stops the ball, or null if the ball can cross it.</summary>
    private static HashSet<Vector2Int> SolidOrWet(PlannedObstacle o, ObstaclePlan plan)
    {
        switch (o.Kind)
        {
            case ObstacleKind.Water: return plan.Water;
            case ObstacleKind.Tree:
            case ObstacleKind.Bush:
            case ObstacleKind.Bumper:
            case ObstacleKind.Windmill:
            case ObstacleKind.Sprinkler: return plan.Blocked;
            default: return null;
        }
    }

    /// <summary>Cells kept apart from other obstacles: a bumper cluster reserves its whole triangle.</summary>
    private static IEnumerable<Vector2Int> Footprint(PlannedObstacle o)
    {
        if (o.Kind != ObstacleKind.Bumper || o.Cells.Count <= 1)
        {
            return o.Cells;
        }

        List<Vector2Int> all = new List<Vector2Int>();
        for (int x = o.Area.xMin; x < o.Area.xMax; x++)
        {
            for (int y = o.Area.yMin; y < o.Area.yMax; y++)
            {
                all.Add(new Vector2Int(x, y));
            }
        }

        return all;
    }

    private static bool NearDoorway(Vector2Int cell, HashSet<Vector2Int> doorways)
    {
        for (int dx = -DoorClearance + 1; dx < DoorClearance; dx++)
        {
            for (int dy = -DoorClearance + 1; dy < DoorClearance; dy++)
            {
                if (doorways.Contains(new Vector2Int(cell.x + dx, cell.y + dy)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Fairway tiles just outside a room's edge (where the rake gates go).</summary>
    public static HashSet<Vector2Int> FindDoorways(LevelLayout layout)
    {
        HashSet<Vector2Int> doors = new HashSet<Vector2Int>();
        foreach (RectInt room in layout.Rooms)
        {
            for (int x = room.xMin; x < room.xMax; x++)
            {
                AddIfDoor(layout, room, doors, new Vector2Int(x, room.yMin - 1));
                AddIfDoor(layout, room, doors, new Vector2Int(x, room.yMax));
            }

            for (int y = room.yMin; y < room.yMax; y++)
            {
                AddIfDoor(layout, room, doors, new Vector2Int(room.xMin - 1, y));
                AddIfDoor(layout, room, doors, new Vector2Int(room.xMax, y));
            }
        }

        return doors;
    }

    private static void AddIfDoor(LevelLayout layout, RectInt room, HashSet<Vector2Int> doors, Vector2Int cell)
    {
        if (layout.IsFloor(cell) && !room.Contains(cell))
        {
            doors.Add(cell);
        }
    }

    /// <summary>Flood fill from the tee: every walkable fairway tile (and the cup) must be reached.</summary>
    public static bool AllFairwayReachable(LevelLayout layout, ObstaclePlan plan)
    {
        if (!plan.IsWalkable(layout, layout.TeeCell) || !plan.IsWalkable(layout, layout.CupCell))
        {
            return false;
        }

        int walkable = 0;
        for (int x = 0; x < layout.Width; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                if (plan.IsWalkable(layout, new Vector2Int(x, y))) walkable++;
            }
        }

        bool[,] seen = new bool[layout.Width, layout.Height];
        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(layout.TeeCell);
        seen[layout.TeeCell.x, layout.TeeCell.y] = true;
        int reached = 0;

        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            reached++;
            foreach (Vector2Int d in Dirs)
            {
                Vector2Int n = c + d;
                if (plan.IsWalkable(layout, n) && !seen[n.x, n.y])
                {
                    seen[n.x, n.y] = true;
                    queue.Enqueue(n);
                }
            }
        }

        return reached == walkable;
    }
}
