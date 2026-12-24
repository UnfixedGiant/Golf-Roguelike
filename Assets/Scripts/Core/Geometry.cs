using UnityEngine;

/// <summary>Small 2D helpers shared by the ball, enemies, bosses and blessings.</summary>
public static class Geometry
{
    private static ContactFilter2D wallFilter;
    private static bool wallFilterReady;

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

    public static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        return lengthSq < 0.0001f ? a : a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
    }
}
