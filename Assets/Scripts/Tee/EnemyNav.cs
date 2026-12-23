using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared pathfinding for enemies that chase the ball. A grid of 0.5-unit cells around the ball
/// marks every cell blocked by something solid (the Wall layer: walls, gates, trees, bushes,
/// windmills, bumpers), and a breadth-first fill from the ball's cell gives each open cell its
/// step count to the ball. An enemy with no clear line to the ball walks downhill on that field,
/// so it finds the way round rows of trees and out of pockets instead of pushing into them.
/// </summary>
public static class EnemyNav
{
    private const float CellSize = 0.5f;
    private const int Size = 56;                 // cells per side: 28 units, more than a room
    private const float ProbeRadius = 0.24f;     // a cell is blocked if this circle at its centre hits something
    private const float FieldInterval = 0.2f;    // re-fill the distance field this often
    private const float BlockedInterval = 1f;    // re-probe every obstacle in this time, a few rows a step (windmill blades turn)
    private const int Unreached = int.MaxValue;

    private static readonly bool[] blocked = new bool[Size * Size];
    private static readonly int[] distance = new int[Size * Size];
    private static readonly Queue<int> open = new Queue<int>();
    private static readonly Collider2D[] probeHits = new Collider2D[1];
    private static readonly RaycastHit2D[] castHits = new RaycastHit2D[4];
    private static readonly float[] steerAngles = { 0f, 40f, -40f, 80f, -80f };

    private static Vector2Int origin;             // world cell of grid index (0, 0)
    private static Vector2Int goalCell;
    private static float fieldBuiltAt = float.NegativeInfinity;
    private static float probedAt = float.NegativeInfinity;
    private static int probeRow;                  // the next row to re-probe
    private static bool hasField;
    private static ContactFilter2D solidFilter;
    private static bool filterReady;
    private static readonly HashSet<Vector2Int> pits = new HashSet<Vector2Int>(); // tiles walkers go round (Pit)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        fieldBuiltAt = float.NegativeInfinity;
        probedAt = float.NegativeInfinity;
        hasField = false;
        filterReady = false;
        pits.Clear();
    }

    /// <summary>Open water or a crevasse an enemy would die in: walking enemies go round these tiles. Charges don't look.</summary>
    public static void AddPits(IEnumerable<Vector2Int> tiles)
    {
        pits.UnionWith(tiles);
        probedAt = float.NegativeInfinity; // probe it all again at the next step
    }

    public static void ClearPits() => pits.Clear();

    /// <summary>Does a body this wide touch a pit on its way?</summary>
    private static bool CrossesPit(Vector2 from, Vector2 to, float bodyRadius)
    {
        if (pits.Count == 0)
        {
            return false;
        }

        Vector2 path = to - from;
        Vector2 side = new Vector2(-path.y, path.x).normalized * bodyRadius;
        int steps = Mathf.CeilToInt(path.magnitude / 0.25f);
        for (int i = 1; i <= steps; i++)
        {
            Vector2 at = from + path * ((float)i / steps);
            if (pits.Contains(Vector2Int.FloorToInt(at + side)) || pits.Contains(Vector2Int.FloorToInt(at - side)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The way to walk from <paramref name="from"/> to reach <paramref name="goal"/> round obstacles.
    /// False when there is no route on the grid (or we're off it): just head straight for the goal.
    /// </summary>
    public static bool TryGetDirection(Vector2 from, Vector2 goal, out Vector2 direction)
    {
        direction = Vector2.zero;
        Refresh(goal);
        if (!hasField)
        {
            return false;
        }

        Vector2Int cell = ToCell(from) - origin;
        if (!InGrid(cell.x, cell.y))
        {
            return false;
        }

        // Pick the neighbour (or own cell, if we're standing in a blocked one) closest to the goal.
        int here = distance[Index(cell.x, cell.y)];
        int best = here;
        Vector2Int bestCell = cell;
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0)
                {
                    continue;
                }

                int x = cell.x + dx;
                int y = cell.y + dy;
                if (!InGrid(x, y) || blocked[Index(x, y)])
                {
                    continue;
                }

                // No cutting diagonally past a blocked corner.
                if (dx != 0 && dy != 0 && (IsBlocked(cell.x + dx, cell.y) || IsBlocked(cell.x, cell.y + dy)))
                {
                    continue;
                }

                int d = distance[Index(x, y)];
                if (d < best)
                {
                    best = d;
                    bestCell = new Vector2Int(x, y);
                }
            }
        }

        if (best == Unreached || bestCell == cell)
        {
            return false;
        }

        Vector2 target = CellCentre(bestCell + origin);
        Vector2 delta = target - from;
        if (delta.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        direction = delta.normalized;
        return true;
    }

    /// <summary>
    /// Which way to walk to <paramref name="goal"/>: straight if the way is clear, otherwise by the grid.
    /// Zero (stay put) if there's no way but through a pit.
    /// </summary>
    public static Vector2 Toward(Vector2 from, Vector2 goal, float bodyRadius)
    {
        bool pit = CrossesPit(from, goal, bodyRadius);
        if ((pit || !IsClear(from, goal, bodyRadius)) && TryGetDirection(from, goal, out Vector2 route))
        {
            return route;
        }

        Vector2 straight = (goal - from).normalized;
        return pit && CrossesPit(from, from + straight * 0.6f, bodyRadius) ? Vector2.zero : straight;
    }

    /// <summary>Nothing solid on the way for something this wide (things it's already moving away from don't count).</summary>
    public static bool IsClear(Vector2 from, Vector2 to, float bodyRadius)
    {
        PrepareFilter();
        Vector2 path = to - from;
        int count = bodyRadius > 0f
            ? Physics2D.CircleCast(from, bodyRadius, path, solidFilter, castHits, path.magnitude)
            : Physics2D.Raycast(from, path, solidFilter, castHits, path.magnitude);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(castHits[i].normal, path) < 0f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>The desired way if it's clear for a body this wide, otherwise the smallest turn that is (none: zero, stay put).</summary>
    public static Vector2 Steer(Vector2 from, float bodyRadius, Vector2 desired)
    {
        PrepareFilter();
        foreach (float angle in steerAngles)
        {
            Vector2 candidate = Quaternion.Euler(0f, 0f, angle) * desired;
            if (Physics2D.CircleCast(from, bodyRadius, candidate, solidFilter, castHits, bodyRadius + 0.4f) == 0
                && !CrossesPit(from, from + candidate.normalized * (bodyRadius + 0.4f), bodyRadius))
            {
                return candidate;
            }
        }

        return Vector2.zero;
    }

    private static void PrepareFilter()
    {
        if (!filterReady)
        {
            solidFilter = new ContactFilter2D { useTriggers = false };
            solidFilter.SetLayerMask(LayerMask.GetMask("Wall"));
            filterReady = true;
        }
    }

    private static void Refresh(Vector2 goal)
    {
        PrepareFilter();

        Vector2Int goalWorldCell = ToCell(goal);
        Vector2Int wantedOrigin = goalWorldCell - new Vector2Int(Size / 2, Size / 2);

        // Re-centre (and re-probe) when the ball has moved well away from the grid's middle.
        bool recentre = !hasField ||
                        Mathf.Abs(wantedOrigin.x - origin.x) > Size / 4 ||
                        Mathf.Abs(wantedOrigin.y - origin.y) > Size / 4;
        if (recentre)
        {
            origin = wantedOrigin;
        }

        float now = Time.time;
        if (recentre || now - probedAt >= BlockedInterval)
        {
            ProbeObstacles(Size);
            probedAt = now;
            fieldBuiltAt = float.NegativeInfinity;
        }
        else
        {
            // A share of the rows for the time gone by: all of them at once is thousands of probes, a visible hitch.
            int rows = (int)((now - probedAt) / BlockedInterval * Size);
            if (rows > 0)
            {
                ProbeObstacles(rows);
                probedAt = now;
            }
        }

        if (goalWorldCell != goalCell || now - fieldBuiltAt >= FieldInterval)
        {
            goalCell = goalWorldCell;
            FillDistances(goalWorldCell - origin);
            fieldBuiltAt = now;
            hasField = true;
        }
    }

    private static void ProbeObstacles(int rows)
    {
        for (int i = 0; i < rows; i++)
        {
            int y = probeRow;
            probeRow = (probeRow + 1) % Size;
            for (int x = 0; x < Size; x++)
            {
                Vector2 centre = CellCentre(new Vector2Int(x, y) + origin);
                blocked[Index(x, y)] = Physics2D.OverlapCircle(centre, ProbeRadius, solidFilter, probeHits) > 0
                    || pits.Contains(Vector2Int.FloorToInt(centre));
            }
        }
    }

    private static void FillDistances(Vector2Int goal)
    {
        for (int i = 0; i < distance.Length; i++)
        {
            distance[i] = Unreached;
        }

        open.Clear();
        if (!InGrid(goal.x, goal.y))
        {
            return;
        }

        // The ball's own cell counts as open even if it's hugging a wall.
        distance[Index(goal.x, goal.y)] = 0;
        open.Enqueue(Index(goal.x, goal.y));

        while (open.Count > 0)
        {
            int current = open.Dequeue();
            int cx = current % Size;
            int cy = current / Size;
            int next = distance[current] + 1;

            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0)
                    {
                        continue;
                    }

                    int x = cx + dx;
                    int y = cy + dy;
                    if (!InGrid(x, y))
                    {
                        continue;
                    }

                    int index = Index(x, y);
                    if (blocked[index] || distance[index] <= next)
                    {
                        continue;
                    }

                    if (dx != 0 && dy != 0 && (IsBlocked(cx + dx, cy) || IsBlocked(cx, cy + dy)))
                    {
                        continue;
                    }

                    distance[index] = next;
                    open.Enqueue(index);
                }
            }
        }
    }

    private static Vector2Int ToCell(Vector2 world)
    {
        return new Vector2Int(Mathf.FloorToInt(world.x / CellSize), Mathf.FloorToInt(world.y / CellSize));
    }

    private static Vector2 CellCentre(Vector2Int worldCell)
    {
        return new Vector2((worldCell.x + 0.5f) * CellSize, (worldCell.y + 0.5f) * CellSize);
    }

    private static bool InGrid(int x, int y) => x >= 0 && y >= 0 && x < Size && y < Size;

    private static bool IsBlocked(int x, int y) => !InGrid(x, y) || blocked[Index(x, y)];

    private static int Index(int x, int y) => y * Size + x;
}
