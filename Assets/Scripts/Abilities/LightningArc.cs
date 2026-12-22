using UnityEngine;

/// <summary>
/// A short-lived jagged lightning bolt between two points: a cyan glow with a white core. The
/// zig-zag is re-rolled a few times while it fades, so the bolt crackles. Points are snapped to
/// the 16 px-per-unit grid to keep the pixel look.
/// </summary>
public class LightningArc : MonoBehaviour
{
    private const float PixelSize = 1f / 16f;
    private static readonly Color Glow = new Color32(0x5f, 0xcd, 0xe4, 0xff);
    private static readonly Color Core = Color.white;
    private static Material material;

    /// <summary>The plain material the bolts are drawn with (Sacred Geometry's beams use it too).</summary>
    public static Material LineMaterial => material != null ? material : material = new Material(Shader.Find("Sprites/Default"));

    private LineRenderer glow;
    private LineRenderer core;
    private Vector2 from;
    private Vector2 to;
    private float life;
    private float age;
    private float nextJitter;
    private Vector3[] points;
    private float[] offsets;

    public static LightningArc Spawn(Vector2 from, Vector2 to, float duration = 0.22f)
    {
        GameObject go = new GameObject("Lightning Arc");
        LightningArc arc = go.AddComponent<LightningArc>();
        arc.Setup(from, to, duration);
        return arc;
    }

    /// <summary>Move the bolt's ends (Tesla Coil's beams, which last until destroyed: an infinite duration).</summary>
    public void Move(Vector2 start, Vector2 end)
    {
        from = start;
        to = end;
        Draw();
    }

    private void Setup(Vector2 start, Vector2 end, float duration)
    {
        from = start;
        to = end;
        life = Mathf.Max(0.05f, duration);

        int segments = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(from, to) / 0.35f), 2, 24);
        points = new Vector3[segments + 1];
        offsets = new float[points.Length];

        glow = CreateLine("Glow", 3f * PixelSize, Glow, 0);
        core = CreateLine("Core", PixelSize, Core, 1);
        Jitter();
    }

    private LineRenderer CreateLine(string name, float width, Color colour, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.sharedMaterial = LineMaterial;
        line.useWorldSpace = true;
        line.widthMultiplier = width;
        line.startColor = colour;
        line.endColor = colour;
        line.numCapVertices = 0;
        line.numCornerVertices = 0;
        line.sortingLayerName = AbilityUtil.FxSortingLayer;
        line.sortingOrder = 6 + order;
        line.positionCount = points.Length;
        return line;
    }

    private void Jitter()
    {
        float amplitude = Mathf.Min(0.35f, Vector2.Distance(from, to) * 0.12f);
        for (int i = 1; i < points.Length - 1; i++)
        {
            offsets[i] = Random.Range(-amplitude, amplitude);
        }

        nextJitter = age + 0.05f;
        Draw();
    }

    private void Draw()
    {
        Vector2 dir = to - from;
        Vector2 normal = new Vector2(-dir.y, dir.x).normalized;
        for (int i = 0; i < points.Length; i++)
        {
            float t = i / (float)(points.Length - 1);
            Vector2 p = Vector2.Lerp(from, to, t) + normal * offsets[i];
            points[i] = new Vector3(Snap(p.x), Snap(p.y), 0f);
        }

        glow.SetPositions(points);
        core.SetPositions(points);
    }

    private static float Snap(float v)
    {
        return Mathf.Round(v / PixelSize) * PixelSize;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life)
        {
            Destroy(gameObject);
            return;
        }

        if (age >= nextJitter)
        {
            Jitter();
        }

        // Full brightness for the first half, then fade out.
        float alpha = Mathf.Clamp01(2f * (1f - age / life));
        Color g = Glow;
        g.a = alpha;
        Color c = Core;
        c.a = alpha;
        glow.startColor = glow.endColor = g;
        core.startColor = core.endColor = c;
    }
}
