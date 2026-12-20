using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The boss's health bar, top centre, built at runtime: the boss's name over a long bar in the
/// health bar's pixel style (art from BossArt, drawn at 6 screen px per art px like the other HUD
/// bars). The notches at 1/3 and 2/3 are where every boss changes phase. A pale chunk trails
/// behind the fill so each hit reads. The finale's two bars sit side by side at 4 px per art px,
/// clear of the health bar in the top-left corner and the minimap in the top-right (at 5 px the
/// left bar slid under the health bar at 1920x1080).
/// </summary>
public class BossBar : MonoBehaviour
{
    private const float SoloPixelScale = 6f;
    private const float PairPixelScale = 4f;
    private const float PairGap = 40f;
    // Track interior in the 104 px wide art (x 2..101), as fill fractions.
    private const float FillStart = 2f / 104f;
    private const float FillEnd = 102f / 104f;

    private HealthController health;
    private Image fill;
    private Image trail;
    private CanvasGroup group;
    private float shown = 1f;
    private float trailShown = 1f;
    private float trailWait;
    private bool hiding;

    /// <param name="slot">Which of <paramref name="slots"/> bars side by side this is (0 = left).</param>
    public static BossBar Show(TMP_FontAsset font, string bossName, HealthController boss, int slot = 0, int slots = 1)
    {
        float pixelScale = slots > 1 ? PairPixelScale : SoloPixelScale;
        BossArt art = BossArt.Default;
        GameObject go = new GameObject("Boss Bar");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 49; // under the course HUD's banners
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        BossBar bar = go.AddComponent<BossBar>();
        bar.health = boss;

        RectTransform root = NewRect("Frame", go.transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 1f);
        float width = 104f * pixelScale;
        root.anchoredPosition = new Vector2((slot - (slots - 1) * 0.5f) * (width + PairGap), -34f);
        root.sizeDelta = new Vector2(104f * pixelScale, 10f * pixelScale + 56f);
        bar.group = root.gameObject.AddComponent<CanvasGroup>();
        bar.group.blocksRaycasts = false;
        bar.group.alpha = 0f;

        TextMeshProUGUI title = NewRect("Name", root).gameObject.AddComponent<TextMeshProUGUI>();
        title.font = font;
        title.fontSize = slots > 1 ? 38f : 44f;
        title.alignment = TextAlignmentOptions.Bottom;
        title.color = Color.white;
        title.text = bossName;
        title.raycastTarget = false;
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.sizeDelta = new Vector2(0f, 52f);
        titleRect.anchoredPosition = Vector2.zero;

        RectTransform track = NewRect("Bar", root);
        track.anchorMin = track.anchorMax = track.pivot = new Vector2(0.5f, 0f);
        track.anchoredPosition = Vector2.zero;
        track.sizeDelta = new Vector2(104f * pixelScale, 10f * pixelScale);

        Layer(track, art, "BossBar_Back", Image.Type.Simple);
        // The trail is a plain quad over just the track (art x 2..101, y 3..6), filled 0..1.
        bar.trail = Layer(track, null, null, Image.Type.Filled);
        bar.trail.rectTransform.offsetMin = new Vector2(2f, 3f) * pixelScale;
        bar.trail.rectTransform.offsetMax = new Vector2(-2f, -3f) * pixelScale;
        bar.trail.sprite = WhiteSprite(); // a Filled image needs a sprite, or it ignores fillAmount
        bar.trail.color = new Color(1f, 0.93f, 0.72f, 0.85f);
        bar.fill = Layer(track, art, "BossBar_Fill", Image.Type.Filled);
        Layer(track, art, "BossBar_Shell", Image.Type.Simple);
        return bar;
    }

    private static Sprite white;

    private static Sprite WhiteSprite()
    {
        if (white == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            white = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        return white;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image Layer(RectTransform parent, BossArt art, string sprite, Image.Type type)
    {
        RectTransform rect = NewRect(sprite ?? "Trail", parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = art != null && sprite != null ? art.Find(sprite) : null;
        image.raycastTarget = false;
        image.type = type;
        if (type == Image.Type.Filled)
        {
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.fillAmount = FillEnd;
        }

        return image;
    }

    /// <summary>Fade the bar out and remove it.</summary>
    public void Hide()
    {
        hiding = true;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        group.alpha = Mathf.MoveTowards(group.alpha, hiding ? 0f : 1f, dt * 3f);
        if (hiding && group.alpha <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        float target = health != null && health.MaximumHealth > 0f ? Mathf.Clamp01(health.RemainingHealthPercentage) : 0f;
        if (target < shown)
        {
            trailWait = 0.35f; // hold the pale chunk for a moment, then let it drain
        }

        shown = target;
        if (trailWait > 0f)
        {
            trailWait -= dt;
        }
        else
        {
            trailShown = Mathf.MoveTowards(trailShown, shown, dt * 0.6f);
        }

        trailShown = Mathf.Max(trailShown, shown);
        fill.fillAmount = Fraction(shown);
        trail.fillAmount = trailShown;
    }

    private static float Fraction(float health01)
    {
        return health01 <= 0f ? 0f : FillStart + (FillEnd - FillStart) * health01;
    }
}
