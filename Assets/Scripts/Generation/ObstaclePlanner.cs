using System;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>Bounce mushrooms: a cluster of 2-3 springy caps that puff dazing spores.</summary>
    Mushroom = 1 << 9,
    /// <summary>3-tile cover that two hard hits break.</summary>
    RottenLog = 1 << 10,
    /// <summary>A 4-tile log the ball can roll through end to end.</summary>
    HollowLog = 1 << 11,
    /// <summary>A 2-wide shallow stream that carries the ball downstream, into a pond or a drain.</summary>
    Creek = 1 << 12,
    /// <summary>A tree with a beehive: hit it and a swarm chases the nearest enemy.</summary>
    Beehive = 1 << 13,
    /// <summary>Two burrows in a room: the ball drops into one and pops out of the other.</summary>
    Warren = 1 << 14,
    /// <summary>Benches, ball washers, yardage posts and bins against the walls. Planned for every hole, not by bands.</summary>
    Furniture = 1 << 15,

    // Glacier Links (PLAN.md 15a). Its snowdrifts are Sand with the course's own art.
    /// <summary>A slick patch: the ball slides far. The only surface that also goes in combat rooms.</summary>
    IceSheet = 1 << 16,
    /// <summary>One tile of cover that two hard hits or a fire blast break.</summary>
    IceBlock = 1 << 22,

    /// <summary>Ice that cracks under fast balls and charging enemies, and opens into water (Pit).</summary>
    ThinIce = 1 << 18,
    /// <summary>A 2-wide chasm crossed by ice bridges: water, but deadly to enemies (Pit).</summary>
    Crevasse = 1 << 19,
    /// <summary>Icicles along a room's top wall: a hard bank shot shakes them down.</summary>
    Icicles = 1 << 20,
    /// <summary>A lane big snowballs roll down.</summary>
    SnowballLane = 1 << 21,
    /// <summary>A sprinkler that blows snow, and leaves drifts where it lands.</summary>
    SnowCannon = 1 << 23,
    /// <summary>A ramp that throws a fast ball 3 tiles, often over a pond.</summary>
    SkiJump = 1 << 24,
    /// <summary>A pool that heals a ball resting in it.</summary>
    HotSpring = 1 << 25,
}

/// <summary>One obstacle the planner decided on. Cells are tile coordinates (see LevelLayout).</summary>
public class PlannedObstacle
{
    public ObstacleKind Kind;
    public int Room;
    /// <summary>Bounding box of the footprint (sand / water / slope patch, 2x2 tree or windmill, mower lane, log, creek).</summary>
    public RectInt Area;
    /// <summary>Slope: downhill. Ski jump, snowball lane: the way they send things. Mower, logs, crevasse: along their length. Creek: downstream. Furniture: away from its wall.</summary>
    public Vector2Int Direction;
    /// <summary>Every cell the obstacle covers (a bumper cluster leaves gaps between its bumpers; a warren is its two burrows).</summary>
    public readonly List<Vector2Int> Cells = new List<Vector2Int>();
    /// <summary>Water that belongs to a dry obstacle: the pond at the end of a creek or behind a ski jump. Thin ice round a hot spring.</summary>
    public readonly List<Vector2Int> Wet = new List<Vector2Int>();
    /// <summary>Footbridge cells (part of Cells) that stay dry: across a creek, a pond or the island green's moat.</summary>
    public readonly List<Vector2Int> Bridge = new List<Vector2Int>();
    /// <summary>The way a bridge's walkway runs (for the plank art).</summary>
    public Vector2Int BridgeAxis;
    /// <summary>Furniture: 0 bench, 1 ball washer, 2 yardage post, 3 bin, 4 frozen fence, 5 warming hut (2x2).</summary>
    public int Variant;
}

public class ObstaclePlan
{
    public readonly List<PlannedObstacle> Obstacles = new List<PlannedObstacle>();
    /// <summary>Solid cells (trees, bushes, bumpers, windmills, sprinkler heads, mushrooms, logs, furniture).</summary>
    public readonly HashSet<Vector2Int> Blocked = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Water = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Sand = new HashSet<Vector2Int>();
    /// <summary>Creek cells (the shallow stream, bridges included).</summary>
    public readonly HashSet<Vector2Int> Creek = new HashSet<Vector2Int>();
    public readonly HashSet<Vector2Int> Ice = new HashSet<Vector2Int>();
    /// <summary>Thin ice that hasn't opened yet. It counts as water when planning, as it may become that.</summary>
    public readonly HashSet<Vector2Int> ThinIce = new HashSet<Vector2Int>();
    /// <summary>Crevasse cells, ice bridges included (the open ones are Water too).</summary>
    public readonly HashSet<Vector2Int> Chasm = new HashSet<Vector2Int>();
    /// <summary>Every cell some obstacle covers (decals keep off these).</summary>
    public readonly HashSet<Vector2Int> Used = new HashSet<Vector2Int>();
    /// <summary>The way an ace rolls on a par 3 hole (AceShot.Lane), which every obstacle keeps off. Null on other holes.</summary>
    public ICollection<Vector2Int> Lane;
    /// <summary>The room the hole card's set piece went in, or -1.</summary>
    public int SetPieceRoom = -1;
    /// <summary>How many of the set piece's parts were placed, out of how many it has (tests read these).</summary>
    public int SetPiecePlaced;
    public int SetPieceParts;

    /// <summary>Cells enemies must not spawn on: anything solid or wet, and thin ice.</summary>
    public bool IsNoSpawn(Vector2Int cell)
    {
        return Blocked.Contains(cell) || Water.Contains(cell) || ThinIce.Contains(cell);
    }

    /// <summary>Floor the ball can rest on for good: not solid, not water and not thin ice.</summary>
    public bool IsWalkable(LevelLayout layout, Vector2Int cell)
    {
        return layout.IsFloor(cell) && !IsNoSpawn(cell);
    }
}

/// <summary>
/// Decides where golf obstacles go in a generated hole. Pure logic (no Unity objects), so it can be
/// run over thousands of seeds in a test. Rules (PLAN.md, Phases 4 and 9b):
///  - the tee and green rooms stay clear (except the island green's moat), and so does a par 3's ace lane
///  - a hole card's set piece goes first, in its own room (CourseGenerator keeps fights out of it)
///  - locked combat rooms get cover to dodge behind: the band's min-max pieces, capped by the room's
///    size (one per TilesPerCover inner tiles), mostly trees, bushes and rotten logs; never ponds.
///    Where the band has ice sheets, most of them get a patch of ice as well, and half of them get one
///    of the Glacier's hazards that also hurt enemies (CombatHazards)
///  - other rooms are either hazard rooms (several obstacles) or fairway rooms (0-1)
///  - obstacles stay inside the room, one tile in from its edge, clear of every doorway,
///    and never touch each other; furniture goes against the walls last
///  - after every obstacle a flood fill checks that all open fairway is still reachable from the
///    tee; an obstacle that would cut anything off is taken back out. Logs count as solid, so the
///    hole never depends on breaking one or rolling through one.
/// </summary>
public static class ObstaclePlanner
{
    /// <summary>Feature cells keep this Chebyshev distance (or more) from doorway cells.</summary>
    private const int DoorClearance = 3;
    private const int AttemptsPerFeature = 12;
    private const int AttemptsPerSetPiecePart = 30;
    /// <summary>The Glacier's set pieces are bigger, so harder to fit.</summary>
    private const int AttemptsPerBigPart = 150;
    /// <summary>Chance a room gets a piece of furniture against a wall.</summary>
    private const double FurnitureChance = 0.5;
    /// <summary>Chance a combat room gets a patch of ice, in bands that have ice sheets.</summary>
    private const double CombatIceChance = 0.75;
    /// <summary>Chance that ice covers the whole room.</summary>
    private const double CombatRinkChance = 0.2;
    private const int MinIceCells = 6;
    /// <summary>Hazards that also go in combat rooms, as they can be turned on the enemies.</summary>
    private const ObstacleKind CombatHazards = ObstacleKind.ThinIce | ObstacleKind.Crevasse | ObstacleKind.Icicles | ObstacleKind.SnowballLane;
    /// <summary>Chance a combat room gets one of the band's CombatHazards.</summary>
    private const double CombatHazardChance = 0.5;
    /// <summary>A ski jump throws the ball this many tiles past its lip.</summary>
    public const int JumpTiles = 3;
    /// <summary>A warren's burrows are at least this far apart (tiles).</summary>
    private const float WarrenSpacing = 6f;
    /// <summary>A combat room gets at most one piece of cover per this many tiles inside it (a tile in from its edge).</summary>
    public const int TilesPerCover = 12;

    private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    public static ObstaclePlan Plan(LevelLayout layout, LevelSettings settings, ICollection<int> combatRooms, System.Random rng,
                                    HoleCard card = null, int setPieceRoom = -1, ICollection<Vector2Int> lane = null)
    {
        ObstaclePlan plan = new ObstaclePlan { Lane = lane };
        if (layout == null)
        {
            return plan;
        }

        HashSet<Vector2Int> doorways = FindDoorways(layout);
        // Footprints grown by one tile: nothing new may overlap these.
        HashSet<Vector2Int> reserved = new HashSet<Vector2Int>();
        ObstacleKind favoured = card != null ? card.Favoured : ObstacleKind.None;

        if (card != null && card.Piece != SetPiece.None && setPieceRoom >= 0)
        {
            PlaceSetPiece(card, setPieceRoom, layout, plan, doorways, reserved, combatRooms, rng);
        }

        if (settings.obstacles != ObstacleKind.None)
        {
            ObstacleKind decorKinds = settings.obstacles & (ObstacleKind.Tree | ObstacleKind.Bush | ObstacleKind.Bumper
                                                            | ObstacleKind.Mushroom | ObstacleKind.RottenLog | ObstacleKind.IceBlock);

            for (int room = 0; room < layout.Rooms.Count; room++)
            {
                if (room == layout.TeeRoom || room == layout.GreenRoom || room == plan.SetPieceRoom)
                {
                    continue;
                }

                int count;
                ObstacleKind allowed;
                bool combat = combatRooms != null && combatRooms.Contains(room);
                if (combat)
                {
                    int min = Mathf.Max(0, settings.minCombatDecor);
                    int max = Mathf.Max(min, settings.maxCombatDecor);
                    RectInt inner = Inner(layout.Rooms[room]);
                    int roomCap = Mathf.Max(1, inner.width * inner.height / TilesPerCover);
                    count = Mathf.Min(rng.Next(min, max + 1), roomCap);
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
                    allowed = settings.obstacles & ~(ObstacleKind.Mower | ObstacleKind.SnowballLane | ObstacleKind.Crevasse);
                }

                if (combat && (settings.obstacles & CombatHazards) != 0 && rng.NextDouble() < CombatHazardChance)
                {
                    TryPlace(PickKind(settings.obstacles & CombatHazards, favoured, rng), room, AttemptsPerSetPiecePart, layout, plan, doorways, reserved, rng);
                }

                for (int i = 0; i < count && allowed != ObstacleKind.None; i++)
                {
                    TryPlace(PickKind(allowed, favoured, rng, combat), room, AttemptsPerFeature, layout, plan, doorways, reserved, rng);
                }

                if (combat && (settings.obstacles & ObstacleKind.IceSheet) != 0 && rng.NextDouble() < CombatIceChance)
                {
                    if (rng.NextDouble() >= CombatRinkChance || !TryCommit(ProposeRink(layout, room), layout, plan, doorways, reserved))
                    {
                        TryPlace(ObstacleKind.IceSheet, room, AttemptsPerSetPiecePart, layout, plan, doorways, reserved, rng);
                    }
                }
            }
        }

        if (card != null && card.Piece == SetPiece.PenguinColony)
        {
            // A second room of ice, the biggest one left (a fight in it is welcome). Last, as ice goes round what's there.
            int second = -1;
            for (int room = 0; room < layout.Rooms.Count; room++)
            {
                if (room != plan.SetPieceRoom && room != layout.TeeRoom && room != layout.GreenRoom
                    && (second < 0 || Tiles(layout.Rooms[room]) > Tiles(layout.Rooms[second])))
                {
                    second = room;
                }
            }

            if (second >= 0)
            {
                TryCommit(ProposeRink(layout, second), layout, plan, doorways, reserved);
            }
        }

        PlanFurniture(layout, plan, doorways, reserved, rng, (settings.obstacles & ObstacleKind.IceSheet) != 0);
        return plan;
    }

    /// <summary>Up to <paramref name="attempts"/> random footprints for <paramref name="kind"/> in the room; true once one fits.</summary>
    private static bool TryPlace(ObstacleKind kind, int room, int attempts, LevelLayout layout, ObstaclePlan plan,
                                 HashSet<Vector2Int> doorways, HashSet<Vector2Int> reserved, System.Random rng)
    {
        for (int attempt = 0; attempt < attempts; attempt++)
        {
            PlannedObstacle candidate = Propose(kind, layout, room, rng);
            if (candidate != null && TryCommit(candidate, layout, plan, doorways, reserved))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ set pieces (hole cards)

    /// <summary>
    /// The room a hole card's set piece goes in: the green for the island green, else the biggest
    /// room on the route (not the tee or green), else the biggest other room. -1 if there's none.
    /// CourseGenerator calls this before rolling fights, so the room stays free of them.
    /// </summary>
    public static int ChooseSetPieceRoom(LevelLayout layout, HoleCard card)
    {
        if (layout == null || card == null || card.Piece == SetPiece.None)
        {
            return -1;
        }

        if (card.Piece == SetPiece.IslandGreen || card.Piece == SetPiece.FrozenIsland)
        {
            return layout.GreenRoom;
        }

        int best = -1;
        int bestScore = -1;
        for (int i = 0; i < layout.Rooms.Count; i++)
        {
            if (i == layout.TeeRoom || i == layout.GreenRoom)
            {
                continue;
            }

            RectInt r = layout.Rooms[i];
            int score = r.width * r.height + (layout.RouteRooms.Contains(i) ? 10000 : 0);
            if (score > bestScore)
            {
                bestScore = score;
                best = i;
            }
        }

        return best;
    }

    private static void PlaceSetPiece(HoleCard card, int room, LevelLayout layout, ObstaclePlan plan, HashSet<Vector2Int> doorways,
                                      HashSet<Vector2Int> reserved, ICollection<int> combatRooms, System.Random rng)
    {
        plan.SetPieceRoom = room;
        ObstacleKind[] items = card.Items;
        plan.SetPieceParts = items.Length;
        int attempts = card.Piece >= SetPiece.FrozenPond ? AttemptsPerBigPart : AttemptsPerSetPiecePart;

        if (card.Piece == SetPiece.IslandGreen || card.Piece == SetPiece.FrozenIsland)
        {
            plan.SetPieceParts = 1;
            ObstacleKind moat = card.Piece == SetPiece.FrozenIsland ? ObstacleKind.ThinIce : ObstacleKind.Water;
            // Try a full ring first, then a tighter one.
            if (TryCommit(ProposeMoat(layout, room, doorways, 2.0f, 3.1f, moat), layout, plan, doorways, reserved)
                || TryCommit(ProposeMoat(layout, room, doorways, 1.5f, 2.5f, moat), layout, plan, doorways, reserved))
            {
                plan.SetPiecePlaced = 1;
            }

            return;
        }

        if (card.Piece == SetPiece.MillPond || card.Piece == SetPiece.FrozenPond || card.Piece == SetPiece.HotSprings
            || card.Piece == SetPiece.Crevasse)
        {
            plan.SetPieceParts++;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                PlannedObstacle centrepiece =
                    card.Piece == SetPiece.HotSprings ? ProposeRingedSpring(layout, room, rng)
                    : card.Piece == SetPiece.Crevasse ? ProposeCrevasse(layout.Rooms[room], room, rng, doorways)
                    : ProposePond(layout, room, rng, card.Piece == SetPiece.FrozenPond);
                if (TryCommit(centrepiece, layout, plan, doorways, reserved))
                {
                    plan.SetPiecePlaced++;
                    break;
                }
            }
        }

        foreach (ObstacleKind kind in items)
        {
            if (TryPlace(kind, room, attempts, layout, plan, doorways, reserved, rng))
            {
                plan.SetPiecePlaced++;
            }
        }

        if (card.Piece == SetPiece.Rink || card.Piece == SetPiece.PenguinColony)
        {
            plan.SetPieceParts++;
            if (TryCommit(ProposeRink(layout, room), layout, plan, doorways, reserved))
            {
                plan.SetPiecePlaced++;
            }
        }

        if (card.Piece == SetPiece.BabblingBrook)
        {
            // The brook winds on through up to two more rooms without fights.
            int extra = 0;
            for (int other = 0; other < layout.Rooms.Count && extra < 2; other++)
            {
                if (other == room || other == layout.TeeRoom || other == layout.GreenRoom
                    || (combatRooms != null && combatRooms.Contains(other)))
                {
                    continue;
                }

                if (TryPlace(ObstacleKind.Creek, other, AttemptsPerSetPiecePart, layout, plan, doorways, reserved, rng))
                {
                    extra++;
                }
            }
        }
        else if (card.Piece == SetPiece.GroundskeepersYard)
        {
            // Ball washers along the yard's walls.
            for (int i = 0; i < 2; i++)
            {
                TryFurniture(layout, room, plan, doorways, reserved, rng, 1);
            }
        }
    }

    /// <summary>Ice from wall to wall (TryCommit leaves a snowy apron at each doorway).</summary>
    private static PlannedObstacle ProposeRink(LevelLayout layout, int room)
    {
        PlannedObstacle o = new PlannedObstacle { Kind = ObstacleKind.IceSheet, Room = room, Area = layout.Rooms[room] };
        AddRect(o, o.Area);
        return o;
    }

    private static int Tiles(RectInt room) => room.width * room.height;

    /// <summary>A hot spring in a ring of thin ice, with a snowy way in on one side (Hot Springs).</summary>
    private static PlannedObstacle ProposeRingedSpring(LevelLayout layout, int room, System.Random rng)
    {
        if (!PlaceRect(Inner(layout.Rooms[room]), 4, 4, rng, out RectInt ring))
        {
            return null;
        }

        PlannedObstacle o = new PlannedObstacle { Kind = ObstacleKind.HotSpring, Room = room, Area = new RectInt(ring.xMin + 1, ring.yMin + 1, 2, 2) };
        AddRect(o, o.Area);
        Vector2Int way = Dirs[rng.Next(4)];
        for (int x = ring.xMin; x < ring.xMax; x++)
        {
            for (int y = ring.yMin; y < ring.yMax; y++)
            {
                Vector2Int c = new Vector2Int(x, y);
                if (!o.Area.Contains(c) && !o.Area.Contains(c - way))
                {
                    o.Wet.Add(c);
                }
            }
        }

        return o;
    }

    /// <summary>
    /// A 2-wide chasm across <paramref name="within"/>, with an ice bridge over it, or two if it's long.
    /// With <paramref name="doorways"/> (the hole card's) it runs from wall to wall, apart from the
    /// ground round the doorways; otherwise it's 5-9 tiles long.
    /// </summary>
    private static PlannedObstacle ProposeCrevasse(RectInt within, int room, System.Random rng, HashSet<Vector2Int> doorways = null)
    {
        bool horizontal = rng.Next(2) == 0;
        int span = horizontal ? within.width : within.height;
        int length = doorways != null ? span : Mathf.Min(rng.Next(5, 10), span);
        PlannedObstacle o = new PlannedObstacle
        {
            Kind = ObstacleKind.Crevasse, Room = room,
            Direction = horizontal ? Vector2Int.right : Vector2Int.up, BridgeAxis = horizontal ? Vector2Int.up : Vector2Int.right,
        };
        if (length < 5 || !PlaceRect(within, horizontal ? length : 2, horizontal ? 2 : length, rng, out o.Area))
        {
            return null;
        }

        AddRect(o, o.Area);
        int first = length >= 8 ? rng.Next(1, length / 2 - 1) : rng.Next(1, length - 1);
        int second = length >= 8 ? rng.Next(length / 2 + 1, length - 1) : first;
        if (doorways != null)
        {
            o.Cells.RemoveAll(c => NearDoorway(c, doorways));
            if (o.Cells.Count < 8)
            {
                return null;
            }
        }

        foreach (Vector2Int c in o.Cells)
        {
            int along = horizontal ? c.x - o.Area.xMin : c.y - o.Area.yMin;
            if (along == first || along == second)
            {
                o.Bridge.Add(c);
            }
        }

        return o.Bridge.Count > 0 ? o : null;
    }

    /// <summary>
    /// A ramp 2 across and 2 long. Two in three jump a pond right behind it, 4 across and 2 deep; there's
    /// always open ground where the ball comes down (TryCommit checks).
    /// </summary>
    private static PlannedObstacle ProposeSkiJump(PlannedObstacle o, RectInt inner, System.Random rng)
    {
        o.Direction = Dirs[rng.Next(4)];
        if (!PlaceRect(inner, 2, 2, rng, out o.Area))
        {
            return null;
        }

        AddRect(o, o.Area);
        if (rng.Next(3) == 0)
        {
            return o;
        }

        Vector2Int side = o.Direction.x != 0 ? Vector2Int.up : Vector2Int.right;
        for (int depth = 1; depth <= 2; depth++)
        {
            for (int across = -1; across <= 2; across++)
            {
                Vector2Int c = EndCorner(o) + o.Direction * depth + side * across;
                if (!inner.Contains(c))
                {
                    return null;
                }

                o.Wet.Add(c);
            }
        }

        return o;
    }

    /// <summary>2-5 floor cells under a stretch of the room's top wall, the only one whose face shows.</summary>
    private static PlannedObstacle ProposeIcicles(PlannedObstacle o, LevelLayout layout, RectInt room, System.Random rng)
    {
        o.Direction = Vector2Int.down;
        if (!PlaceRect(new RectInt(room.xMin, room.yMax - 1, room.width, 1), rng.Next(2, 6), 1, rng, out o.Area))
        {
            return null;
        }

        AddRect(o, o.Area);
        return o.Cells.Exists(c => layout.IsFloor(c + Vector2Int.up)) ? null : o;
    }

    /// <summary>A big pond: with a footbridge across its short side (Mill Pond), or <paramref name="frozen"/> over (Frozen Pond).</summary>
    private static PlannedObstacle ProposePond(LevelLayout layout, int room, System.Random rng, bool frozen = false)
    {
        RectInt inner = Inner(layout.Rooms[room]);
        int[][] sizes = { new[] { 5, 4 }, new[] { 6, 3 }, new[] { 4, 4 }, new[] { 5, 3 } };
        int[] size = sizes[rng.Next(sizes.Length)];
        int w = size[0], h = size[1];
        if (rng.Next(2) == 0) (w, h) = (h, w);

        PlannedObstacle o = new PlannedObstacle { Kind = frozen ? ObstacleKind.ThinIce : ObstacleKind.Water, Room = room };
        if (!PlaceRect(inner, w, h, rng, out o.Area))
        {
            return null;
        }

        AddRect(o, o.Area);
        foreach (Vector2Int corner in Corners(o.Area))
        {
            o.Cells.Remove(corner); // rounded banks
        }

        if (frozen)
        {
            return o;
        }

        // The bridge spans the short side, through the middle.
        bool spanY = w >= h;
        o.BridgeAxis = spanY ? Vector2Int.up : Vector2Int.right;
        int mid = spanY ? o.Area.xMin + w / 2 : o.Area.yMin + h / 2;
        o.Bridge.AddRange(o.Cells.FindAll(c => (spanY ? c.x : c.y) == mid));

        // A bridge whose end lands on a removed corner would be odd; the corners are never in the middle.
        return o;
    }

    /// <summary>
    /// The island green's moat: water in a ring round the cup (distance <paramref name="inner"/> to
    /// <paramref name="outer"/>), with a one-tile bridge towards the green's entrance. The ring runs up
    /// to the walls; cells too close to a doorway are left dry. A moat of thin ice has snow for a bridge.
    /// </summary>
    private static PlannedObstacle ProposeMoat(LevelLayout layout, int room, HashSet<Vector2Int> doorways, float inner, float outer, ObstacleKind kind)
    {
        if (room < 0)
        {
            return null;
        }

        // The whole room, edge rows included: water running up to the walls leaves no way round.
        RectInt r = layout.Rooms[room];
        Vector2Int cup = layout.CupCell;

        // The entrance: the doorway into this room nearest the tee.
        Vector2Int entrance = cup;
        int bestDistance = int.MaxValue;
        foreach (Vector2Int door in doorways)
        {
            if (!Touches(layout.Rooms[room], door))
            {
                continue;
            }

            int d = layout.DistanceFromTee != null ? layout.DistanceFromTee[door.x, door.y] : 0;
            if (d >= 0 && d < bestDistance)
            {
                bestDistance = d;
                entrance = door;
            }
        }

        Vector2Int toDoor = entrance - cup;
        Vector2Int axis = Mathf.Abs(toDoor.x) >= Mathf.Abs(toDoor.y)
            ? new Vector2Int(toDoor.x >= 0 ? 1 : -1, 0)
            : new Vector2Int(0, toDoor.y >= 0 ? 1 : -1);

        PlannedObstacle o = new PlannedObstacle { Kind = kind, Room = room, BridgeAxis = axis.x != 0 ? Vector2Int.right : Vector2Int.up };
        int xMin = int.MaxValue, yMin = int.MaxValue, xMax = int.MinValue, yMax = int.MinValue;
        for (int x = r.xMin; x < r.xMax; x++)
        {
            for (int y = r.yMin; y < r.yMax; y++)
            {
                Vector2Int c = new Vector2Int(x, y);
                float d = Vector2.Distance(c, cup);
                if (d < inner || d >= outer || NearDoorway(c, doorways))
                {
                    continue;
                }

                Vector2Int off = c - cup;
                bool onBridge = axis.x != 0 ? off.y == 0 && Math.Sign(off.x) == axis.x : off.x == 0 && Math.Sign(off.y) == axis.y;
                o.Cells.Add(c);
                if (onBridge)
                {
                    o.Bridge.Add(c);
                }

                xMin = Mathf.Min(xMin, x); yMin = Mathf.Min(yMin, y);
                xMax = Mathf.Max(xMax, x); yMax = Mathf.Max(yMax, y);
            }
        }

        if (o.Cells.Count - o.Bridge.Count < 6)
        {
            return null;
        }

        o.Area = new RectInt(xMin, yMin, xMax - xMin + 1, yMax - yMin + 1);
        if (kind == ObstacleKind.ThinIce)
        {
            o.Cells.RemoveAll(o.Bridge.Contains);
            o.Bridge.Clear();
        }

        return o;
    }

    private static bool Touches(RectInt room, Vector2Int outside)
    {
        return (outside.x >= room.xMin && outside.x < room.xMax && (outside.y == room.yMin - 1 || outside.y == room.yMax))
            || (outside.y >= room.yMin && outside.y < room.yMax && (outside.x == room.xMin - 1 || outside.x == room.xMax));
    }

    // ------------------------------------------------------------------ choosing

    private static readonly ObstacleKind[] AllKinds =
    {
        ObstacleKind.Sand, ObstacleKind.Water, ObstacleKind.Tree, ObstacleKind.Bush, ObstacleKind.Bumper,
        ObstacleKind.Slope, ObstacleKind.Sprinkler, ObstacleKind.Windmill, ObstacleKind.Mower,
        ObstacleKind.Mushroom, ObstacleKind.RottenLog, ObstacleKind.HollowLog, ObstacleKind.Creek,
        ObstacleKind.Beehive, ObstacleKind.Warren, ObstacleKind.IceSheet, ObstacleKind.IceBlock,
        ObstacleKind.ThinIce, ObstacleKind.Crevasse, ObstacleKind.Icicles, ObstacleKind.SnowballLane,
        ObstacleKind.SnowCannon, ObstacleKind.SkiJump, ObstacleKind.HotSpring,
    };

    /// <summary>
    /// Relative weights: surfaces are the golf staples, so they come up the most. Combat rooms add
    /// plenty of cover on their own, so those stay light here. A hole card's favoured kinds count triple.
    /// In a combat room (<paramref name="combat"/>) solid cover that blocks charges and shots comes
    /// first: trees, bushes, rotten logs and ice blocks 4, mushrooms 2, bumpers 1.
    /// </summary>
    private static int Weight(ObstacleKind kind, ObstacleKind favoured, bool combat = false)
    {
        int weight;
        if (combat)
        {
            switch (kind)
            {
                case ObstacleKind.Tree:
                case ObstacleKind.Bush:
                case ObstacleKind.RottenLog:
                case ObstacleKind.IceBlock: weight = 4; break;
                case ObstacleKind.Mushroom: weight = 2; break;
                default: weight = 1; break; // bumpers
            }

            return (favoured & kind) != 0 ? weight * 3 : weight;
        }

        switch (kind)
        {
            case ObstacleKind.Sand:
            case ObstacleKind.IceSheet: weight = 8; break;
            case ObstacleKind.Water:
            case ObstacleKind.ThinIce: weight = 6; break;
            case ObstacleKind.Slope: weight = 5; break;
            case ObstacleKind.Sprinkler: weight = 4; break;
            case ObstacleKind.Windmill: weight = 4; break;
            case ObstacleKind.Mower: weight = 4; break;
            case ObstacleKind.Creek: weight = 4; break;
            case ObstacleKind.Crevasse:
            case ObstacleKind.SnowballLane:
            case ObstacleKind.SnowCannon:
            case ObstacleKind.SkiJump: weight = 4; break;
            case ObstacleKind.Icicles: weight = 3; break;
            case ObstacleKind.Tree: weight = 3; break;
            case ObstacleKind.Bumper: weight = 3; break;
            case ObstacleKind.Mushroom: weight = 3; break;
            case ObstacleKind.RottenLog:
            case ObstacleKind.IceBlock: weight = 3; break;
            case ObstacleKind.HollowLog: weight = 3; break;
            case ObstacleKind.Warren: weight = 3; break;
            default: weight = 2; break; // bush, beehive, hot spring
        }

        return (favoured & kind) != 0 ? weight * 3 : weight;
    }

    private static ObstacleKind PickKind(ObstacleKind allowed, ObstacleKind favoured, System.Random rng, bool combat = false)
    {
        int total = AllKinds.Where(kind => (allowed & kind) != 0).Sum(kind => Weight(kind, favoured, combat));

        if (total == 0)
        {
            return ObstacleKind.None;
        }

        int roll = rng.Next(total);
        foreach (ObstacleKind kind in AllKinds)
        {
            if ((allowed & kind) == 0) continue;
            roll -= Weight(kind, favoured, combat);
            if (roll < 0) return kind;
        }

        return ObstacleKind.None;
    }

    private static RectInt Inner(RectInt r)
    {
        return new RectInt(r.xMin + 1, r.yMin + 1, r.width - 2, r.height - 2);
    }

    /// <summary>A random footprint for <paramref name="kind"/> inside the room's interior (edge row excluded).</summary>
    private static PlannedObstacle Propose(ObstacleKind kind, LevelLayout layout, int room, System.Random rng)
    {
        RectInt inner = Inner(layout.Rooms[room]);
        PlannedObstacle o = new PlannedObstacle { Kind = kind, Room = room };

        switch (kind)
        {
            case ObstacleKind.Sand:
            case ObstacleKind.Water:
            case ObstacleKind.IceSheet:
            case ObstacleKind.ThinIce:
            {
                int grow = kind == ObstacleKind.IceSheet || kind == ObstacleKind.ThinIce ? 1 : 0; // ice comes a size bigger, to have room to slide
                int w = rng.Next(2 + grow, 5 + grow * 2), h = rng.Next(2 + grow, 4 + grow * 2);
                if (rng.Next(2) == 0) (w, h) = (h, w);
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
            case ObstacleKind.Beehive:
            case ObstacleKind.HotSpring:
                if (!PlaceRect(inner, 2, 2, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;

            case ObstacleKind.Bush:
            case ObstacleKind.Sprinkler:
            case ObstacleKind.SnowCannon:
            case ObstacleKind.IceBlock:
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
                    AddTriangle(o, rng);
                }

                break;

            case ObstacleKind.Mushroom:
                // A cluster of caps with one-tile gaps the ball can thread: a triangle or a diagonal pair.
                if (!PlaceRect(inner, 3, 3, rng, out o.Area)) return null;
                if (rng.Next(5) < 3)
                {
                    AddTriangle(o, rng);
                }
                else
                {
                    Vector2Int b = o.Area.min;
                    bool rising = rng.Next(2) == 0;
                    o.Cells.Add(new Vector2Int(b.x, rising ? b.y : b.y + 2));
                    o.Cells.Add(new Vector2Int(b.x + 2, rising ? b.y + 2 : b.y));
                }

                break;

            case ObstacleKind.SnowballLane:
            {
                o.Direction = Dirs[rng.Next(4)];
                bool horizontal = o.Direction.x != 0;
                int length = rng.Next(5, 10);
                if (!PlaceRect(inner, horizontal ? length : 1, horizontal ? 1 : length, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;
            }

            case ObstacleKind.Mower:
            {
                bool horizontal = rng.Next(2) == 0;
                int length = rng.Next(4, 8);
                o.Direction = horizontal ? Vector2Int.right : Vector2Int.up;
                if (!PlaceRect(inner, horizontal ? length : 1, horizontal ? 1 : length, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;
            }

            case ObstacleKind.RottenLog:
            case ObstacleKind.HollowLog:
            {
                bool horizontal = rng.Next(2) == 0;
                int length = kind == ObstacleKind.RottenLog ? 3 : 4;
                o.Direction = horizontal ? Vector2Int.right : Vector2Int.up;
                if (!PlaceRect(inner, horizontal ? length : 1, horizontal ? 1 : length, rng, out o.Area)) return null;
                AddRect(o, o.Area);
                break;
            }

            case ObstacleKind.Warren:
            {
                if (!PlaceRect(inner, 1, 1, rng, out RectInt first)) return null;
                Vector2Int a = first.min;
                for (int tries = 0; tries < 10; tries++)
                {
                    PlaceRect(inner, 1, 1, rng, out RectInt second);
                    Vector2Int b = second.min;
                    if (Vector2.Distance(a, b) >= WarrenSpacing)
                    {
                        o.Cells.Add(a);
                        o.Cells.Add(b);
                        o.Area = new RectInt(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Abs(a.x - b.x) + 1, Mathf.Abs(a.y - b.y) + 1);
                        return o;
                    }
                }

                return null;
            }

            case ObstacleKind.Creek:
                return ProposeCreek(o, inner, rng);

            case ObstacleKind.Crevasse:
                return ProposeCrevasse(inner, room, rng);

            case ObstacleKind.SkiJump:
                return ProposeSkiJump(o, inner, rng);

            case ObstacleKind.Icicles:
                return ProposeIcicles(o, layout, layout.Rooms[room], rng);

            default:
                return null;
        }

        return o;
    }

    /// <summary>Triangle cluster in a 3x3 area (bumpers, mushrooms), pointing up or down.</summary>
    private static void AddTriangle(PlannedObstacle o, System.Random rng)
    {
        Vector2Int b = o.Area.min;
        bool pointUp = rng.Next(2) == 0;
        o.Cells.Add(new Vector2Int(b.x, pointUp ? b.y : b.y + 2));
        o.Cells.Add(new Vector2Int(b.x + 2, pointUp ? b.y : b.y + 2));
        o.Cells.Add(new Vector2Int(b.x + 1, pointUp ? b.y + 2 : b.y));
    }

    /// <summary>
    /// A 2-wide creek 5-9 tiles long flowing one way, with a footbridge across the middle. Half the
    /// time it runs into a pond (4 across, 2 deep) at its downstream end; otherwise it ends in a drain.
    /// </summary>
    private static PlannedObstacle ProposeCreek(PlannedObstacle o, RectInt inner, System.Random rng)
    {
        o.Direction = Dirs[rng.Next(4)];
        bool horizontal = o.Direction.x != 0;
        int span = horizontal ? inner.width : inner.height;
        bool pond = rng.Next(2) == 0;
        int length = Mathf.Min(rng.Next(5, 10), span - (pond ? 2 : 0));
        if (length < 5)
        {
            return null;
        }

        if (!PlaceRect(inner, horizontal ? length : 2, horizontal ? 2 : length, rng, out o.Area))
        {
            return null;
        }

        AddRect(o, o.Area);
        o.BridgeAxis = horizontal ? Vector2Int.up : Vector2Int.right;

        // Along-axis index of each cell, counted from upstream (0) to downstream (length - 1).
        int bridgeAt = rng.Next(2, length - 2);
        o.Bridge.AddRange(o.Cells.FindAll(c => AlongIndex(o, c) == bridgeAt));

        if (pond)
        {
            // Beyond the downstream end: 2 deep, 4 across (one past each bank).
            Vector2Int forward = o.Direction;
            Vector2Int side = horizontal ? Vector2Int.up : Vector2Int.right;
            Vector2Int endCorner = EndCorner(o);
            for (int depth = 1; depth <= 2; depth++)
            {
                for (int across = -1; across <= 2; across++)
                {
                    Vector2Int c = endCorner + forward * depth + side * across;
                    if (!inner.Contains(c))
                    {
                        return null;
                    }

                    o.Wet.Add(c);
                }
            }
        }

        return o;
    }

    /// <summary>0 at the creek's upstream row, length - 1 at its downstream row.</summary>
    public static int AlongIndex(PlannedObstacle creek, Vector2Int c)
    {
        Vector2Int d = creek.Direction;
        if (d.x > 0) return c.x - creek.Area.xMin;
        if (d.x < 0) return creek.Area.xMax - 1 - c.x;
        if (d.y > 0) return c.y - creek.Area.yMin;
        return creek.Area.yMax - 1 - c.y;
    }

    /// <summary>The downstream row's first cell (the lower or left bank).</summary>
    private static Vector2Int EndCorner(PlannedObstacle creek)
    {
        Vector2Int d = creek.Direction;
        if (d.x > 0) return new Vector2Int(creek.Area.xMax - 1, creek.Area.yMin);
        if (d.x < 0) return new Vector2Int(creek.Area.xMin, creek.Area.yMin);
        if (d.y > 0) return new Vector2Int(creek.Area.xMin, creek.Area.yMax - 1);
        return new Vector2Int(creek.Area.xMin, creek.Area.yMin);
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

    // ------------------------------------------------------------------ furniture

    /// <summary>
    /// Benches, ball washers, yardage posts and bins against the walls: about every other room
    /// (never the green, which may be a boss arena). Benches and washers stand against the top
    /// wall, where the 3/4 view shows them leaning on it; posts and bins go along any wall. A
    /// <paramref name="snowy"/> course adds frozen fences, and a warming hut in the tee room.
    /// </summary>
    private static void PlanFurniture(LevelLayout layout, ObstaclePlan plan, HashSet<Vector2Int> doorways,
                                      HashSet<Vector2Int> reserved, System.Random rng, bool snowy)
    {
        if (snowy)
        {
            TryHut(layout, plan, doorways, reserved, rng);
        }

        for (int room = 0; room < layout.Rooms.Count; room++)
        {
            if (room == layout.GreenRoom || rng.NextDouble() >= FurnitureChance)
            {
                continue;
            }

            TryFurniture(layout, room, plan, doorways, reserved, rng, snowy && rng.Next(3) == 0 ? 4 : -1);
        }
    }

    /// <summary>A warming hut (2x2) against the tee room's top wall, clear of the tee box.</summary>
    private static void TryHut(LevelLayout layout, ObstaclePlan plan, HashSet<Vector2Int> doorways, HashSet<Vector2Int> reserved, System.Random rng)
    {
        RectInt r = layout.Rooms[layout.TeeRoom];
        for (int attempt = 0; attempt < AttemptsPerSetPiecePart; attempt++)
        {
            PlannedObstacle hut = new PlannedObstacle
            {
                Kind = ObstacleKind.Furniture, Room = layout.TeeRoom, Direction = Vector2Int.down, Variant = 5,
                Area = new RectInt(r.xMin + rng.Next(r.width - 1), r.yMax - 2, 2, 2),
            };
            AddRect(hut, hut.Area);
            bool fits = hut.Cells.TrueForAll(c => (c.y < r.yMax - 1 || !layout.IsFloor(c + Vector2Int.up))
                                                  && (Mathf.Abs(c.x - layout.TeeCell.x) > 2 || Mathf.Abs(c.y - layout.TeeCell.y) > 2));
            if (fits && TryCommit(hut, layout, plan, doorways, reserved))
            {
                return;
            }
        }
    }

    private static bool TryFurniture(LevelLayout layout, int room, ObstaclePlan plan, HashSet<Vector2Int> doorways,
                                     HashSet<Vector2Int> reserved, System.Random rng, int variant)
    {
        RectInt r = layout.Rooms[room];
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int side = rng.Next(4); // 0 top, 1 bottom, 2 left, 3 right
            if (variant >= 0 && variant <= 1)
            {
                side = 0;
            }

            Vector2Int cell;
            Vector2Int inward;
            switch (side)
            {
                case 0: cell = new Vector2Int(r.xMin + 1 + rng.Next(Mathf.Max(1, r.width - 2)), r.yMax - 1); inward = Vector2Int.down; break;
                case 1: cell = new Vector2Int(r.xMin + 1 + rng.Next(Mathf.Max(1, r.width - 2)), r.yMin); inward = Vector2Int.up; break;
                case 2: cell = new Vector2Int(r.xMin, r.yMin + 1 + rng.Next(Mathf.Max(1, r.height - 2))); inward = Vector2Int.right; break;
                default: cell = new Vector2Int(r.xMax - 1, r.yMin + 1 + rng.Next(Mathf.Max(1, r.height - 2))); inward = Vector2Int.left; break;
            }

            // Against a real wall, and off the tee box.
            if (layout.IsFloor(cell - inward) || (Mathf.Abs(cell.x - layout.TeeCell.x) <= 2 && Mathf.Abs(cell.y - layout.TeeCell.y) <= 2))
            {
                continue;
            }

            int pick = variant >= 0 ? variant : (side == 0 ? rng.Next(4) : 2 + rng.Next(2));
            PlannedObstacle o = new PlannedObstacle
            {
                Kind = ObstacleKind.Furniture, Room = room, Direction = inward, Variant = pick, Area = new RectInt(cell, Vector2Int.one),
            };
            o.Cells.Add(cell);
            if (TryCommit(o, layout, plan, doorways, reserved))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ validating

    private static bool TryCommit(PlannedObstacle o, LevelLayout layout, ObstaclePlan plan,
                                  HashSet<Vector2Int> doorways, HashSet<Vector2Int> reserved)
    {
        if (o == null)
        {
            return false;
        }

        bool ice = o.Kind == ObstacleKind.IceSheet;
        if (ice)
        {
            // Ice blocks nothing: it runs on under solid props, and stops short of doorways and other surfaces.
            o.Cells.RemoveAll(c => !layout.IsFloor(c) || NearDoorway(c, doorways)
                                   || plan.Obstacles.Exists(other => !IsSolid(other.Kind) && other.Kind != ObstacleKind.Icicles && (other.Cells.Contains(c) || other.Wet.Contains(c))));
            if (o.Cells.Count < MinIceCells)
            {
                return false;
            }
        }

        int clearance = o.Kind == ObstacleKind.Icicles ? 2 : DoorClearance; // they block nothing, so just not beside a doorway
        foreach (Vector2Int c in Footprint(o))
        {
            if (!layout.IsFloor(c) || (reserved.Contains(c) && !ice) || c == layout.TeeCell || c == layout.CupCell
                || NearDoorway(c, doorways, clearance))
            {
                return false;
            }
        }

        if (plan.Lane != null && BlocksLane(o, plan.Lane))
        {
            return false;
        }

        // A slope or a creek without a pond must drain onto open fairway, or the ball would sit
        // pinned against a rail.
        if (o.Kind == ObstacleKind.Slope || (o.Kind == ObstacleKind.Creek && o.Wet.Count == 0))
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

        // A ski jump needs open ground where the ball comes down: the tiles past its flight.
        if (o.Kind == ObstacleKind.SkiJump)
        {
            foreach (Vector2Int c in o.Cells)
            {
                Vector2Int landing = c + o.Direction * JumpTiles;
                if (!o.Area.Contains(c + o.Direction)
                    && (!plan.IsWalkable(layout, landing) || !plan.IsWalkable(layout, landing + o.Direction)))
                {
                    return false;
                }
            }
        }

        List<Vector2Int> solid = new List<Vector2Int>();
        List<Vector2Int> wet = new List<Vector2Int>();
        // Thin ice may open, so nothing can depend on crossing it either.
        HashSet<Vector2Int> wetCells = o.Kind == ObstacleKind.ThinIce || o.Kind == ObstacleKind.HotSpring ? plan.ThinIce : plan.Water;
        if (IsSolid(o.Kind))
        {
            solid.AddRange(o.Cells);
        }
        else if (o.Kind == ObstacleKind.Water || o.Kind == ObstacleKind.ThinIce || o.Kind == ObstacleKind.Crevasse)
        {
            wet.AddRange(o.Cells.FindAll(c => !o.Bridge.Contains(c)));
        }

        wet.AddRange(o.Wet);

        if (solid.Count > 0 || wet.Count > 0)
        {
            List<Vector2Int> addedSolid = new List<Vector2Int>();
            List<Vector2Int> addedWet = new List<Vector2Int>();
            foreach (Vector2Int c in solid)
            {
                if (plan.Blocked.Add(c)) addedSolid.Add(c);
            }

            foreach (Vector2Int c in wet)
            {
                if (wetCells.Add(c)) addedWet.Add(c);
            }

            if (!AllFairwayReachable(layout, plan) || !RoomStaysWhole(layout, plan, o.Room))
            {
                foreach (Vector2Int c in addedSolid) plan.Blocked.Remove(c);
                foreach (Vector2Int c in addedWet) wetCells.Remove(c);
                return false;
            }
        }

        if (o.Kind == ObstacleKind.Sand)
        {
            foreach (Vector2Int c in o.Cells) plan.Sand.Add(c);
        }
        else if (o.Kind == ObstacleKind.IceSheet)
        {
            foreach (Vector2Int c in o.Cells) plan.Ice.Add(c);
        }
        else if (o.Kind == ObstacleKind.Creek)
        {
            foreach (Vector2Int c in o.Cells) plan.Creek.Add(c);
        }
        else if (o.Kind == ObstacleKind.Crevasse)
        {
            foreach (Vector2Int c in o.Cells) plan.Chasm.Add(c);
        }

        foreach (Vector2Int c in Footprint(o))
        {
            plan.Used.Add(c);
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

    /// <summary>On the lane, or a jet that would sweep over it.</summary>
    private static bool BlocksLane(PlannedObstacle o, ICollection<Vector2Int> lane)
    {
        if (o.Kind == ObstacleKind.Sprinkler || o.Kind == ObstacleKind.SnowCannon)
        {
            return lane.Any(c => Vector2Int.Distance(c, o.Area.min) < Sprinkler.Reach + 1.5f);
        }

        return Footprint(o).Any(lane.Contains);
    }

    /// <summary>Kinds whose cells stop the ball (the reach check treats logs as solid: no hole depends on them).</summary>
    private static bool IsSolid(ObstacleKind kind)
    {
        switch (kind)
        {
            case ObstacleKind.Tree:
            case ObstacleKind.Bush:
            case ObstacleKind.Bumper:
            case ObstacleKind.Windmill:
            case ObstacleKind.Sprinkler:
            case ObstacleKind.SnowCannon:
            case ObstacleKind.Mushroom:
            case ObstacleKind.RottenLog:
            case ObstacleKind.HollowLog:
            case ObstacleKind.Beehive:
            case ObstacleKind.IceBlock:
            case ObstacleKind.Furniture:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Cells kept apart from other obstacles: a cluster reserves its whole 3x3, a creek its pond too.</summary>
    private static IEnumerable<Vector2Int> Footprint(PlannedObstacle o)
    {
        if ((o.Kind == ObstacleKind.Bumper || o.Kind == ObstacleKind.Mushroom) && o.Cells.Count > 1)
        {
            List<Vector2Int> all = new List<Vector2Int>();
            foreach (Vector2Int c in o.Area.allPositionsWithin)
            {
                all.Add(c);
            }

            return all;
        }

        if (o.Wet.Count > 0)
        {
            List<Vector2Int> all = new List<Vector2Int>(o.Cells);
            all.AddRange(o.Wet);
            return all;
        }

        return o.Cells;
    }

    private static bool NearDoorway(Vector2Int cell, HashSet<Vector2Int> doorways, int clearance = DoorClearance)
    {
        for (int dx = -clearance + 1; dx < clearance; dx++)
        {
            for (int dy = -clearance + 1; dy < clearance; dy++)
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

    /// <summary>
    /// A room with thin ice or a crevasse must stay in one piece on its own: its gates lock, so a way round
    /// through another room is no help to a ball cut off from the enemies. (Other rooms aren't checked.)
    /// </summary>
    public static bool RoomStaysWhole(LevelLayout layout, ObstaclePlan plan, int room)
    {
        RectInt r = layout.Rooms[room];
        HashSet<Vector2Int> open = new HashSet<Vector2Int>();
        bool pits = false;
        foreach (Vector2Int c in r.allPositionsWithin)
        {
            pits |= plan.ThinIce.Contains(c) || plan.Chasm.Contains(c);
            if (plan.IsWalkable(layout, c)) open.Add(c);
        }

        if (!pits || open.Count == 0)
        {
            return true;
        }

        Queue<Vector2Int> queue = new Queue<Vector2Int>();
        queue.Enqueue(open.First());

        open.Remove(queue.Peek());
        while (queue.Count > 0)
        {
            Vector2Int c = queue.Dequeue();
            foreach (Vector2Int d in Dirs)
            {
                if (open.Remove(c + d)) queue.Enqueue(c + d);
            }
        }

        return open.Count == 0;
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
