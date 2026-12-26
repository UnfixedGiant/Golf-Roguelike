using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Binary space partitioning level generator.
///  1. Recursively split the map into regions (alternating towards the longer side).
///  2. Put one room inside each leaf region, leaving a wall margin.
///  3. Walk back up the tree joining each pair of sibling subtrees with an L-shaped fairway,
///     which guarantees every room is connected.
///  4. Pick the tee and the green as the two rooms furthest apart (by walking distance),
///     place the cup on the far side of the green, and set par from the rooms on the route.
/// Deterministic for a given seed.
/// </summary>
public static class BspGenerator
{
    private class Node
    {
        public RectInt Rect;
        public Node Left;
        public Node Right;
        public int Room = -1;
        public bool IsLeaf => Left == null;
    }

    private static readonly Vector2Int[] Neighbours =
    {
        Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left
    };

    public static LevelLayout Generate(LevelSettings settings, int seed)
    {
        System.Random rng = new System.Random(seed);

        // Retry with the same RNG stream if a layout comes out degenerate (very rare).
        for (int attempt = 0; attempt < 12; attempt++)
        {
            LevelLayout layout = TryGenerate(settings, rng);
            if (layout != null)
            {
                return layout;
            }
        }

        Debug.LogError("BspGenerator: could not build a valid layout; check LevelSettings sizes.");
        return null;
    }

    /// <summary>
    /// A normal hole whose green is a hand-built arena (the boss holes; see BossArenas). The BSP map
    /// is generated as usual, then the arena is added beyond its right-hand wall and joined by a
    /// fairway from the nearest room into the middle of its left wall. The tee moves to the room
    /// furthest from the arena, and the cup goes where the map puts it. The map's '#' cells stay
    /// wall; keep them clear of the door.
    /// </summary>
    public static LevelLayout GenerateWithArena(LevelSettings settings, int seed, ArenaMap map)
    {
        System.Random rng = new System.Random(seed);
        for (int attempt = 0; attempt < 12; attempt++)
        {
            LevelLayout layout = TryGenerate(settings, rng);
            LevelLayout withArena = layout != null ? AttachArena(layout, settings, map) : null;
            if (withArena != null)
            {
                return withArena;
            }
        }

        Debug.LogError("BspGenerator: could not build a boss arena layout; check LevelSettings sizes.");
        return null;
    }

    private static LevelLayout AttachArena(LevelLayout bsp, LevelSettings s, ArenaMap map)
    {
        Vector2Int size = map.Size;
        int width = bsp.Width + size.x + 1;          // the BSP map's right wall, the arena, its own wall
        int height = Mathf.Max(bsp.Height, size.y + 2);
        int shiftY = (height - bsp.Height) / 2;      // centre the BSP map if the arena is taller

        LevelLayout layout = new LevelLayout { Width = width, Height = height, Floor = new bool[width, height] };
        for (int x = 0; x < bsp.Width; x++)
        {
            for (int y = 0; y < bsp.Height; y++)
            {
                layout.Floor[x, y + shiftY] = bsp.Floor[x, y];
            }
        }

        foreach (RectInt room in bsp.Rooms)
        {
            layout.Rooms.Add(new RectInt(room.x, room.y + shiftY, room.width, room.height));
        }

        RectInt arena = new RectInt(bsp.Width, (height - size.y) / 2, size.x, size.y);
        FillRect(layout, arena.xMin, arena.yMin, arena.xMax - 1, arena.yMax - 1);
        foreach (Vector2Int wall in map.Walls)
        {
            layout.Floor[arena.xMin + wall.x, arena.yMin + wall.y] = false;
        }

        // Join the room that reaches furthest right (ties: nearest the arena's middle row) with a
        // straight fairway into the arena's left wall, kept clear of the arena's corners.
        int join = 0;
        for (int i = 1; i < layout.Rooms.Count; i++)
        {
            RectInt r = layout.Rooms[i], best = layout.Rooms[join];
            if (r.xMax > best.xMax || (r.xMax == best.xMax &&
                Mathf.Abs(r.center.y - arena.center.y) < Mathf.Abs(best.center.y - arena.center.y)))
            {
                join = i;
            }
        }

        RectInt from = layout.Rooms[join];
        Vector2Int start = LevelLayout.RoomCenter(from);
        int lo = -(s.corridorWidth / 2);
        int hi = lo + s.corridorWidth - 1;
        // The door's rows stay 3 tiles clear of the arena's top and bottom walls.
        int minY = arena.yMin + 3 - lo, maxY = arena.yMax - 4 - hi;
        int sharedMin = Mathf.Max(minY, from.yMin - lo), sharedMax = Mathf.Min(maxY, from.yMax - 1 - hi);
        int doorY;
        if (sharedMin <= sharedMax)
        {
            // The room spans rows the door can use: the fairway runs straight out of its side.
            doorY = Mathf.Clamp(Mathf.RoundToInt(arena.center.y), sharedMin, sharedMax);
            FillRect(layout, from.xMax - 1, doorY + lo, arena.xMin - 1, doorY + hi);
        }
        else
        {
            // Out of the room vertically first, then across.
            doorY = Mathf.Clamp(start.y, minY, maxY);
            FillRect(layout, start.x + lo, Mathf.Min(start.y, doorY) + lo, start.x + hi, Mathf.Max(start.y, doorY) + hi);
            FillRect(layout, start.x + lo, doorY + lo, arena.xMin - 1, doorY + hi);
        }

        int arenaIndex = layout.Rooms.Count;
        layout.Rooms.Add(arena);
        layout.GreenRoom = arenaIndex;

        // The tee is the room furthest (walking) from the arena.
        int[,] fromArena = Bfs(layout, LevelLayout.RoomCenter(arena), out _);
        int tee = -1, teeDistance = -1;
        for (int i = 0; i < arenaIndex; i++)
        {
            Vector2Int c = LevelLayout.RoomCenter(layout.Rooms[i]);
            if (fromArena[c.x, c.y] > teeDistance)
            {
                teeDistance = fromArena[c.x, c.y];
                tee = i;
            }
        }

        if (tee < 0)
        {
            return null;
        }

        layout.TeeRoom = tee;
        layout.TeeCell = LevelLayout.RoomCenter(layout.Rooms[tee]);
        layout.DistanceFromTee = Bfs(layout, layout.TeeCell, out int[,] parent);

        layout.CupCell = arena.min + map.CupCell;
        if (layout.DistanceFromTee[layout.CupCell.x, layout.CupCell.y] < 0)
        {
            return null;
        }

        TraceRoute(layout, parent);
        SetPar(layout, s);
        return layout;
    }

    /// <summary>Floor every cell in the inclusive rectangle, never the map's outermost ring.</summary>
    private static void FillRect(LevelLayout layout, int x0, int y0, int x1, int y1)
    {
        Carve(layout, x0, y0, x1, y1);
    }

    private static LevelLayout TryGenerate(LevelSettings s, System.Random rng)
    {
        LevelLayout layout = new LevelLayout
        {
            Width = s.width,
            Height = s.height,
            Floor = new bool[s.width, s.height],
        };

        Node root = new Node { Rect = new RectInt(0, 0, s.width, s.height) };
        Split(root, 0, s, rng);
        PlaceRooms(root, layout, s, rng);

        if (layout.Rooms.Count < 2)
        {
            return null;
        }

        foreach (RectInt room in layout.Rooms)
        {
            Carve(layout, room.xMin, room.yMin, room.xMax - 1, room.yMax - 1);
        }

        Connect(root, layout, s, rng);
        return ChooseTeeAndGreen(layout, s, rng) ? layout : null;
    }

    // ------------------------------------------------------------------ 1. split

    private static void Split(Node node, int depth, LevelSettings s, System.Random rng)
    {
        if (depth >= s.maxDepth)
        {
            return;
        }

        int w = node.Rect.width;
        int h = node.Rect.height;
        bool canCutX = w >= s.minLeafSize * 2;
        bool canCutY = h >= s.minLeafSize * 2;

        if (!canCutX && !canCutY)
        {
            return;
        }

        if (depth >= 2 && rng.NextDouble() < s.earlyStopChance)
        {
            return;
        }

        bool cutX;
        if (canCutX && canCutY)
        {
            float ratio = w / (float)h;
            cutX = ratio > 1.25f || (ratio >= 0.8f && rng.NextDouble() < 0.5);
        }
        else
        {
            cutX = canCutX;
        }

        RectInt r = node.Rect;
        if (cutX)
        {
            int cut = rng.Next(s.minLeafSize, w - s.minLeafSize + 1);
            node.Left = new Node { Rect = new RectInt(r.x, r.y, cut, h) };
            node.Right = new Node { Rect = new RectInt(r.x + cut, r.y, w - cut, h) };
        }
        else
        {
            int cut = rng.Next(s.minLeafSize, h - s.minLeafSize + 1);
            node.Left = new Node { Rect = new RectInt(r.x, r.y, w, cut) };
            node.Right = new Node { Rect = new RectInt(r.x, r.y + cut, w, h - cut) };
        }

        Split(node.Left, depth + 1, s, rng);
        Split(node.Right, depth + 1, s, rng);
    }

    // ------------------------------------------------------------------ 2. rooms

    private static void PlaceRooms(Node node, LevelLayout layout, LevelSettings s, System.Random rng)
    {
        if (!node.IsLeaf)
        {
            PlaceRooms(node.Left, layout, s, rng);
            PlaceRooms(node.Right, layout, s, rng);
            return;
        }

        // Keep a one-tile wall on every side of the leaf, so neighbouring rooms never merge.
        RectInt r = node.Rect;
        int maxW = Mathf.Min(s.maxRoomWidth, r.width - 2);
        int maxH = Mathf.Min(s.maxRoomHeight, r.height - 2);
        if (maxW < 4 || maxH < 4)
        {
            return;
        }

        int rw = rng.Next(Mathf.Min(s.minRoomSize, maxW), maxW + 1);
        int rh = rng.Next(Mathf.Min(s.minRoomSize, maxH), maxH + 1);
        int rx = r.x + 1 + rng.Next(0, r.width - 2 - rw + 1);
        int ry = r.y + 1 + rng.Next(0, r.height - 2 - rh + 1);

        node.Room = layout.Rooms.Count;
        layout.Rooms.Add(new RectInt(rx, ry, rw, rh));
    }

    // ------------------------------------------------------------------ 3. corridors

    private static List<int> Connect(Node node, LevelLayout layout, LevelSettings s, System.Random rng)
    {
        if (node.IsLeaf)
        {
            List<int> single = new List<int>();
            if (node.Room >= 0)
            {
                single.Add(node.Room);
            }

            return single;
        }

        List<int> left = Connect(node.Left, layout, s, rng);
        List<int> right = Connect(node.Right, layout, s, rng);

        if (left.Count > 0 && right.Count > 0)
        {
            // Join the closest pair of rooms across the split so fairways stay short.
            int bestA = left[0], bestB = right[0], bestDistance = int.MaxValue;
            foreach (int a in left)
            {
                foreach (int b in right)
                {
                    Vector2Int ca = LevelLayout.RoomCenter(layout.Rooms[a]);
                    Vector2Int cb = LevelLayout.RoomCenter(layout.Rooms[b]);
                    int d = Mathf.Abs(ca.x - cb.x) + Mathf.Abs(ca.y - cb.y);
                    if (d < bestDistance)
                    {
                        bestDistance = d;
                        bestA = a;
                        bestB = b;
                    }
                }
            }

            CarveCorridor(layout, LevelLayout.RoomCenter(layout.Rooms[bestA]),
                LevelLayout.RoomCenter(layout.Rooms[bestB]), s.corridorWidth, rng.NextDouble() < 0.5);
        }

        left.AddRange(right);
        return left;
    }

    private static void CarveCorridor(LevelLayout layout, Vector2Int from, Vector2Int to, int width, bool horizontalFirst)
    {
        int lo = -(width / 2);
        int hi = lo + width - 1;
        Vector2Int corner = horizontalFirst ? new Vector2Int(to.x, from.y) : new Vector2Int(from.x, to.y);

        CarveLeg(layout, from, corner, lo, hi);
        CarveLeg(layout, corner, to, lo, hi);
    }

    private static void CarveLeg(LevelLayout layout, Vector2Int a, Vector2Int b, int lo, int hi)
    {
        // Each leg is a thick line; extending it by the half-width fills the elbow.
        int x0 = Mathf.Min(a.x, b.x) + lo;
        int x1 = Mathf.Max(a.x, b.x) + hi;
        int y0 = Mathf.Min(a.y, b.y) + lo;
        int y1 = Mathf.Max(a.y, b.y) + hi;
        Carve(layout, x0, y0, x1, y1);
    }

    private static void Carve(LevelLayout layout, int x0, int y0, int x1, int y1)
    {
        // Never carve the outermost ring: the course is always walled in.
        x0 = Mathf.Max(x0, 1);
        y0 = Mathf.Max(y0, 1);
        x1 = Mathf.Min(x1, layout.Width - 2);
        y1 = Mathf.Min(y1, layout.Height - 2);

        for (int x = x0; x <= x1; x++)
        {
            for (int y = y0; y <= y1; y++)
            {
                layout.Floor[x, y] = true;
            }
        }
    }

    // ------------------------------------------------------------------ 4. tee, green, cup, par

    private static bool ChooseTeeAndGreen(LevelLayout layout, LevelSettings s, System.Random rng)
    {
        // Double sweep: the room furthest from any room is one end of the longest route;
        // the room furthest from that is the other end.
        Vector2Int start = LevelLayout.RoomCenter(layout.Rooms[rng.Next(layout.Rooms.Count)]);
        int[,] dist = Bfs(layout, start, out _);
        int tee = FurthestRoom(layout, dist);

        layout.TeeRoom = tee;
        layout.TeeCell = LevelLayout.RoomCenter(layout.Rooms[tee]);

        dist = Bfs(layout, layout.TeeCell, out int[,] parent);
        int green = FurthestRoom(layout, dist);
        if (green < 0 || green == tee)
        {
            return false;
        }

        layout.GreenRoom = green;
        layout.DistanceFromTee = dist;

        // Cup: the reachable cell on the green furthest from the tee, at least 2 tiles from the green's edge.
        RectInt g = layout.Rooms[green];
        int best = -1;
        for (int x = g.xMin + 2; x < g.xMax - 2; x++)
        {
            for (int y = g.yMin + 2; y < g.yMax - 2; y++)
            {
                if (dist[x, y] > best)
                {
                    best = dist[x, y];
                    layout.CupCell = new Vector2Int(x, y);
                }
            }
        }

        if (best < 0)
        {
            return false;
        }

        TraceRoute(layout, parent);
        SetPar(layout, s);
        return true;
    }

    /// <summary>Put the cup on another tile, in any room but the tee's: its room becomes the green, with its own route and par (par 3 holes).</summary>
    public static void MoveCup(LevelLayout layout, LevelSettings s, Vector2Int cell)
    {
        layout.CupCell = cell;
        layout.GreenRoom = layout.RoomAt(cell);
        Bfs(layout, layout.TeeCell, out int[,] parent);
        TraceRoute(layout, parent);
        SetPar(layout, s);
    }

    /// <summary>Route rooms: follow the BFS parents back from the cup to the tee.</summary>
    private static void TraceRoute(LevelLayout layout, int[,] parent)
    {
        layout.RouteRooms.Clear();
        HashSet<int> seen = new HashSet<int>();
        int index = layout.CupCell.x + layout.CupCell.y * layout.Width;
        int teeIndex = layout.TeeCell.x + layout.TeeCell.y * layout.Width;
        while (index >= 0)
        {
            Vector2Int cell = new Vector2Int(index % layout.Width, index / layout.Width);
            int room = layout.RoomAt(cell);
            if (room >= 0 && seen.Add(room))
            {
                layout.RouteRooms.Add(room);
            }

            if (index == teeIndex)
            {
                break;
            }

            index = parent[cell.x, cell.y];
        }

        layout.RouteRooms.Reverse();
    }

    // The rooms-only par; CourseGenerator adds the route's enemies once it has rolled the fights.
    private static void SetPar(LevelLayout layout, LevelSettings s)
    {
        layout.RouteEnemies = 0;
        layout.Par = s.ParFor(layout.RouteRooms.Count, 0);
    }

    private static int FurthestRoom(LevelLayout layout, int[,] dist)
    {
        int best = -1;
        int bestDistance = -1;
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            Vector2Int c = LevelLayout.RoomCenter(layout.Rooms[i]);
            if (dist[c.x, c.y] > bestDistance)
            {
                bestDistance = dist[c.x, c.y];
                best = i;
            }
        }

        return best;
    }

    /// <summary>Breadth-first walking distance over fairway tiles (4-connected).</summary>
    public static int[,] Bfs(LevelLayout layout, Vector2Int start, out int[,] parent)
    {
        int w = layout.Width;
        int h = layout.Height;
        int[,] dist = new int[w, h];
        parent = new int[w, h];
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                dist[x, y] = -1;
                parent[x, y] = -1;
            }
        }

        if (!layout.IsFloor(start))
        {
            return dist;
        }

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        dist[start.x, start.y] = 0;
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            foreach (Vector2Int d in Neighbours)
            {
                Vector2Int n = c + d;
                if (!layout.IsFloor(n) || dist[n.x, n.y] >= 0)
                {
                    continue;
                }

                dist[n.x, n.y] = dist[c.x, c.y] + 1;
                parent[n.x, n.y] = c.x + c.y * w;
                queue.Enqueue(n);
            }
        }

        return dist;
    }
}
