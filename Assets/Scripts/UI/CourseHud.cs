using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Scorecard HUD built at runtime (top-right): hole, par, strokes and gold, plus a big
/// centred banner for results such as "BIRDIE!  +8 GOLD", and a smaller callout under it for
/// trick shots (it has its own timing, so a trick never hides a banner such as ROOM CLEAR).
/// </summary>
public class CourseHud : MonoBehaviour
{
    private static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xc8);
    private static readonly Color Gold = new Color32(0xfb, 0xf2, 0x36, 0xff);
    private static readonly Color Good = new Color32(0x99, 0xe5, 0x50, 0xff);
    private static readonly Color Bad = new Color32(0xd9, 0x57, 0x63, 0xff);

    private TMP_FontAsset font;
    private RectTransform scorecard;
    private CanvasGroup scorecardGroup;
    private BossRoom bossRoom;
    private readonly Vector3[] scorecardCorners = new Vector3[4];
    // While the scorecard covers a boss it fades to this, so the boss stays in sight.
    private const float CoveringBossAlpha = 0.25f;
    private const float ScorecardFadeSpeed = 5f;
    private TextMeshProUGUI holeText;
    private TextMeshProUGUI parText;
    private TextMeshProUGUI strokesText;
    private TextMeshProUGUI goldText;
    private TextMeshProUGUI bannerTitle;
    private TextMeshProUGUI bannerSubtitle;
    private CanvasGroup bannerGroup;
    private Coroutine bannerRoutine;
    private TextMeshProUGUI calloutTitle;
    private TextMeshProUGUI calloutSubtitle;
    private CanvasGroup calloutGroup;
    private Coroutine calloutRoutine;
    private float bannerSize = 1f;
    private int par;

    public static CourseHud Create(TMP_FontAsset font, Sprite holeIcon, Sprite strokeIcon, Sprite goldIcon)
    {
        GameObject go = new GameObject("Course HUD");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        CourseHud hud = go.AddComponent<CourseHud>();
        hud.font = font;
        hud.Build(holeIcon, strokeIcon, goldIcon);
        return hud;
    }

    private void Build(Sprite holeIcon, Sprite strokeIcon, Sprite goldIcon)
    {
        // Scorecard panel, top-right.
        RectTransform panel = NewRect("Scorecard", transform);
        scorecard = panel;
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(1f, 1f);
        panel.anchoredPosition = new Vector2(-28f, -28f);
        panel.gameObject.AddComponent<Image>().color = Panel;
        scorecardGroup = panel.gameObject.AddComponent<CanvasGroup>();
        scorecardGroup.blocksRaycasts = false;
        VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(20, 24, 14, 14);
        column.spacing = 6f;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = column.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        holeText = Row(panel, holeIcon, 40f, Color.white, out parText);
        strokesText = Row(panel, strokeIcon, 34f, Color.white, out _);
        goldText = Row(panel, goldIcon, 34f, Gold, out _);

        // Result banner, centre of the screen.
        RectTransform banner = NewRect("Banner", transform);
        banner.anchorMin = banner.anchorMax = banner.pivot = new Vector2(0.5f, 0.62f);
        banner.sizeDelta = new Vector2(1400f, 260f);
        bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.blocksRaycasts = false;
        bannerTitle = Text(banner, 110f, Color.white, TextAlignmentOptions.Center);
        bannerTitle.rectTransform.anchorMin = new Vector2(0f, 0.35f);
        bannerTitle.rectTransform.anchorMax = Vector2.one;
        bannerSubtitle = Text(banner, 52f, Gold, TextAlignmentOptions.Center);
        bannerSubtitle.rectTransform.anchorMin = Vector2.zero;
        bannerSubtitle.rectTransform.anchorMax = new Vector2(1f, 0.35f);

        // Trick-shot callout, under the banner.
        RectTransform callout = NewRect("Callout", transform);
        callout.anchorMin = callout.anchorMax = callout.pivot = new Vector2(0.5f, 0.44f);
        callout.sizeDelta = new Vector2(1400f, 130f);
        calloutGroup = callout.gameObject.AddComponent<CanvasGroup>();
        calloutGroup.alpha = 0f;
        calloutGroup.blocksRaycasts = false;
        calloutTitle = Text(callout, 64f, Gold, TextAlignmentOptions.Center);
        calloutTitle.rectTransform.anchorMin = new Vector2(0f, 0.4f);
        calloutSubtitle = Text(callout, 40f, Color.white, TextAlignmentOptions.Center);
        calloutSubtitle.rectTransform.anchorMax = new Vector2(1f, 0.4f);

        RunState.OnGoldChanged += SetGold;
        SetGold(RunState.Gold);
        BossRoom.OnBossSpawned += TrackBossRoom;
    }

    private void OnDestroy()
    {
        RunState.OnGoldChanged -= SetGold;
        SaveData.OnGoldChanged -= SetGold;
        BossRoom.OnBossSpawned -= TrackBossRoom;
    }

    private void TrackBossRoom(BossRoom room)
    {
        bossRoom = room;
    }

    /// <summary>
    /// Boss cameras follow the ball, so a boss can drift under the scorecard in the top-right
    /// corner: fade the scorecard while it covers one.
    /// </summary>
    private void LateUpdate()
    {
        float target = ScorecardCoversBoss() ? CoveringBossAlpha : 1f;
        scorecardGroup.alpha = Mathf.MoveTowards(scorecardGroup.alpha, target, ScorecardFadeSpeed * Time.unscaledDeltaTime);
    }

    private bool ScorecardCoversBoss()
    {
        Camera cam = Camera.main;
        if (bossRoom == null || cam == null || bossRoom.State != BossRoom.BossState.Fighting)
        {
            return false;
        }

        // On an overlay canvas, world corners are screen pixels.
        scorecard.GetWorldCorners(scorecardCorners);
        Rect card = Rect.MinMaxRect(scorecardCorners[0].x, scorecardCorners[0].y, scorecardCorners[2].x, scorecardCorners[2].y);
        foreach (BossBase boss in bossRoom.Bosses)
        {
            if (boss == null || boss.IsDefeated || !boss.TryGetBodyBounds(out Bounds bounds))
            {
                continue;
            }

            Vector3 min = cam.WorldToScreenPoint(bounds.min);
            Vector3 max = cam.WorldToScreenPoint(bounds.max);
            if (card.Overlaps(Rect.MinMaxRect(min.x, min.y, max.x, max.y)))
            {
                return true;
            }
        }

        return false;
    }

    // ------------------------------------------------------------------ updates

    /// <summary>
    /// Push the scorecard down to <paramref name="top"/> px from the top of the screen
    /// (during a run the minimap sits above it in the corner).
    /// </summary>
    public void SetScorecardTop(float top)
    {
        scorecard.anchoredPosition = new Vector2(scorecard.anchoredPosition.x, -top);
    }

    public void SetHole(string label, int holePar)
    {
        par = holePar;
        holeText.text = label;
        parText.text = $"PAR {holePar}";
    }

    /// <summary>
    /// Clubhouse mode: the scorecard shows CLUBHOUSE and the banked gold (not the run's), with no
    /// strokes row, and a hint in the corner says Esc opens the menu.
    /// </summary>
    public void ShowClubhouse(int bankedGold)
    {
        RunState.OnGoldChanged -= SetGold;
        SaveData.OnGoldChanged += SetGold; // the pro shop spends it
        holeText.text = "CLUBHOUSE";
        parText.text = "";
        strokesText.transform.parent.gameObject.SetActive(false);
        goldText.text = bankedGold.ToString();

        TextMeshProUGUI hint = Text(transform, 34f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.BottomLeft);
        RectTransform rect = hint.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(28f, SpaceItemHud.Height + 16f); // above the club and the Space item
        rect.sizeDelta = new Vector2(600f, 50f);
        hint.text = "ESC  MENU AND SETTINGS";
    }

    public void SetStrokes(int strokes)
    {
        strokesText.text = $"STROKES {strokes}";
        strokesText.color = strokes > par ? Bad : Color.white;
    }

    private void SetGold(int gold)
    {
        goldText.text = gold.ToString();
    }

    /// <summary>
    /// Big centred message with a punchy scale-in. Uses unscaled time.
    /// <paramref name="size"/> below 1 makes a smaller callout (used mid-fight so it hides less).
    /// </summary>
    public void ShowBanner(string title, string subtitle, bool good, float holdSeconds = 1.6f, float size = 1f)
    {
        bannerSize = Mathf.Max(0.1f, size);
        bannerTitle.text = title;
        bannerTitle.color = good ? Good : Color.white;
        bannerSubtitle.text = subtitle;

        if (bannerRoutine != null)
        {
            StopCoroutine(bannerRoutine);
        }

        bannerRoutine = StartCoroutine(BannerRoutine(holdSeconds));
    }

    /// <summary>A small gold callout under the banner (trick shots). Pops in, drifts up and fades; unscaled time.</summary>
    public void ShowCallout(string title, string subtitle, float holdSeconds = 1.1f)
    {
        calloutTitle.text = title;
        calloutSubtitle.text = subtitle;
        if (calloutRoutine != null)
        {
            StopCoroutine(calloutRoutine);
        }

        calloutRoutine = StartCoroutine(CalloutRoutine(holdSeconds));
    }

    private IEnumerator CalloutRoutine(float hold)
    {
        RectTransform t = (RectTransform)calloutGroup.transform;
        for (float time = 0f; time < 0.2f; time += Time.unscaledDeltaTime)
        {
            float k = time / 0.2f;
            float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            t.localScale = Vector3.one * Mathf.Max(0.01f, s);
            t.anchoredPosition = Vector2.zero;
            calloutGroup.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }

        t.localScale = Vector3.one;
        calloutGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(hold);

        for (float time = 0f; time < 0.35f; time += Time.unscaledDeltaTime)
        {
            float k = time / 0.35f;
            t.anchoredPosition = new Vector2(0f, 30f * k);
            calloutGroup.alpha = 1f - k;
            yield return null;
        }

        calloutGroup.alpha = 0f;
        calloutRoutine = null;
    }

    private IEnumerator BannerRoutine(float hold)
    {
        Transform t = bannerGroup.transform;

        for (float time = 0f; time < 0.25f; time += Time.unscaledDeltaTime)
        {
            float k = time / 0.25f;
            // Overshoot ("back out") so the banner pops in.
            float s = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            t.localScale = Vector3.one * (Mathf.Max(0.01f, s) * bannerSize);
            bannerGroup.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }

        t.localScale = Vector3.one * bannerSize;
        bannerGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(hold);

        for (float time = 0f; time < 0.3f; time += Time.unscaledDeltaTime)
        {
            bannerGroup.alpha = 1f - time / 0.3f;
            yield return null;
        }

        bannerGroup.alpha = 0f;
        bannerRoutine = null;
    }

    // ------------------------------------------------------------------ building helpers

    private TextMeshProUGUI Row(RectTransform parent, Sprite icon, float size, Color colour, out TextMeshProUGUI extra)
    {
        RectTransform row = NewRect("Row", parent);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 14f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        if (icon != null)
        {
            RectTransform iconRect = NewRect("Icon", row);
            Image image = iconRect.gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
            LayoutElement le = iconRect.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = size * 1.1f;
        }

        TextMeshProUGUI main = Text(row, size, colour, TextAlignmentOptions.MidlineLeft);
        extra = Text(row, size * 0.8f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.MidlineLeft);
        return main;
    }

    private TextMeshProUGUI Text(Transform parent, float size, Color colour, TextAlignmentOptions alignment)
    {
        RectTransform rect = NewRect("Text", parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }

        text.fontSize = size;
        text.color = colour;
        text.alignment = alignment;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
