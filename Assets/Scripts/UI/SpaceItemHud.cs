using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Space item in the bottom-left corner: its icon in a card-style frame,
/// a shade over the icon that drains as the cooldown runs out, the name, and READY [SPACE] or the
/// seconds left. The rim turns gold and the frame pops when it's ready again. Built at runtime on
/// the course HUD's canvas, in runs and in the clubhouse. The equipped club sits above it, smaller.
/// </summary>
public class SpaceItemHud : MonoBehaviour
{
    private const float ArtScale = 6f;
    private const float FrameSize = 16f * ArtScale;
    private const float Gap = 18f;
    private const float Margin = 28f;
    private const float Inset = 2f * ArtScale; // the shade stays inside the frame's rim

    /// <summary>Height the widget takes from the bottom of the screen (the clubhouse hint sits above it).</summary>
    public const float Height = Margin + FrameSize + ClubGap + FrameSize * ClubScale;

    private const float ClubGap = 14f;
    private const float PanelPad = 12f;
    private const float PanelWidth = 310f; // fits "READY  [SPACE]"
    private const float ClubScale = 2f / 3f;

    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.55f);
    private static readonly Color Shade = new Color(0.07f, 0.05f, 0.09f, 0.7f);

    private Ball ball;
    private RectTransform frame;
    private RectTransform shade;
    private Image rim;
    private Image icon;
    private TextMeshProUGUI nameText;
    private TextMeshProUGUI stateText;

    private Image clubIcon;
    private TextMeshProUGUI clubText;

    private Club shownClub;
    private SpaceItem shownItem;
    private bool shownBuilt;
    private int shownTenths = -1; // 0: ready, otherwise 1 + the tenths of a second left
    private bool wasReady = true;
    private float pop = 1f;

    public static SpaceItemHud Create(CourseHud hud, TMP_FontAsset font, Ball ball)
    {
        RectTransform root = NewRect("Space Item", hud.transform);
        SpaceItemHud widget = root.gameObject.AddComponent<SpaceItemHud>();
        widget.ball = ball;
        CardStyle style = CardStyle.Default;
        widget.Build(root, font != null ? font : (style != null ? style.font : null));
        ball.OnSpaceItemUsed += widget.HandleUsed;
        return widget;
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnSpaceItemUsed -= HandleUsed;
        }
    }

    private void HandleUsed(SpaceItem item)
    {
        pop = 0f;
    }

    private void Build(RectTransform root, TMP_FontAsset font)
    {
        root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
        root.anchoredPosition = new Vector2(Margin, Margin);
        root.sizeDelta = new Vector2(FrameSize + Gap + 320f, FrameSize);

        // The labels are pale: without a panel they wash out on snow.
        RectTransform panel = Sliced(root, "Panel", null, CourseHud.Panel).rectTransform;
        panel.offsetMin = new Vector2(-PanelPad, -PanelPad);
        panel.offsetMax = new Vector2(PanelWidth - root.sizeDelta.x, ClubGap + FrameSize * ClubScale + PanelPad);

        HudArt art = HudArt.Default;
        frame = NewRect("Frame", root);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 0.5f);
        frame.sizeDelta = new Vector2(FrameSize, FrameSize);
        Image back = Sliced(frame, "Base", art != null ? art.Find("Btn_Base") : null, Color.white);
        if (back.sprite == null)
        {
            back.color = ChoiceScreen.Panel;
        }

        RectTransform iconRect = NewRect("Icon", frame);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(12f, 12f) * ArtScale;
        icon = iconRect.gameObject.AddComponent<Image>();
        icon.raycastTarget = false;

        // The cooldown shade covers the icon from the bottom up to the time left, so it drains downwards.
        shade = NewRect("Cooldown", frame);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = new Vector2(1f, 0f);
        shade.offsetMin = new Vector2(Inset, Inset);
        shade.offsetMax = new Vector2(-Inset, Inset);
        Image shadeImage = shade.gameObject.AddComponent<Image>();
        shadeImage.color = Shade;
        shadeImage.raycastTarget = false;

        rim = Sliced(frame, "Rim", art != null ? art.Find("Btn_Rim") : null, ChoiceScreen.Gold);

        nameText = Text(root, font, 30f, Color.white, TextAlignmentOptions.BottomLeft);
        nameText.rectTransform.offsetMin = new Vector2(FrameSize + Gap, FrameSize * 0.5f + 4f);

        stateText = Text(root, font, 26f, Muted, TextAlignmentOptions.TopLeft);
        stateText.rectTransform.offsetMin = new Vector2(FrameSize + Gap, 0f);
        stateText.rectTransform.offsetMax = new Vector2(0f, -FrameSize * 0.5f - 4f);

        RectTransform club = NewRect("Club", root);
        club.anchorMin = club.anchorMax = new Vector2(0f, 1f);
        club.pivot = Vector2.zero;
        club.anchoredPosition = new Vector2(0f, ClubGap);
        club.sizeDelta = new Vector2(FrameSize, FrameSize);
        club.localScale = Vector3.one * ClubScale;
        Sliced(club, "Base", art != null ? art.Find("Btn_Base") : null, back.color);
        clubIcon = Sliced(club, "Icon", null, Color.white);
        clubIcon.rectTransform.sizeDelta = new Vector2(12f, 12f) * ArtScale - club.sizeDelta;
        Sliced(club, "Rim", art != null ? art.Find("Btn_Rim") : null, ChoiceScreen.Steel);
        clubText = Text(club, font, 36f, Color.white, TextAlignmentOptions.Left);
        clubText.rectTransform.offsetMin = new Vector2(FrameSize + Gap / ClubScale, 0f);
        clubText.rectTransform.offsetMax = new Vector2(FrameSize + 400f, 0f);
    }

    private void LateUpdate()
    {
        if (ball == null)
        {
            return;
        }

        if (!shownBuilt || ball.Club != shownClub)
        {
            shownClub = ball.Club;
            clubIcon.sprite = Clubs.Icon(shownClub);
            clubIcon.enabled = clubIcon.sprite != null;
            clubText.text = shownClub.ToString().ToUpperInvariant();
            clubText.color = Clubs.Accent(shownClub);
        }

        SpaceItem item = ball.SpaceItem;
        if (!shownBuilt || item != shownItem)
        {
            shownBuilt = true;
            shownItem = item;
            icon.sprite = SpaceItems.Icon(item);
            icon.enabled = icon.sprite != null;
            nameText.text = SpaceItems.Name(item).ToUpperInvariant();
            nameText.color = SpaceItems.Accent(item);
        }

        float cooldown = ball.SpaceCooldown01;
        bool ready = cooldown <= 0f;
        if (ready && !wasReady)
        {
            pop = 0f; // ready again
        }

        wasReady = ready;
        float inner = FrameSize - 2f * Inset;
        shade.offsetMax = new Vector2(-Inset, Inset + inner * cooldown);
        shade.gameObject.SetActive(!ready);

        pop = Mathf.Min(1f, pop + Time.unscaledDeltaTime / 0.3f);
        frame.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(pop * Mathf.PI));
        rim.color = ready ? ChoiceScreen.Gold : ChoiceScreen.Steel;
        icon.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.6f);

        int tenths = ready ? 0 : 1 + Mathf.RoundToInt(ball.SpaceCooldownLeft * 10f);
        if (tenths != shownTenths)
        {
            shownTenths = tenths;
            stateText.text = ready
                ? $"<color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>READY</color>  [{ball.SpaceKey.ToString().ToUpperInvariant()}]"
                : $"{(tenths - 1) / 10f:0.0}s";
        }
    }

    private static Image Sliced(RectTransform parent, string name, Sprite sprite, Color colour)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        if (sprite != null)
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 100f / (sprite.pixelsPerUnit * ArtScale);
        }

        return image;
    }

    private static TextMeshProUGUI Text(RectTransform parent, TMP_FontAsset font, float size, Color colour, TextAlignmentOptions alignment)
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
