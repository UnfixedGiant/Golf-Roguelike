using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pixel-art aim guide: a line of marching dots in the shot direction whose length and colour
/// follow shot power (green -> yellow -> red). The line stops where the ball will first hit a wall,
/// and the dots fade out towards its end (no end marker).
/// Eagle Eye adds bounces off walls (Bounces) and a longer line (LengthMultiplier); Sweet Spot makes
/// the dots flash once the pull is strong enough for it (SweetSpotPower).
/// With the Wedge the line runs to where the lob will land, and a ring there shows what the landing hits.
/// Darkened while the ball can't be hit yet (still rolling fast, or just hit), because the shot will be buffered.
/// The dot sprite carries a dark outline so it reads on every terrain.
/// </summary>
[RequireComponent(typeof(Ball))]
public class AimPreview : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Ball ball;
    [SerializeField] private Sprite dotSprite;

    [Header("Shape")]
    [Tooltip("Preview length (world units) at full power.")]
    [SerializeField] private float maxPreviewLength = 4.5f;
    [SerializeField] private float dotSpacing = 0.375f;
    [SerializeField] private int maxDots = 24;
    [Tooltip("No dots closer than this to the ball.")]
    [SerializeField] private float startGap = 0.3f;
    [Tooltip("Speed the dots march along the line (units per second).")]
    [SerializeField] private float marchSpeed = 1.2f;

    [Header("Walls")]
    [SerializeField] private LayerMask bounceMask = 1 << 15; // "Wall" layer
    [Tooltip("Preview the first bounce off a wall from the start (Eagle Eye sets it in a run).")]
    [SerializeField] private bool showBounce = false;

    [Header("Look")]
    [SerializeField] private Gradient powerColours = DefaultGradient();
    [Tooltip("While the ball can't be hit yet (shot will be buffered) the guide is darkened, not faded out.")]
    [SerializeField, Range(0f, 1f)] private float notReadyShade = 0.55f;
    [SerializeField, Range(0f, 1f)] private float notReadyAlpha = 0.85f;
    [SerializeField] private string sortingLayer = "Player";
    [SerializeField] private int sortingOrder = -1;
    [SerializeField] private int pixelsPerUnit = 16;

    /// <summary>Wall bounces the line shows (Eagle Eye: 1, Hawkeye: 2).</summary>
    public int Bounces { get; set; }
    /// <summary>Scales the line's length (Eagle Eye), so there's something left to draw after a bounce.</summary>
    public float LengthMultiplier { get; set; } = 1f;
    /// <summary>Pull (0-1) from which the dots flash white: Sweet Spot's full-power shot. 0 = never.</summary>
    public float SweetSpotPower { get; set; }

    private readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
    private readonly List<Vector2> path = new List<Vector2>(4);
    private readonly RaycastHit2D[] castHits = new RaycastHit2D[16];
    private Transform root;
    private SpriteRenderer landing;
    private float ballRadius = 0.15f;

    private static Gradient DefaultGradient()
    {
        Gradient g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color32(0x4f, 0x9a, 0x2c, 0xff), 0f),
                new GradientColorKey(new Color32(0xd8, 0xa8, 0x22, 0xff), 0.55f),
                new GradientColorKey(new Color32(0xb4, 0x36, 0x36, 0xff), 1f),
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    private void Reset()
    {
        ball = GetComponent<Ball>();
    }

    private void Awake()
    {
        if (ball == null)
        {
            ball = GetComponent<Ball>();
        }

        CircleCollider2D circle = GetComponent<CircleCollider2D>();
        if (circle != null)
        {
            ballRadius = circle.radius * Mathf.Abs(transform.lossyScale.x);
        }

        Bounces = showBounce ? 1 : 0;

        // Unparented so the ball's scale and squash never distort the guide.
        root = new GameObject("Aim Preview").transform;

        for (int i = 0; i < maxDots; i++)
        {
            dots.Add(CreateRenderer("Dot", dotSprite));
        }

        landing = CreateRenderer("Landing", HudArt.Default != null ? HudArt.Default.Find("LobRing") : null);
    }

    private void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }

    private void OnDisable()
    {
        if (root != null)
        {
            Hide();
        }
    }

    private SpriteRenderer CreateRenderer(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        sr.enabled = false;
        return sr;
    }

    private void LateUpdate()
    {
        if (!ball.IsAiming || ball.AimPower01 <= 0f)
        {
            Hide();
            return;
        }

        float power = ball.AimPower01;
        // Sand weakens the shot: shorten the preview to match (the colour still shows the pull).
        float length = Mathf.Max(power * ball.SurfacePowerMultiplier * maxPreviewLength * LengthMultiplier, startGap + dotSpacing);
        float lob = ball.LobDistance(power);
        if (lob > 0f)
        {
            length = lob;
        }

        BuildPath(ball.transform.position, ball.AimDirection, length, lob > 0f);

        Color colour = powerColours.Evaluate(power);
        if (SweetSpotPower > 0f && power >= SweetSpotPower && Mathf.Repeat(Time.unscaledTime, SweetFlash * 2f) < SweetFlash)
        {
            colour = Color.white; // in the sweet spot: let go now
        }

        float alpha = 1f;
        if (!ball.IsReady)
        {
            colour = new Color(colour.r * notReadyShade, colour.g * notReadyShade, colour.b * notReadyShade, 1f);
            alpha = notReadyAlpha;
        }

        // Dots march outwards; unscaled so they keep moving during hit-stop. A long lob spreads them out.
        float pathLength = PathLength();
        float spacing = Mathf.Max(dotSpacing, pathLength / dots.Count);
        float offset = Mathf.Repeat(Time.unscaledTime * marchSpeed, spacing);
        int used = 0;

        for (float d = startGap + offset; d < pathLength && used < dots.Count; d += spacing)
        {
            SpriteRenderer dot = dots[used++];
            dot.enabled = true;
            dot.transform.position = Snap(PointAt(d));

            // Fades out completely at the end of the line; later when it bounces, so the bounce reads.
            float t = d / pathLength;
            float fade = 1f - (path.Count > 2 ? t * t * t : t);
            dot.color = new Color(colour.r, colour.g, colour.b, alpha * fade);
        }

        for (int i = used; i < dots.Count; i++)
        {
            dots[i].enabled = false;
        }

        // Only a clear flight: a wall on the way takes speed off, so the ball would come down short.
        landing.enabled = lob > 0f && path.Count == 2 && pathLength >= lob - 0.01f;
        landing.transform.position = Snap(path[path.Count - 1]);
        landing.transform.localScale = Vector3.one * (ClubUpgrades.LandingRadius / Clubs.LandingRadius);
        landing.color = new Color(colour.r, colour.g, colour.b, alpha);
    }

    private const float SweetFlash = 0.08f; // seconds each colour shows while the dots flash

    /// <summary>The line's corners: straight to the first wall, then off it up to <see cref="Bounces"/> times.</summary>
    private void BuildPath(Vector2 start, Vector2 direction, float length, bool flying)
    {
        path.Clear();
        path.Add(start);
        float remaining = length;
        for (int bounce = 0; ; bounce++)
        {
            float reach = flying ? remaining : Slide(start, direction, remaining);
            RaycastHit2D hit = FirstSolid(start, direction, reach, flying);
            if (hit.collider == null)
            {
                path.Add(start + direction * reach);
                return;
            }

            path.Add(hit.centroid);
            remaining *= 1f - hit.distance / reach;
            if (bounce >= Bounces || remaining <= 0.05f)
            {
                return;
            }

            direction = Vector2.Reflect(direction, hit.normal);
            start = hit.centroid + hit.normal * 0.01f;
        }
    }

    /// <summary>How far <paramref name="length"/> of the line goes: ice uses it up more slowly, as it does the ball's speed.</summary>
    private float Slide(Vector2 start, Vector2 direction, float length)
    {
        const float step = 0.25f;
        float reach = 0f;
        while (true)
        {
            float cost = step * ball.IceSheetDragAt(start + direction * (reach + step * 0.5f));
            if (cost >= length)
            {
                return reach + step * length / cost;
            }

            length -= cost;
            reach += step;
        }
    }

    /// <summary>The first wall or prop in the way; a flying ball passes over the low ones.</summary>
    private RaycastHit2D FirstSolid(Vector2 start, Vector2 direction, float distance, bool flying)
    {
        if (!flying)
        {
            return Physics2D.CircleCast(start, ballRadius, direction, distance, bounceMask);
        }

        int count = Physics2D.CircleCastNonAlloc(start, ballRadius, direction, castHits, distance, bounceMask); // nearest first
        for (int i = 0; i < count; i++)
        {
            if (!castHits[i].collider.TryGetComponent(out LowProp _))
            {
                return castHits[i];
            }
        }

        return default;
    }

    private float PathLength()
    {
        float total = 0f;
        for (int i = 1; i < path.Count; i++)
        {
            total += Vector2.Distance(path[i - 1], path[i]);
        }

        return total;
    }

    private Vector2 PointAt(float distance)
    {
        for (int i = 1; i < path.Count; i++)
        {
            float segment = Vector2.Distance(path[i - 1], path[i]);
            if (distance <= segment)
            {
                return Vector2.Lerp(path[i - 1], path[i], segment > 0f ? distance / segment : 0f);
            }

            distance -= segment;
        }

        return path[path.Count - 1];
    }

    // Snap to the 16 PPU pixel grid so the dots stay crisp.
    private Vector3 Snap(Vector2 p)
    {
        float ppu = pixelsPerUnit;
        return new Vector3(Mathf.Round(p.x * ppu) / ppu, Mathf.Round(p.y * ppu) / ppu, 0f);
    }

    private void Hide()
    {
        for (int i = 0; i < dots.Count; i++)
        {
            dots[i].enabled = false;
        }

        landing.enabled = false;
    }
}
