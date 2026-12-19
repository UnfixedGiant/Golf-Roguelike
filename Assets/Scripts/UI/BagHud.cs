using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The caddie bag on the HUD, just right of the health bar: the item's icon in a card-style frame,
/// a pip per kill it needs, and the key. The rim turns gold and the frame breathes once it's full.
/// Hidden while the bag is empty. Built at runtime on the course HUD's canvas.
/// </summary>
public class BagHud : MonoBehaviour
{
    private const float ArtScale = 6f;
    private const float FrameSize = 16f * ArtScale;
    private const float PipScale = 4f;
    private const float Gap = 18f;

    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.5f);

    private RectTransform root;
    private RectTransform frame;
    private CanvasGroup group;
    private Image rim;
    private Image icon;
    private TextMeshProUGUI nameText;
    private TextMeshProUGUI keyText;
    private RectTransform pipRow;
    private Image[] pips = new Image[0];
    private RectTransform healthBar;
    private Canvas healthCanvas;
    private Canvas canvas;
    private CaddieBag bag;
    private CardStyle style;

    private BagItem shownItem = BagItem.None;
    private int shownCharge = -1;
    private float pop = 1f;
    private float visible;

    public static BagHud Create(CourseHud hud, TMP_FontAsset font, CaddieBag bag)
    {
        RectTransform rect = NewRect("Caddie Bag", hud.transform);
        BagHud bagHud = rect.gameObject.AddComponent<BagHud>();
        bagHud.root = rect;
        bagHud.bag = bag;
        bagHud.canvas = hud.GetComponent<Canvas>();
        bagHud.style = CardStyle.Default;
        bagHud.Build(font != null ? font : (bagHud.style != null ? bagHud.style.font : null));
        if (bag != null)
        {
            bag.OnUsed += bagHud.HandleUsed;
        }

        return bagHud;
    }

    private void OnDestroy()
    {
        if (bag != null)
        {
            bag.OnUsed -= HandleUsed;
        }
    }

    private void HandleUsed(BagItem item)
    {
        pop = 0f;
    }

    private void Build(TMP_FontAsset font)
    {
        root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 0.5f);
        root.sizeDelta = new Vector2(FrameSize + Gap + 300f, FrameSize);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;

        HudArt art = HudArt.Default;
        frame = NewRect("Frame", root);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0f, 0.5f);
        frame.sizeDelta = new Vector2(FrameSize, FrameSize);
        Image back = Sliced(frame, "Base", art != null ? art.Find("Btn_Base") : null, Color.white);
        if (back.sprite == null)
        {
            back.color = ChoiceScreen.Panel;
        }

        rim = Sliced(frame, "Rim", art != null ? art.Find("Btn_Rim") : null, ChoiceScreen.Steel);

        RectTransform iconRect = NewRect("Icon", frame);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(12f, 12f) * ArtScale;
        icon = iconRect.gameObject.AddComponent<Image>();
        icon.raycastTarget = false;

        nameText = Text(root, font, 30f, Color.white, TextAlignmentOptions.BottomLeft);
        nameText.rectTransform.offsetMin = new Vector2(FrameSize + Gap, FrameSize * 0.62f);

        pipRow = NewRect("Pips", root);
        pipRow.anchorMin = pipRow.anchorMax = pipRow.pivot = new Vector2(0f, 0.5f);
        pipRow.anchoredPosition = new Vector2(FrameSize + Gap, 2f);

        keyText = Text(root, font, 26f, Muted, TextAlignmentOptions.TopLeft);
        keyText.rectTransform.offsetMax = new Vector2(0f, -FrameSize * 0.64f);
        keyText.rectTransform.offsetMin = new Vector2(FrameSize + Gap, 0f);
    }

    private void LateUpdate()
    {
        Place();
        BagItem item = RunState.Bag;
        int charge = RunState.BagCharge;
        if (item != shownItem)
        {
            Rebuild(item);
            pop = 0f;
        }

        if (charge != shownCharge)
        {
            shownCharge = charge;
            RefreshPips(item, charge);
        }

        float dt = Time.unscaledDeltaTime;
        visible = Mathf.MoveTowards(visible, item != BagItem.None ? 1f : 0f, dt * 5f);
        group.alpha = visible;
        pop = Mathf.Min(1f, pop + dt / 0.3f);

        bool ready = RunState.BagReady;
        float breathe = ready ? 0.04f * Mathf.Sin(Time.unscaledTime * 5f) : 0f;
        frame.localScale = Vector3.one * (1f + breathe + 0.18f * Mathf.Sin(pop * Mathf.PI));
        rim.color = ready ? ChoiceScreen.Gold : ChoiceScreen.Steel;
        icon.color = ready ? Color.white : new Color(1f, 1f, 1f, 0.55f);
        keyText.text = ready
            ? $"<color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>READY</color>  [{CaddieBag.UseKey.ToString().ToUpperInvariant()}]"
            : $"{charge}/{BagItems.Charges(item)} KILLS";
    }

    private void Rebuild(BagItem item)
    {
        shownItem = item;
        shownCharge = -1;
        icon.sprite = BagItems.IconSprite(item);
        icon.enabled = icon.sprite != null;
        nameText.text = item != BagItem.None ? BagItems.Name(item).ToUpperInvariant() : "";
        nameText.color = BagItems.Accent(item);

        foreach (Image pip in pips)
        {
            Destroy(pip.gameObject);
        }

        int count = BagItems.Charges(item);
        pips = new Image[count];
        Sprite empty = style != null ? style.pipEmpty : null;
        float size = 4f * PipScale;
        for (int i = 0; i < count; i++)
        {
            RectTransform r = NewRect($"Pip {i + 1}", pipRow);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(size, size);
            r.anchoredPosition = new Vector2(i * (size + 6f), 0f);
            pips[i] = r.gameObject.AddComponent<Image>();
            pips[i].sprite = empty;
            pips[i].raycastTarget = false;
        }
    }

    private void RefreshPips(BagItem item, int charge)
    {
        for (int i = 0; i < pips.Length; i++)
        {
            bool full = i < charge;
            if (style != null)
            {
                pips[i].sprite = full ? style.pipFull : style.pipEmpty;
            }

            pips[i].color = full ? BagItems.Accent(item) : Color.white;
        }
    }

    /// <summary>Just right of the health bar, centred on it (top-left corner if there's none).</summary>
    private void Place()
    {
        if (healthBar == null)
        {
            HealthBar bar = FindObjectOfType<HealthBar>();
            if (bar != null)
            {
                healthBar = (RectTransform)bar.transform;
                healthCanvas = bar.GetComponentInParent<Canvas>();
            }
        }

        RectTransform canvasRect = (RectTransform)canvas.transform;
        if (healthBar == null || !healthBar.gameObject.activeInHierarchy)
        {
            root.anchoredPosition = new Vector2(28f, -160f);
            return;
        }

        Vector3[] corners = new Vector3[4];
        healthBar.GetWorldCorners(corners);
        Camera cam = healthCanvas != null && healthCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? healthCanvas.worldCamera : null;
        Vector2 rightMiddle = RectTransformUtility.WorldToScreenPoint(cam, (corners[2] + corners[3]) * 0.5f);
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, rightMiddle, null, out Vector2 local))
        {
            // Local point is from the canvas centre; the root is anchored top-left.
            Vector2 size = canvasRect.rect.size;
            root.anchoredPosition = new Vector2(local.x + size.x * 0.5f + Gap, local.y - size.y * 0.5f);
        }
    }

    // ------------------------------------------------------------------ building helpers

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
