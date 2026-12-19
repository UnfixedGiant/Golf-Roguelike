using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The result of generating one hole: which tiles are fairway, the rooms, and where the
/// tee and cup are. Pure data, no Unity objects, so it is easy to test and debug.
/// Cell (x, y) covers world space [x, x+1] x [y, y+1].
/// </summary>
public class LevelLayout
{
    public int Width;
    public int Height;
    public int Seed;
    public bool[,] Floor;
    public readonly List<RectInt> Rooms = new List<RectInt>();

    public int TeeRoom = -1;
    public int GreenRoom = -1;
    public Vector2Int TeeCell;
    public Vector2Int CupCell;

    /// <summary>Rooms the shortest route from tee to cup passes through (tee and green included).</summary>
    public readonly List<int> RouteRooms = new List<int>();
    /// <summary>Enemies in the locked rooms on the route (CourseGenerator; ambushers included, side rooms not).</summary>
    public int RouteEnemies;
    /// <summary>LevelSettings.ParFor(route rooms, route enemies), plus a boss hole's extra par.</summary>
    public int Par;

    /// <summary>Tile distance from the tee for every floor cell (-1 = unreachable).</summary>
    public int[,] DistanceFromTee;

    public bool IsFloor(int x, int y)
    {
        return x >= 0 && y >= 0 && x < Width && y < Height && Floor[x, y];
    }

    public bool IsFloor(Vector2Int cell)
    {
        return IsFloor(cell.x, cell.y);
    }

    public static Vector2 CellCenter(Vector2Int cell)
    {
        return new Vector2(cell.x + 0.5f, cell.y + 0.5f);
    }

    public int RoomAt(Vector2Int cell)
    {
        for (int i = 0; i < Rooms.Count; i++)
        {
            if (Rooms[i].Contains(cell))
            {
                return i;
            }
        }

        return -1;
    }

    public static Vector2Int RoomCenter(RectInt room)
    {
        return new Vector2Int(room.x + room.width / 2, room.y + room.height / 2);
    }
}
