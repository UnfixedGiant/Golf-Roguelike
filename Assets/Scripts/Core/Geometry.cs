using UnityEngine;

/// <summary>Small 2D helpers shared by the ball, enemies, bosses and blessings.</summary>
public static class Geometry
{
    private static ContactFilter2D wallFilter;
    private static bool wallFilterReady;
    private static readonly RaycastHit2D[] RollHits = new RaycastHit2D[8];

    /// <summary>Everything solid: walls, rake gates, trees, windmills, bumpers (the Wall layer), triggers left out.</summary>
    public static ContactFilter2D WallFilter
    {
        get
        {
            if (!wallFilterReady)
            {
                wallFilter = new ContactFilter2D { useTriggers = false };
                wallFilter.SetLayerMask(LayerMask.GetMask("Wall"));
                wallFilterReady = true;
            }

            return wallFilter;
        }
    }

    /// <summary>The unit vector at this angle, anticlockwise from the right.</summary>
    public static Vector2 Direction(float radians) => new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));

    /// <summary>
    /// Where a round thing at <paramref name="from"/> is after <paramref name="dt"/> seconds. It bounces off anything solid,
    /// keeping <paramref name="bounce"/> of its speed. Something it already overlaps pushes it out.
    /// </summary>
    public static Vector2 Roll(Vector2 from, ref Vector2 velocity, float radius, float dt, float bounce, out bool bounced)
    {
        bounced = false;
        int count = Physics2D.CircleCast(from, radius, velocity, WallFilter, RollHits, velocity.magnitude * dt);
        for (int i = 0; i < count; i++)
        {
            // Touching from the start, the cast's own normal is only the way it came.
            Vector2 normal = RollHits[i].distance > 0f ? RollHits[i].normal : (from - RollHits[i].collider.ClosestPoint(from)).normalized;
            if (Vector2.Dot(normal, velocity) < 0f)
            {
                bounced = true;
                velocity = Vector2.Reflect(velocity, normal) * bounce;
                return RollHits[i].centroid + normal * 0.01f;
            }
        }

        return from + velocity * dt;
    }

    public static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        return lengthSq < 0.0001f ? a : a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
    }
}
