using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pixel-art aim guide: a line of marching dots in the shot direction whose length and colour
/// follow shot power (green -> yellow -> red), plus a ring where the ball will first hit a wall.
/// Optionally previews the first bounce (meant to be unlocked as a favor upgrade).
/// Darkened while the ball can't be hit yet (still rolling fast, or just hit), because the shot will be buffered.
/// Dot and ring sprites carry a dark outline so they read on every terrain.
/// </summary>
[RequireComponent(typeof(Ball))]
public class AimPreview : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Ball ball;
    [SerializeField] private Sprite dotSprite;
    [SerializeField] private Sprite ringSprite;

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
    [Tooltip("Favor upgrade: preview the first bounce off a wall.")]
    [SerializeField] private bool showBounce = false;

    [Header("Look")]
    [SerializeField] private Gradient powerColours = DefaultGradient();
    [Tooltip("While the ball can't be hit yet (shot will be buffered) the guide is darkened, not faded out.")]
    [SerializeField, Range(0f, 1f)] private float notReadyShade = 0.55f;
    [SerializeField, Range(0f, 1f)] private float notReadyAlpha = 0.85f;
    [SerializeField] private string sortingLayer = "Player";
    [SerializeField] private int sortingOrder = -1;
    [SerializeField] private int pixelsPerUnit = 16;

    public bool ShowBounce { get => showBounce; set => showBounce = value; }

    private readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
    private readonly List<Vector2> path = new List<Vector2>(3);
    private SpriteRenderer ring;
    private Transform root;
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

        // Unparented so the ball's scale and squash never distort the guide.
        root = new GameObject("Aim Preview").transform;

        for (int i = 0; i < maxDots; i++)
        {
            dots.Add(CreateRenderer("Dot", dotSprite));
        }

        ring = CreateRenderer("Ring", ringSprite);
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
        float length = Mathf.Max(power * ball.SurfacePowerMultiplier * maxPreviewLength, startGap + dotSpacing);
        BuildPath(ball.transform.position, ball.AimDirection, length);

        Color colour = powerColours.Evaluate(power);
        float alpha = 1f;
        if (!ball.IsReady)
        {
            colour = new Color(colour.r * notReadyShade, colour.g * notReadyShade, colour.b * notReadyShade, 1f);
            alpha = notReadyAlpha;
        }

        // Dots march outwards; unscaled so they keep moving during hit-stop.
        float offset = Mathf.Repeat(Time.unscaledTime * marchSpeed, dotSpacing);
        float pathLength = PathLength();
        int used = 0;

        for (float d = startGap + offset; d < pathLength && used < dots.Count; d += dotSpacing)
        {
            SpriteRenderer dot = dots[used++];
            dot.enabled = true;
            dot.transform.position = Snap(PointAt(d));

            float fade = 1f - 0.6f * (d / pathLength);
            dot.color = new Color(colour.r, colour.g, colour.b, alpha * fade);
        }

        for (int i = used; i < dots.Count; i++)
        {
            dots[i].enabled = false;
        }

        ring.enabled = true;
        ring.transform.position = Snap(path[path.Count - 1]);
        ring.color = new Color(colour.r, colour.g, colour.b, alpha);
    }

    private void BuildPath(Vector2 start, Vector2 direction, float length)
    {
        path.Clear();
        path.Add(start);

        RaycastHit2D hit = Physics2D.CircleCast(start, ballRadius, direction, length, bounceMask);
        if (hit.collider == null)
        {
            path.Add(start + direction * length);
            return;
        }

        path.Add(hit.centroid);

        float remaining = length - hit.distance;
        if (!showBounce || remaining <= 0.05f)
        {
            return;
        }

        Vector2 reflected = Vector2.Reflect(direction, hit.normal);
        Vector2 bounceStart = hit.centroid + hit.normal * 0.01f;
        RaycastHit2D second = Physics2D.CircleCast(bounceStart, ballRadius, reflected, remaining, bounceMask);
        path.Add(second.collider != null ? second.centroid : bounceStart + reflected * remaining);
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

        ring.enabled = false;
    }
}
