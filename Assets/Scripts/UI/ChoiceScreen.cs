using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen picker built at runtime, in the HUD's pixel style: a dimmed backdrop, a title and
/// a row of cards (blessings on level-up, favors after each hole, the bonus-holes choice), or a
/// results panel with one button (end of run). The game is paused (timeScale 0) while it is open;
/// everything animates on unscaled time. Number keys 1-3 pick a card; Enter or Space presses the
/// results button. One screen is shared by everything (ChoiceScreen.Shared).
///
/// Cards are layered pixel art from CardStyle (Resources/CardStyle): a dark base, an accent layer
/// tinted with the card's colour, an icon in the socket, level pips and a hover glow. Text and
/// pips are placed in art pixels (CardArt) so they line up with the art at ArtScale.
/// </summary>
public class ChoiceScreen : MonoBehaviour
{
    public struct Card
    {
        public string Title;
        public string Body;
        /// <summary>Shown at the bottom when the card has no level pips (MaxLevel 0).</summary>
        public string Footer;
        public Color Accent;
        /// <summary>12x12 icon for the socket (optional).</summary>
        public Sprite Icon;
        /// <summary>Small label under the title, e.g. "FIRE BLESSING" (optional).</summary>
        public string Tag;
        /// <summary>Current level or stacks; picking the card fills the next pip.</summary>
        public int Level;
        /// <summary>Number of pips; 0 shows Footer instead.</summary>
        public int MaxLevel;

        public Card(string title, string body, string footer, Color accent)
        {
            Title = title;
            Body = body;
            Footer = footer;
            Accent = accent;
            Icon = null;
            Tag = null;
            Level = 0;
            MaxLevel = 0;
        }
    }

    public static readonly Color Gold = new Color32(0xfb, 0xf2, 0x36, 0xff);
    public static readonly Color Good = new Color32(0x99, 0xe5, 0x50, 0xff);
    public static readonly Color Bad = new Color32(0xd9, 0x57, 0x63, 0xff);
    public static readonly Color Ice = new Color32(0xcb, 0xdb, 0xfc, 0xff);
    public static readonly Color Orange = new Color32(0xdf, 0x71, 0x26, 0xff);
    public static readonly Color Sky = new Color32(0x63, 0x9b, 0xff, 0xff);
    public static readonly Color Cream = new Color32(0xee, 0xc3, 0x9a, 0xff);
    public static readonly Color Steel = new Color32(0x9b, 0xad, 0xb7, 0xff);
    public static readonly Color Cyan = new Color32(0x5f, 0xcd, 0xe4, 0xff);
    public static readonly Color Magenta = new Color32(0xd7, 0x7b, 0xba, 0xff);

    private static readonly Color Dim = new Color(0.07f, 0.05f, 0.09f, 0.72f);
    private static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xf0);
    private static readonly Color ButtonColour = new Color32(0x37, 0x94, 0x6e, 0xff);
    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.45f);

    // Card art is 34x54 (a 32x52 card plus a 1px glow margin); 9 screen px per art px keeps it
    // crisp at 1080p. These match card_layers() in Tools/ArtGen/generate_art.py.
    public const float ArtScale = 9f;
    private static readonly Vector2 CardArt = new Vector2(34f, 54f);
    private static readonly Vector2 CardSize = CardArt * ArtScale;
    private const int MaxPips = 5;           // what fits on the card's footer
    private const float HintHeight = 56f;    // the [1] key hint under each card

    private static ChoiceScreen shared;

    private TMP_FontAsset font;
    private CardStyle style;
    private RectTransform content;
    private CanvasGroup contentGroup;

    public bool IsOpen { get; private set; }

    /// <summary>Is the shared screen showing something? (Doesn't create one.)</summary>
    public static bool AnyOpen => shared != null && shared.IsOpen;

    /// <summary>The scene's choice screen, created on first use.</summary>
    public static ChoiceScreen Shared
    {
        get
        {
            if (shared == null)
            {
                CardStyle style = CardStyle.Default;
                shared = Create(style != null ? style.font : null);
            }

            return shared;
        }
    }

    public static ChoiceScreen Create(TMP_FontAsset font)
    {
        GameObject go = new GameObject("Choice Screen");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // over the HUD (50) and level-up cards (0), under the fader (500)
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        ChoiceScreen screen = go.AddComponent<ChoiceScreen>();
        screen.style = CardStyle.Default;
        screen.font = font != null ? font : (screen.style != null ? screen.style.font : null);
        if (shared == null)
        {
            shared = screen;
        }

        return screen;
    }

    // ------------------------------------------------------------------ cards

    /// <summary>Show the cards and wait for a pick. <paramref name="chosen"/> gets the card's index.</summary>
    public IEnumerator Choose(string title, string subtitle, IList<Card> cards, Action<int> chosen)
    {
        Open(title, subtitle);
        int picked = -1;

        RectTransform row = NewRect("Cards", content);
        row.anchorMin = row.anchorMax = row.pivot = new Vector2(0.5f, 0.42f);
        HorizontalLayoutGroup layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 64f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = row.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        List<ChoiceCard> built = new List<ChoiceCard>();
        for (int i = 0; i < cards.Count; i++)
        {
            int index = i;
            ChoiceCard card = BuildCard(row, cards[i], i + 1, () =>
            {
                if (picked < 0 && built[index].Interactable)
                {
                    picked = index;
                }
            });
            card.Appear(0.12f + i * 0.07f, i);
            built.Add(card);
        }

        while (picked < 0)
        {
            for (int i = 0; i < built.Count && i < 9; i++)
            {
                bool key = Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i);
                if (key && built[i].Interactable)
                {
                    picked = i;
                }
            }

            yield return null;
        }

        for (int i = 0; i < built.Count; i++)
        {
            built[i].Dismiss(i == picked);
        }

        yield return new WaitForSecondsRealtime(0.3f);
        yield return Close();
        chosen?.Invoke(picked);
    }

    private ChoiceCard BuildCard(RectTransform parent, Card data, int number, Action onClick)
    {
        RectTransform slot = NewRect($"Card {number}", parent);
        LayoutElement le = slot.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = CardSize.x;
        le.preferredHeight = CardSize.y + HintHeight;

        // Invisible hit area on the slot, so the card can move under the pointer without flicker.
        Image hit = slot.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Button button = slot.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = hit;
        button.onClick.AddListener(() => onClick());

        RectTransform visual = NewRect("Visual", slot);
        visual.anchorMin = visual.anchorMax = new Vector2(0.5f, 1f);
        visual.pivot = new Vector2(0.5f, 1f);
        visual.sizeDelta = new Vector2(CardSize.x, CardSize.y + HintHeight);
        CanvasGroup group = visual.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        RectTransform face = NewRect("Face", visual);
        face.anchorMin = face.anchorMax = face.pivot = new Vector2(0.5f, 1f);
        face.sizeDelta = CardSize;

        Image glow = Layer(face, "Glow", style != null ? style.cardGlow : null, data.Accent);
        glow.color = new Color(data.Accent.r, data.Accent.g, data.Accent.b, 0f);
        if (style != null && style.cardBase != null)
        {
            Layer(face, "Base", style.cardBase, Color.white);
            Layer(face, "Header", style.cardHeader, HeaderTint(data.Accent));
            Layer(face, "Accent", style.cardAccent, data.Accent);
        }
        else
        {
            Layer(face, "Base", null, Panel); // no style asset: a plain panel still works
        }

        RectTransform icon = null;
        if (data.Icon != null)
        {
            Image iconImage = Layer(face, "Icon", data.Icon, Color.white);
            icon = iconImage.rectTransform;
            PlaceArt(icon, 11, 6, 22, 17);
        }

        TextMeshProUGUI title = Text(face, 40f, data.Accent, TextAlignmentOptions.Center, true);
        PlaceArt(title.rectTransform, 3, 23, 30, 30);
        title.fontSizeMin = 24f;
        title.lineSpacing = -12f; // two-line names stay clear of the tag
        title.text = data.Title;

        if (!string.IsNullOrEmpty(data.Tag))
        {
            Color tagColour = Color.Lerp(data.Accent, Panel, 0.35f);
            TextMeshProUGUI tag = Text(face, 22f, tagColour, TextAlignmentOptions.Center, false);
            PlaceArt(tag.rectTransform, 3, 31, 30, 32);
            tag.text = data.Tag;
        }

        TextMeshProUGUI body = Text(face, 28f, Ice, TextAlignmentOptions.Center, true);
        PlaceArt(body.rectTransform, 3, 33, 30, 44);
        body.fontSizeMin = 18f;
        body.text = data.Body;

        Image nextPip = null;
        if (data.MaxLevel > 0 && data.MaxLevel <= MaxPips && style != null && style.pipFull != null)
        {
            nextPip = BuildPips(face, data);
        }
        else
        {
            string footerText = data.MaxLevel > 0 ? $"LV {data.Level + 1}/{data.MaxLevel}" : data.Footer;
            TextMeshProUGUI footer = Text(face, 30f, Gold, TextAlignmentOptions.Center, false);
            PlaceArt(footer.rectTransform, 3, 46, 30, 50);
            footer.text = footerText;
        }

        if (data.MaxLevel > 0 && data.Level == 0 && style != null && style.badgeNew != null)
        {
            Image badge = Layer(face, "New", style.badgeNew, Color.white);
            PlaceArt(badge.rectTransform, 20, -3, 37, 5); // pinned over the top-right corner
        }

        TextMeshProUGUI hint = Text(visual, 30f, Muted, TextAlignmentOptions.Center, false);
        hint.rectTransform.anchorMin = new Vector2(0f, 0f);
        hint.rectTransform.anchorMax = new Vector2(1f, 0f);
        hint.rectTransform.pivot = new Vector2(0.5f, 0f);
        hint.rectTransform.sizeDelta = new Vector2(0f, 44f);
        hint.text = $"[{number}]";

        ChoiceCard card = slot.gameObject.AddComponent<ChoiceCard>();
        card.Visual = visual;
        card.Group = group;
        card.Glow = glow;
        card.Icon = icon;
        card.NextPip = nextPip;
        if (style != null)
        {
            card.PipOn = style.pipFull;
            card.PipOff = style.pipEmpty;
        }

        return card;
    }

    /// <summary>
    /// The header band's colour: the accent darkened more the brighter it is, so a gold or ice
    /// card's header is as dark as an orange one's and the icon socket stands out on all of them.
    /// </summary>
    public static Color HeaderTint(Color accent)
    {
        float luminance = 0.299f * accent.r + 0.587f * accent.g + 0.114f * accent.b;
        float scale = Mathf.Clamp(0.5f / Mathf.Max(0.01f, luminance), 0.3f, 1f);
        return new Color(accent.r * scale, accent.g * scale, accent.b * scale, 1f);
    }

    /// <summary>
    /// One pip per level along the card's footer: owned levels in the accent colour, the level this
    /// pick adds in white (ChoiceCard blinks it), the rest empty. Returns the white pip.
    /// </summary>
    private Image BuildPips(RectTransform face, Card data)
    {
        const int pipSize = 4, gap = 2, y = 47;
        int count = data.MaxLevel;
        int width = count * pipSize + (count - 1) * gap;
        int x0 = Mathf.FloorToInt((CardArt.x - width) / 2f);
        Image next = null;

        for (int i = 0; i < count; i++)
        {
            bool owned = i < data.Level;
            bool isNext = i == data.Level;
            Sprite sprite = owned || isNext ? style.pipFull : style.pipEmpty;
            Image pip = Layer(face, "Pip", sprite, owned ? data.Accent : Color.white);
            int x = x0 + i * (pipSize + gap);
            PlaceArt(pip.rectTransform, x, y, x + pipSize - 1, y + pipSize - 1);
            if (isNext)
            {
                next = pip;
            }
        }

        return next;
    }

    /// <summary>A full-card image layer (or a placed detail, once PlaceArt moves it).</summary>
    private static Image Layer(RectTransform parent, string name, Sprite sprite, Color colour)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    /// <summary>
    /// Fit a rect to art pixels x0..x1, y0..y1 (inclusive, counted from the card art's top-left),
    /// so UI details sit exactly on the art's pixel grid.
    /// </summary>
    private static void PlaceArt(RectTransform rect, float x0, float y0, float x1, float y1)
    {
        rect.anchorMin = new Vector2(x0 / CardArt.x, 1f - (y1 + 1f) / CardArt.y);
        rect.anchorMax = new Vector2((x1 + 1f) / CardArt.x, 1f - y0 / CardArt.y);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------ results

    /// <summary>
    /// A panel of label/value rows with one button. Returns once the button is pressed (or Enter,
    /// Space, and Esc too when <paramref name="escapeCloses"/>). The panel stays up: call Hide, or
    /// fade out and reload the scene.
    /// </summary>
    public IEnumerator ShowResults(string title, string subtitle, IList<KeyValuePair<string, string>> rows, string buttonLabel,
                                   bool escapeCloses = false)
    {
        Open(title, subtitle);
        bool pressed = false;

        RectTransform panel = NewRect("Results", content);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.42f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.gameObject.AddComponent<Image>().color = Panel;
        VerticalLayoutGroup column = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(48, 48, 36, 36);
        column.spacing = 14f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;
        ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        panel.sizeDelta = new Vector2(820f, 0f);
        CanvasGroup panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;

        foreach (KeyValuePair<string, string> row in rows)
        {
            RectTransform line = NewRect("Row", panel);
            LayoutElement le = line.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 52f;
            TextMeshProUGUI label = Text(line, 40f, Ice, TextAlignmentOptions.MidlineLeft, false);
            label.text = row.Key;
            TextMeshProUGUI value = Text(line, 40f, Color.white, TextAlignmentOptions.MidlineRight, false);
            value.text = row.Value;
        }

        RectTransform spacer = NewRect("Spacer", panel);
        spacer.gameObject.AddComponent<LayoutElement>().preferredHeight = 16f;

        RectTransform buttonRect = NewRect("Button", panel);
        LayoutElement ble = buttonRect.gameObject.AddComponent<LayoutElement>();
        ble.preferredHeight = 88f;
        Image buttonImage = buttonRect.gameObject.AddComponent<Image>();
        buttonImage.color = ButtonColour;
        Button button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colours.colorMultiplier = 1.2f;
        button.colors = colours;
        button.onClick.AddListener(() => pressed = true);
        TextMeshProUGUI buttonText = Text(buttonRect, 48f, Color.white, TextAlignmentOptions.Center, false);
        buttonText.text = buttonLabel;

        // Pop the panel in.
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.3f;
            float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, back);
            panelGroup.alpha = Mathf.Clamp01(k * 2f);
            yield return null;
        }

        panel.localScale = Vector3.one;
        panelGroup.alpha = 1f;

        while (!pressed)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) ||
                (escapeCloses && Input.GetKeyDown(KeyCode.Escape)))
            {
                pressed = true;
            }

            yield return null;
        }

        // Left open on purpose: the caller either hides it or fades out and reloads the scene.
    }

    /// <summary>Fade out a panel left open by ShowResults, and unpause.</summary>
    public IEnumerator Hide()
    {
        if (content != null)
        {
            yield return Close();
        }
    }

    // ------------------------------------------------------------------ open / close

    private void Open(string title, string subtitle)
    {
        if (content != null)
        {
            Destroy(content.gameObject);
        }

        IsOpen = true;
        Time.timeScale = 0f;

        content = NewRect("Content", transform);
        content.anchorMin = Vector2.zero;
        content.anchorMax = Vector2.one;
        content.offsetMin = content.offsetMax = Vector2.zero;
        contentGroup = content.gameObject.AddComponent<CanvasGroup>();

        Image dim = content.gameObject.AddComponent<Image>();
        dim.color = Dim; // also swallows clicks so nothing behind the screen reacts

        TextMeshProUGUI titleText = Text(content, 96f, Color.white, TextAlignmentOptions.Center, false);
        Place(titleText.rectTransform, 0f, 0.80f, 1f, 0.92f);
        titleText.text = title;

        TextMeshProUGUI subtitleText = Text(content, 44f, Gold, TextAlignmentOptions.Center, false);
        Place(subtitleText.rectTransform, 0f, 0.74f, 1f, 0.80f);
        subtitleText.text = subtitle;

        StartCoroutine(FadeIn(contentGroup));
    }

    private static IEnumerator FadeIn(CanvasGroup group)
    {
        group.alpha = 0f;
        for (float t = 0f; t < 0.2f && group != null; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / 0.2f;
            yield return null;
        }

        if (group != null)
        {
            group.alpha = 1f;
        }
    }

    private IEnumerator Close()
    {
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            contentGroup.alpha = 1f - t / 0.18f;
            yield return null;
        }

        Destroy(content.gameObject);
        content = null;
        IsOpen = false;
        Time.timeScale = 1f;
    }

    // ------------------------------------------------------------------ building helpers

    private static void Place(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
    {
        rect.anchorMin = new Vector2(xMin, yMin);
        rect.anchorMax = new Vector2(xMax, yMax);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI Text(Transform parent, float size, Color colour, TextAlignmentOptions alignment, bool wrap)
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
        text.enableWordWrapping = wrap;
        text.raycastTarget = false;
        if (wrap)
        {
            // Long favor names and descriptions shrink to fit the card instead of spilling out.
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.6f;
            text.fontSizeMax = size;
        }

        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
}
