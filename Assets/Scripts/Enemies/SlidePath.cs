using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The straight lines a penguin's belly slide takes, bouncing off anything solid like a ball, and the dots that show
/// them beforehand (the Penguin, the Emperor and his squad). It's traced once and then kept to, so the dots are always right.
/// </summary>
public class SlidePath
{
    private const float DotSpacing = 0.5f;
    private const float Gap = 0.02f;
    private static readonly Color DotColour = new Color32(0xd9, 0x57, 0x63, 0xff);
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[4];

    private readonly List<Vector2> points = new List<Vector2>();
    private readonly List<SpriteRenderer> dots = new List<SpriteRenderer>(); // DotSpacing apart along the path
    private readonly Transform dotRoot;
    private readonly Sprite dotSprite;
    private int next; // the point it's sliding to
    private float travelled;

    public IReadOnlyList<Vector2> Points => points;
    public Vector2 End => points[points.Count - 1];
    public bool AtEnd => next >= points.Count;
    /// <summary>The way it's sliding now (zero at the end).</summary>
    public Vector2 Heading => AtEnd ? Vector2.zero : (points[next] - points[next - 1]).normalized;

    /// <summary><paramref name="parent"/> is for the dots: not the slider itself, as they stay put while it moves and turns.</summary>
    public SlidePath(string name, Transform parent, Sprite dot)
    {
        dotRoot = new GameObject(name).transform;
        dotRoot.SetParent(parent, false);
        dotSprite = dot;
    }

    /// <summary>
    /// Straight lines off the walls, up to the one after the last bounce (<paramref name="afterLast"/> tiles of it at
    /// most), and <paramref name="distance"/> tiles in all.
    /// </summary>
    public void Trace(Vector2 from, Vector2 direction, float radius, int bounces, float distance, float afterLast = float.PositiveInfinity)
    {
        Vector2 at = from;
        float left = distance;
        next = 1;
        travelled = 0f;
        points.Clear();
        points.Add(at);
        for (int leg = 0; leg <= bounces && left > 0f; leg++)
        {
            float reach = leg < bounces ? left : Mathf.Min(left, afterLast);
            int count = Physics2D.CircleCast(at, radius, direction, Geometry.WallFilter, Hits, reach);
            int wall = 0;
            while (wall < count && Vector2.Dot(Hits[wall].normal, direction) >= 0f)
            {
                wall++; // one it's already moving away from
            }

            float length = reach;
            if (wall < count)
            {
                // Short of the wall by Gap measured square to it: a slanted leg would start the next one touching it.
                float back = Mathf.Min(Gap / -Vector2.Dot(Hits[wall].normal, direction), 0.2f);
                length = Mathf.Max(0f, Hits[wall].distance - back);
            }

            at += direction * length;
            left -= length;
            points.Add(at);
            if (wall >= count)
            {
                return;
            }

            direction = Vector2.Reflect(direction, Hits[wall].normal);
        }
    }

    /// <summary>True if the slider has reached the end of a leg, and goes on to the next (ask again: a leg can be very short).</summary>
    public bool Arrive(Vector2 at)
    {
        if (AtEnd || Vector2.Distance(at, points[next]) >= 0.02f)
        {
            return false;
        }

        next++;
        if (AtEnd)
        {
            HideDots(); // rounding can leave the last one
        }

        return true;
    }

    /// <summary>The next <paramref name="distance"/> along the leg from <paramref name="at"/>, no further than its end. The dots it passes go out.</summary>
    public Vector2 Step(Vector2 at, float distance)
    {
        Vector2 step = Vector2.ClampMagnitude(points[next] - at, distance);
        travelled += step.magnitude;
        for (int i = 0; i < dots.Count && (i + 1) * DotSpacing <= travelled; i++)
        {
            dots[i].enabled = false;
        }

        return step;
    }

    public void ShowDots()
    {
        HideDots();
        int used = 0;
        float along = DotSpacing;
        for (int i = 1; i < points.Count; i++)
        {
            float leg = Vector2.Distance(points[i - 1], points[i]);
            for (; along <= leg; along += DotSpacing)
            {
                if (used == dots.Count)
                {
                    SpriteRenderer dot = SpriteAnim.NewSprite("Dot", dotRoot, "Ground", 7);
                    dot.sprite = dotSprite;
                    dot.color = DotColour;
                    dots.Add(dot);
                }

                dots[used].transform.position = Vector2.Lerp(points[i - 1], points[i], along / leg);
                dots[used++].enabled = true;
            }

            along -= leg;
        }
    }

    public void HideDots()
    {
        foreach (SpriteRenderer dot in dots)
        {
            dot.enabled = false;
        }
    }

    /// <summary>The dots go with the slider.</summary>
    public void Destroy()
    {
        if (dotRoot != null)
        {
            Object.Destroy(dotRoot.gameObject);
        }
    }
}
