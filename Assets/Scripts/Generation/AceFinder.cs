using System.Collections.Generic;
using UnityEngine;

/// <summary>A shot from the tee that goes in the cup in one (par 3 holes).</summary>
public class AceShot
{
    public Vector2Int Cup;
    public Vector2 Direction;
    /// <summary>How far the shot is pulled back (0-1), with the Putter and no extra shot power.</summary>
    public float Power;
    /// <summary>Walls it comes off on the way.</summary>
    public int Bounces;
    /// <summary>Tiles it rolls.</summary>
    public float Distance;
    /// <summary>All the degrees the aim can span with this power and still go in.</summary>
    public float AimWindow;
    /// <summary>The share of full power the pull can span with this aim and still go in.</summary>
    public float PowerWindow;
    /// <summary>Every tile the ball touches on the way, for any aim in the window. Nothing may stand or lie on these.</summary>
    public readonly HashSet<Vector2Int> Lane = new HashSet<Vector2Int>();
}

/// <summary>
/// Finds a cup for a par 3 hole that can be aced from the tee. It rolls a fan of full shots from the tee, notes
/// which tiles each one could drop into, then picks one of those tiles and measures how far off the shot can be
/// and still go in. Pure logic: it replays the ball's own physics (Ball.FixedUpdate, Cup, Box2D's damping and
/// bounce) over the bare layout, so obstacles have to stay off the lane it hands back.
/// Deterministic for a given seed.
/// </summary>
public class AceFinder
{
    // The ball (Player.prefab), the cup and the physics settings; Par3Test checks these still match.
    public const float BallRadius = 0.144f;
    public const float LaunchSpeed = 14f;
    public const float RollingDrag = 0.6f;
    public const float SettleSpeed = 1.2f;
    public const float SettleDrag = 3.5f;
    public const float StopSpeed = 0.12f;
    public const float Bounciness = 0.7f;
    /// <summary>Walls stop a ball that hits them slower than this, rather than bouncing it (Physics2D.velocityThreshold).</summary>
    public const float BounceSpeed = 1f;
    public const float CaptureRadius = 0.24f;
    public const float CaptureSpeed = 5f;
    public const float GimmeRadius = 0.45f;
    public const float GimmeSpeed = 1.2f;
    public const float TimeStep = 0.02f;
    /// <summary>
    /// The walls' collider is made of several convex shapes that meet at tile edges, and a ball bouncing this close to
    /// such a seam (even on a flat wall) can touch both and go off at an odd angle.
    /// </summary>
    private const float SeamReach = 0.07f;

    private const float FanStep = 1f; // degrees between the fan's shots: under MinAimWindow, so it misses no fair ace
    private const int MaxBounces = 3;
    private const int MinWalk = 10; // tiles from tee to cup, on foot
    private const int MaxTries = 40; // cups measured per layout
    private const float AimStep = 0.1f, MinAimWindow = 1.5f, MaxAimWindow = 6f; // degrees
    private const float PowerStep = 0.01f, MinPowerWindow = 0.15f;
    private const float LaneMargin = 0.1f; // clear ground either side of the ball

    private class Candidate
    {
        public Vector2Int Cell;
        public float Degrees;
        public float Power;
        public int Bounces;
        public float Off;
        public double Order;
    }

    private readonly LevelLayout layout;
    private readonly float roughDrag;
    private readonly float greenRadius;
    private readonly float bounciness;
    private readonly float dragScale;
    private readonly bool[,] nearWall;
    private readonly int[,] roomAt; // -1 between rooms
    private readonly bool[,] fitsCup;
    private readonly Vector2 tee;

    private Vector2Int cup;
    private Vector2 cupCentre;
    private int greenRoom = -1;

    // The shot being rolled.
    private Vector2 position;
    private Vector2 velocity;
    private int bounces;
    private float rolled;

    /// <param name="bounciness">The ball's own right now: Rubber Core bends its way off a wall.</param>
    /// <param name="dragScale">The ball's DragMultiplier (Smooth Roll).</param>
    public AceFinder(LevelLayout layout, float roughDrag, float greenRadius, float bounciness = Bounciness, float dragScale = 1f)
    {
        this.bounciness = bounciness;
        this.dragScale = dragScale;
        this.layout = layout;
        this.roughDrag = roughDrag;
        this.greenRadius = greenRadius;
        tee = LevelLayout.CellCenter(layout.TeeCell);
        nearWall = new bool[layout.Width, layout.Height];
        roomAt = new int[layout.Width, layout.Height];
        fitsCup = new bool[layout.Width, layout.Height];
        for (int x = 0; x < layout.Width; x++)
        {
            for (int y = 0; y < layout.Height; y++)
            {
                roomAt[x, y] = -1;
                for (int i = 0; i < 9; i++)
                {
                    nearWall[x, y] |= !layout.IsFloor(x + i % 3 - 1, y + i / 3 - 1);
                }
            }
        }

        for (int room = 0; room < layout.Rooms.Count; room++)
        {
            RectInt r = layout.Rooms[room];
            for (int x = r.xMin; x < r.xMax; x++)
            {
                for (int y = r.yMin; y < r.yMax; y++)
                {
                    roomAt[x, y] = room;
                    // In another room than the tee, two tiles in from its edge as on every green, and not next door to the tee.
                    fitsCup[x, y] = room != layout.TeeRoom && layout.DistanceFromTee[x, y] >= MinWalk
                        && x >= r.xMin + 2 && x < r.xMax - 2 && y >= r.yMin + 2 && y < r.yMax - 2;
                }
            }
        }
    }

    /// <summary>
    /// A cup in another room and the shot that aces it, or null if this layout has none that is fair. Cups that can't
    /// be reached in a straight line come first; with <paramref name="bankOnly"/> no others will do.
    /// </summary>
    public AceShot Find(int seed, bool bankOnly)
    {
        List<Candidate> candidates = RollFan();
        System.Random rng = new System.Random(seed);
        foreach (Candidate c in candidates)
        {
            c.Order = rng.NextDouble() + (c.Bounces == 0 ? 2 : c.Bounces > 2 ? 1 : 0);
        }

        candidates.Sort((a, b) => a.Order.CompareTo(b.Order));
        for (int i = 0; i < candidates.Count && i < MaxTries && (candidates[i].Bounces > 0 || !bankOnly); i++)
        {
            AceShot ace = Measure(candidates[i]);
            if (ace != null)
            {
                return ace;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ the fan

    /// <summary>
    /// One full shot per direction. A softer shot takes the same way, as walls turn the ball by its direction alone,
    /// and drag takes the same speed off per tile whatever the speed. So one roll tells the power that would
    /// bring the ball to each tile on the way slowly enough to drop.
    /// </summary>
    private List<Candidate> RollFan()
    {
        Candidate[,] best = new Candidate[layout.Width, layout.Height];
        List<Candidate> found = new List<Candidate>();
        greenRoom = -1; // no cup yet
        for (float degrees = 0f; degrees < 360f; degrees += FanStep)
        {
            Launch(degrees, 1f);
            float speed = LaunchSpeed;
            while (speed > SettleSpeed && bounces <= MaxBounces)
            {
                Vector2 from = position, way = velocity;
                float full = way.magnitude; // what the bounces alone would leave of a full shot
                float forever = float.PositiveInfinity;
                Vector2Int cell = Vector2Int.FloorToInt(from);
                if (!CrossTile(ref forever))
                {
                    break;
                }

                float slowed = Vector2.Distance(from, position) * RollingDrag * dragScale * (IsRough(cell) ? roughDrag : 1f);
                if (fitsCup[cell.x, cell.y])
                {
                    Vector2 toCentre = LevelLayout.CellCenter(cell) - from;
                    float off = Mathf.Abs(way.x * toCentre.y - way.y * toCentre.x) / full;
                    float softest = (full - speed + slowed * 0.5f) / full; // comes to rest here
                    float hardest = Mathf.Min(1f, softest + CaptureSpeed / full);
                    if (off <= CaptureRadius && hardest - softest >= MinPowerWindow)
                    {
                        // A straight way in beats any bank shot: the player would take it.
                        Candidate old = best[cell.x, cell.y];
                        if (old == null)
                        {
                            found.Add(old = best[cell.x, cell.y] = new Candidate { Cell = cell, Bounces = int.MaxValue });
                        }

                        if (bounces < old.Bounces || (bounces == old.Bounces && off < old.Off))
                        {
                            old.Bounces = bounces;
                            old.Off = off;
                            old.Degrees = degrees;
                            old.Power = (softest + hardest) * 0.5f;
                        }
                    }
                }

                speed = (speed - slowed) * velocity.magnitude / full;
            }
        }

        return found;
    }

    // ------------------------------------------------------------------ measuring

    /// <summary>The candidate as a shot in the middle of what goes in, or null if it takes too fine an aim.</summary>
    private AceShot Measure(Candidate candidate)
    {
        cup = candidate.Cell;
        cupCentre = LevelLayout.CellCenter(cup);
        greenRoom = roomAt[cup.x, cup.y];
        float degrees = candidate.Degrees, power = candidate.Power;
        if (!Sinks(degrees, power) || AimSpan(ref degrees, power) < MinAimWindow)
        {
            return null;
        }

        float powerWindow = PowerSpan(degrees, ref power);
        if (powerWindow < MinPowerWindow || !Sinks(degrees, power))
        {
            return null;
        }

        float aimWindow = AimSpan(ref degrees, power);
        if (aimWindow < MinAimWindow || !Sinks(degrees, power))
        {
            return null;
        }

        AceShot ace = new AceShot
        {
            Cup = cup,
            Direction = Geometry.Direction(degrees * Mathf.Deg2Rad),
            Power = power,
            Bounces = bounces,
            Distance = rolled,
            AimWindow = aimWindow,
            PowerWindow = powerWindow,
        };
        for (float off = -0.5f; off <= 0.5f; off += 0.25f)
        {
            Sinks(degrees + aimWindow * off, power, ace.Lane);
        }

        return ace;
    }

    /// <summary>Degrees round this aim that all go in. Moves the aim to their middle.</summary>
    private float AimSpan(ref float degrees, float power)
    {
        float low = degrees, high = degrees;
        while (degrees - low < MaxAimWindow && Sinks(low - AimStep, power)) low -= AimStep;
        while (high - degrees < MaxAimWindow && Sinks(high + AimStep, power)) high += AimStep;
        degrees = (low + high) * 0.5f;
        return high - low;
    }

    private float PowerSpan(float degrees, ref float power)
    {
        float low = power, high = power;
        while (low > PowerStep && Sinks(degrees, low - PowerStep)) low -= PowerStep;
        while (high + PowerStep <= 1f && Sinks(degrees, high + PowerStep)) high += PowerStep;
        power = (low + high) * 0.5f;
        return high - low;
    }

    // ------------------------------------------------------------------ the ball

    private void Launch(float degrees, float power)
    {
        position = tee;
        velocity = Geometry.Direction(degrees * Mathf.Deg2Rad) * (LaunchSpeed * power);
        bounces = 0;
        rolled = 0f;
    }

    /// <summary>Does this shot drop in the cup? Adds the tiles it touches to <paramref name="lane"/>.</summary>
    private bool Sinks(float degrees, float power, HashSet<Vector2Int> lane = null)
    {
        Launch(degrees, power);
        while (true)
        {
            if (lane != null)
            {
                const float reach = BallRadius + LaneMargin;
                for (int corner = 0; corner < 4; corner++)
                {
                    Vector2 edge = new Vector2((corner & 1) == 0 ? -reach : reach, (corner & 2) == 0 ? -reach : reach);
                    lane.Add(Vector2Int.FloorToInt(position + edge));
                }
            }

            // As Cup: too fast over the hole and it lips out.
            float speed = velocity.magnitude;
            float distance = Vector2.Distance(position, cupCentre);
            if (distance <= CaptureRadius)
            {
                return speed <= CaptureSpeed;
            }

            if (distance <= GimmeRadius && speed <= GimmeSpeed)
            {
                return true;
            }

            if (speed < StopSpeed)
            {
                return false;
            }

            Brake();
            if (!Advance() || bounces > MaxBounces)
            {
                return false;
            }
        }
    }

    /// <summary>One physics step's drag, as Ball sets it and Box2D applies it.</summary>
    private void Brake()
    {
        float speed = velocity.magnitude;
        float drag = speed < SettleSpeed ? Mathf.Lerp(SettleDrag, RollingDrag, speed / SettleSpeed) : RollingDrag;
        velocity *= 1f / (1f + TimeStep * drag * dragScale * (IsRough(Vector2Int.FloorToInt(position)) ? roughDrag : 1f));
    }

    /// <summary>The band along the walls, but for the tee box and the green (CourseGenerator.GroundSprite).</summary>
    private bool IsRough(Vector2Int c)
    {
        return nearWall[c.x, c.y]
            && (Mathf.Abs(c.x - layout.TeeCell.x) > 1 || Mathf.Abs(c.y - layout.TeeCell.y) > 1)
            && (greenRoom < 0 || roomAt[c.x, c.y] != greenRoom || Vector2.Distance(LevelLayout.CellCenter(c), cupCentre) > greenRadius);
    }

    /// <summary>
    /// One physics step's movement. False if the ball clips the
    /// corner of a wall or bounces on a seam: where it goes then is down to luck, so no ace may count on it.
    /// </summary>
    private bool Advance()
    {
        rolled += velocity.magnitude * TimeStep;
        Vector2Int c = Vector2Int.FloorToInt(position);
        if (!nearWall[c.x, c.y])
        {
            position += velocity * TimeStep; // no wall in reach: a step is a third of a tile at most
            return true;
        }

        float left = TimeStep;
        while (left > 0f)
        {
            if (!CrossTile(ref left))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Move on until the ball leaves this tile, meets a wall beside it (and bounces) or <paramref name="left"/> seconds
    /// are up. False if it clips a corner, or bounces on a seam.
    /// </summary>
    private bool CrossTile(ref float left)
    {
        Vector2Int c = Vector2Int.FloorToInt(position);
        int sideX = velocity.x > 0f ? 1 : -1, sideY = velocity.y > 0f ? 1 : -1;
        bool wallX = !layout.IsFloor(c.x + sideX, c.y), wallY = !layout.IsFloor(c.x, c.y + sideY);
        float timeX = TimeToEdge(position.x, velocity.x, c.x, wallX), timeY = TimeToEdge(position.y, velocity.y, c.y, wallY);
        float time = Mathf.Min(left, Mathf.Min(timeX, timeY));
        Vector2 next = position + velocity * time;
        if (nearWall[c.x, c.y] && ClipsCorner(c, position, next))
        {
            return false;
        }

        position = next;
        left -= time;
        if (left <= 0f)
        {
            return true;
        }

        if (timeX <= timeY)
        {
            if (!wallX) position.x = sideX > 0 ? c.x + 1 : c.x - 0.0001f;
            else if (OnSeam(position.y)) return false;
            else velocity.x = Bounce(velocity.x);
        }
        else
        {
            if (!wallY) position.y = sideY > 0 ? c.y + 1 : c.y - 0.0001f;
            else if (OnSeam(position.x)) return false;
            else velocity.y = Bounce(velocity.y);
        }

        return true;
    }

    /// <summary>Seconds until the ball's edge meets the wall on that side of the tile, or its centre leaves the tile.</summary>
    private static float TimeToEdge(float at, float speed, int tile, bool wall)
    {
        if (speed == 0f)
        {
            return float.PositiveInfinity;
        }

        float gap = wall ? BallRadius : 0f;
        return Mathf.Max(0f, ((speed > 0f ? tile + 1 - gap : tile + gap) - at) / speed);
    }

    private static bool OnSeam(float along) => Mathf.Abs(along - Mathf.Round(along)) < SeamReach;

    private float Bounce(float speed)
    {
        bounces++;
        return Mathf.Abs(speed) > BounceSpeed ? -speed * bounciness : 0f;
    }

    private bool ClipsCorner(Vector2Int c, Vector2 from, Vector2 to)
    {
        for (int dx = -1; dx <= 1; dx += 2)
        {
            for (int dy = -1; dy <= 1; dy += 2)
            {
                if (layout.IsFloor(c.x + dx, c.y + dy) || !layout.IsFloor(c.x + dx, c.y) || !layout.IsFloor(c.x, c.y + dy))
                {
                    continue;
                }

                Vector2 corner = new Vector2(dx > 0 ? c.x + 1 : c.x, dy > 0 ? c.y + 1 : c.y);
                if ((Geometry.ClosestOnSegment(corner, from, to) - corner).sqrMagnitude < BallRadius * BallRadius)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
