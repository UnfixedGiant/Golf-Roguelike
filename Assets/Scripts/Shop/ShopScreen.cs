using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// The clubhouse pro shop, built at runtime in the choice cards' pixel style: four shelves (balls,
/// hats, trails, upgrades), a row of item slots, and a details panel with one action button (buy,
/// upgrade or equip). Spends banked gold through ShopCatalog / SaveData; the ball behind the screen
/// re-dresses itself as things are equipped (BallCosmetics).
///
/// Controls: click a slot to select it (click it again to equip something you own), then the
/// button. Keys: 1-4 or Q/E change shelf, Left/Right (A/D) browse, Enter/Space buy or equip,
/// Esc leaves.
///
/// Slot art is 30x32 (Tools/ArtGen shop_slot_layers) drawn at ArtScale; text and previews are
/// placed in its art pixels. Runs on unscaled time.
/// </summary>
public class ShopScreen : MonoBehaviour
{
    public const float ArtScale = 8f;
    private static readonly Vector2 SlotArt = new Vector2(30f, 32f);
    // The preview well, inclusive art pixels from the slot's top-left (SLOT_WELL in the generator).
    private const int WellX0 = 3, WellY0 = 3, WellX1 = 26, WellY1 = 19;
    private const float SlotSpacing = 16f;

    private static readonly Color Dim = new Color(0.07f, 0.05f, 0.09f, 0.84f);
    private static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xf0);
    private static readonly Color ButtonOn = new Color32(0x37, 0x94, 0x6e, 0xff);
    private static readonly Color ButtonOff = new Color32(0x45, 0x3d, 0x48, 0xff);
    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.45f);

    private static ShopScreen current;

    /// <summary>Is the shop showing? (PauseMenu and others stay out of the way.)</summary>
    public static bool IsOpen => current != null;

    private TMP_FontAsset font;
    private ShopArt art;
    private CardStyle style;
    private CanvasGroup group;
    private RectTransform content;

    private TextMeshProUGUI goldText;
    private float goldPunch = 1f;
    private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
    private readonly List<Image> tabBars = new List<Image>();

    private RectTransform shelf;
    private readonly List<ShopSlot> slots = new List<ShopSlot>();
    private List<ShopItem> items = new List<ShopItem>();
    private int categoryIndex = -1;
    private int selected;

    private TextMeshProUGUI detailName;
    private TextMeshProUGUI detailBody;
    private RectTransform actionRect;
    private Image actionImage;
    private TextMeshProUGUI actionText;
    private float actionShake = 1f;

    private bool leaving;

    /// <summary>Open the shop and wait until the player leaves it.</summary>
    public static IEnumerator Run(TMP_FontAsset font)
    {
        if (current != null)
        {
            yield break;
        }

        GameObject go = new GameObject("Shop Screen");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200; // over the HUD (50), under the fader (500)
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        ShopScreen screen = go.AddComponent<ShopScreen>();
        current = screen;
        screen.style = CardStyle.Default;
        screen.font = font != null ? font : (screen.style != null ? screen.style.font : null);
        screen.art = ShopArt.Default;
        screen.Build();

        for (float t = 0f; t < 0.2f && screen != null; t += Time.unscaledDeltaTime)
        {
            screen.group.alpha = t / 0.2f;
            yield return null;
        }

        while (screen != null && !screen.leaving)
        {
            if (screen.group.alpha < 1f)
            {
                screen.group.alpha = 1f;
            }

            yield return null;
        }

        for (float t = 0f; t < 0.18f && screen != null; t += Time.unscaledDeltaTime)
        {
            screen.group.alpha = 1f - t / 0.18f;
            yield return null;
        }

        if (screen != null)
        {
            Destroy(screen.gameObject);
        }
    }

    private void OnDestroy()
    {
        if (current == this)
        {
            current = null;
        }
    }

    // ------------------------------------------------------------------ building

    private void Build()
    {
        content = NewRect("Content", transform);
        Stretch(content);
        group = content.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        content.gameObject.AddComponent<Image>().color = Dim; // also swallows clicks

        TextMeshProUGUI title = Text(content, 96f, Color.white, TextAlignmentOptions.Center, false);
        Place(title.rectTransform, 0f, 0.86f, 1f, 0.96f);
        title.text = "PRO SHOP";

        goldText = Text(content, 48f, ChoiceScreen.Gold, TextAlignmentOptions.Center, false);
        Place(goldText.rectTransform, 0f, 0.80f, 1f, 0.86f);

        BuildTabs();

        shelf = NewRect("Shelf", content);
        shelf.anchorMin = shelf.anchorMax = shelf.pivot = new Vector2(0.5f, 0.47f);
        HorizontalLayoutGroup layout = shelf.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = SlotSpacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = shelf.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        BuildDetails();

        RectTransform leave = Button(content, "Leave", ButtonOff, () => leaving = true, out TextMeshProUGUI leaveText);
        leave.anchorMin = leave.anchorMax = new Vector2(0.5f, 0.065f);
        leave.sizeDelta = new Vector2(440f, 76f);
        leaveText.fontSize = 40f;
        leaveText.text = "LEAVE  [ESC]";

        SelectCategory(0);
    }

    private void BuildTabs()
    {
        ShopCategory[] categories = ShopCatalog.Categories;
        for (int i = 0; i < categories.Length; i++)
        {
            int index = i;
            RectTransform tab = Button(content, "Tab", Color.clear, () => SelectCategory(index), out TextMeshProUGUI label);
            tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0.745f);
            tab.anchoredPosition = new Vector2((i - (categories.Length - 1) / 2f) * 340f, 0f);
            tab.sizeDelta = new Vector2(320f, 80f);
            label.fontSize = 44f;
            label.text = $"{i + 1}  {ShopCatalog.Label(categories[i])}";
            tabLabels.Add(label);

            RectTransform bar = NewRect("Underline", tab);
            bar.anchorMin = new Vector2(0.12f, 0f);
            bar.anchorMax = new Vector2(0.88f, 0f);
            bar.pivot = new Vector2(0.5f, 0f);
            bar.sizeDelta = new Vector2(0f, ArtScale);
            Image barImage = bar.gameObject.AddComponent<Image>();
            barImage.color = ChoiceScreen.Gold;
            barImage.raycastTarget = false;
            tabBars.Add(barImage);
        }
    }

    private void BuildDetails()
    {
        RectTransform panel = NewRect("Details", content);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.205f);
        panel.sizeDelta = new Vector2(1500f, 176f);
        Image panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = Panel;
        panelImage.raycastTarget = false;

        detailName = Text(panel, 56f, Color.white, TextAlignmentOptions.BottomLeft, false);
        detailName.rectTransform.offsetMin = new Vector2(44f, 88f);
        detailName.rectTransform.offsetMax = new Vector2(-480f, -18f);

        detailBody = Text(panel, 36f, ChoiceScreen.Ice, TextAlignmentOptions.TopLeft, true);
        detailBody.rectTransform.offsetMin = new Vector2(44f, 16f);
        detailBody.rectTransform.offsetMax = new Vector2(-480f, -96f);

        actionRect = Button(panel, "Action", ButtonOn, DoAction, out actionText);
        actionRect.anchorMin = actionRect.anchorMax = new Vector2(1f, 0.5f);
        actionRect.pivot = new Vector2(1f, 0.5f);
        actionRect.anchoredPosition = new Vector2(-36f, 0f);
        actionRect.sizeDelta = new Vector2(400f, 104f);
        actionImage = actionRect.GetComponent<Image>();
        actionText.fontSize = 46f;
    }

    // ------------------------------------------------------------------ shelves and slots

    private void SelectCategory(int index)
    {
        ClearUiSelection();
        index = (index + ShopCatalog.Categories.Length) % ShopCatalog.Categories.Length;
        if (index == categoryIndex)
        {
            return;
        }

        categoryIndex = index;
        ShopCategory category = ShopCatalog.Categories[index];
        for (int i = 0; i < tabLabels.Count; i++)
        {
            bool active = i == index;
            tabLabels[i].color = active ? Color.white : Muted;
            tabBars[i].enabled = active;
        }

        foreach (ShopSlot slot in slots)
        {
            Destroy(slot.gameObject);
        }

        slots.Clear();
        items = ShopCatalog.InCategory(category);
        selected = 0;
        for (int i = 0; i < items.Count; i++)
        {
            ShopSlot slot = BuildSlot(items[i], i);
            slot.Appear(0.03f + i * 0.04f);
            slots.Add(slot);
            if (ShopCatalog.IsEquipped(items[i]))
            {
                selected = i; // open a cosmetics shelf on what the ball is wearing
            }
        }

        Refresh();
    }

    private ShopSlot BuildSlot(ShopItem item, int index)
    {
        Vector2 size = SlotArt * ArtScale;
        RectTransform root = NewRect($"Slot {index + 1}", shelf);
        LayoutElement le = root.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = size.x;
        le.preferredHeight = size.y;
        Image hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Button button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.targetGraphic = hit;
        button.onClick.AddListener(() => OnSlotClicked(index));

        RectTransform visual = NewRect("Visual", root);
        visual.anchorMin = visual.anchorMax = visual.pivot = new Vector2(0.5f, 0.5f);
        visual.sizeDelta = size;
        CanvasGroup slotGroup = visual.gameObject.AddComponent<CanvasGroup>();
        slotGroup.blocksRaycasts = false;

        Image glow = Layer(visual, "Glow", Sprite("Slot_Glow"), ChoiceScreen.Gold);
        glow.color = new Color(ChoiceScreen.Gold.r, ChoiceScreen.Gold.g, ChoiceScreen.Gold.b, 0f);
        Layer(visual, "Base", Sprite("Slot_Base"), art != null ? Color.white : Panel);
        Layer(visual, "Rim", Sprite("Slot_Rim"), item.Accent);

        RectTransform well = NewRect("Preview", visual);
        PlaceArt(well, WellX0, WellY0, WellX1, WellY1);
        Image[] pips = BuildPreview(well, item);

        TextMeshProUGUI name = Text(visual, 30f, Color.white, TextAlignmentOptions.Center, true);
        PlaceArt(name.rectTransform, 2, 21, 27, 25);
        name.fontSizeMin = 20f;
        name.text = item.Name.ToUpperInvariant();

        TextMeshProUGUI status = Text(visual, 30f, ChoiceScreen.Gold, TextAlignmentOptions.Center, false);
        PlaceArt(status.rectTransform, 2, 26, 27, 29);

        Image coin = null;
        Sprite coinSprite = Sprite("Coin-Sheet_0");
        if (coinSprite != null)
        {
            coin = Picture(visual, coinSprite, 4f, Vector2.zero);
            RectTransform coinRect = coin.rectTransform;
            coinRect.anchorMin = coinRect.anchorMax = new Vector2(0.5f, 1f - 28f / SlotArt.y);
        }

        ShopSlot slot = root.gameObject.AddComponent<ShopSlot>();
        slot.Visual = visual;
        slot.Group = slotGroup;
        slot.Glow = glow;
        slot.Preview = well;
        slot.Status = status;
        slot.Coin = coin;
        slot.Pips = pips;
        return slot;
    }

    /// <summary>
    /// What the item looks like, centred in the well: a big ball for finishes, the equipped ball
    /// wearing the hat, the trail's preview, or the upgrade's icon with one pip per level.
    /// </summary>
    private Image[] BuildPreview(RectTransform well, ShopItem item)
    {
        float s = ArtScale;
        switch (item.Category)
        {
            case ShopCategory.Ball:
                Picture(well, Sprite($"Skin_{item.Art}_X0"), s * 2f, Vector2.zero);
                return null;

            case ShopCategory.Hat:
                Sprite hat = string.IsNullOrEmpty(item.Art) ? null : Sprite("Hat_" + item.Art);
                if (hat == null)
                {
                    Picture(well, EquippedBallSprite(), s, Vector2.zero);
                }
                else
                {
                    // Centre the ball-and-hat pair (hat frame rows 1..15) rather than either sprite.
                    Picture(well, EquippedBallSprite(), s, new Vector2(0f, -4f * s));
                    Picture(well, hat, s, new Vector2(0f, -2f * s));
                }

                return null;

            case ShopCategory.Trail:
                Sprite trail = string.IsNullOrEmpty(item.Art) ? null : Sprite("TrailIcon_" + item.Art);
                Picture(well, trail != null ? trail : EquippedBallSprite(), s, Vector2.zero);
                return null;

            default:
                // Icon in the upper part of the well (rows 3..14), pips under it (rows 15..18).
                float wellCentreY = (WellY0 + WellY1 + 1) / 2f;
                Picture(well, Sprite(item.Art), s, new Vector2(0f, (wellCentreY - 9f) * s));
                if (style == null || style.pipFull == null)
                {
                    return null;
                }

                Image[] pips = new Image[item.MaxLevel];
                const float pip = 4f, gap = 2f;
                float width = item.MaxLevel * pip + (item.MaxLevel - 1) * gap;
                for (int i = 0; i < pips.Length; i++)
                {
                    float x = -width / 2f + i * (pip + gap) + pip / 2f;
                    pips[i] = Picture(well, style.pipEmpty, s, new Vector2(x * s, (wellCentreY - 17f) * s));
                }

                return pips;
        }
    }

    private Sprite EquippedBallSprite()
    {
        ShopItem skin = ShopCatalog.EquippedItem(ShopCategory.Ball);
        return Sprite($"Skin_{(skin != null ? skin.Art : "Classic")}_X0");
    }

    // ------------------------------------------------------------------ state

    private void Refresh()
    {
        int gold = SaveData.Gold;
        goldText.text = $"BANKED GOLD  {gold}";

        for (int i = 0; i < slots.Count; i++)
        {
            ShopItem item = items[i];
            ShopSlot slot = slots[i];
            slot.Selected = i == selected;

            string status;
            Color colour;
            bool price = false;
            if (ShopCatalog.IsEquipped(item))
            {
                status = "EQUIPPED";
                colour = ChoiceScreen.Good;
            }
            else if (ShopCatalog.IsMaxed(item))
            {
                status = item.IsUpgrade ? "MAXED" : "OWNED";
                colour = item.IsUpgrade ? ChoiceScreen.Good : ChoiceScreen.Ice;
            }
            else
            {
                int cost = ShopCatalog.NextPrice(item);
                status = cost.ToString();
                colour = cost <= gold ? ChoiceScreen.Gold : ChoiceScreen.Bad;
                price = true;
            }

            slot.Status.text = status;
            slot.Status.color = colour;
            if (slot.Coin != null)
            {
                slot.Coin.enabled = price;
                if (price)
                {
                    // Coin just left of the centred number (the coin art is 8 px wide in a 16 px frame).
                    float textWidth = slot.Status.GetPreferredValues(status).x;
                    slot.Coin.rectTransform.anchoredPosition = new Vector2(-textWidth / 2f - 26f, 0f);
                    slot.Status.rectTransform.anchoredPosition = new Vector2(14f, 0f);
                }
                else
                {
                    slot.Status.rectTransform.anchoredPosition = Vector2.zero;
                }
            }

            if (slot.Pips != null)
            {
                int level = ShopCatalog.Level(item);
                for (int p = 0; p < slot.Pips.Length; p++)
                {
                    bool owned = p < level;
                    slot.Pips[p].sprite = owned ? style.pipFull : style.pipEmpty;
                    slot.Pips[p].color = owned ? item.Accent : Color.white;
                }
            }
        }

        RefreshDetails(gold);
    }

    private void RefreshDetails(int gold)
    {
        if (items.Count == 0)
        {
            return;
        }

        ShopItem item = items[selected];
        detailName.color = item.Accent;
        detailName.text = item.IsUpgrade
            ? $"{item.Name.ToUpperInvariant()}  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Steel)}>LV {ShopCatalog.Level(item)}/{item.MaxLevel}</color>"
            : item.Name.ToUpperInvariant();
        detailBody.text = item.Description;

        bool enabled;
        if (ShopCatalog.IsEquipped(item))
        {
            actionText.text = "EQUIPPED";
            enabled = false;
        }
        else if (!item.IsUpgrade && ShopCatalog.IsOwned(item))
        {
            actionText.text = "EQUIP";
            enabled = true;
        }
        else if (ShopCatalog.IsMaxed(item))
        {
            actionText.text = "MAXED";
            enabled = false;
        }
        else
        {
            int cost = ShopCatalog.NextPrice(item);
            enabled = cost <= gold;
            string verb = item.IsUpgrade && ShopCatalog.Level(item) > 0 ? "UPGRADE" : "BUY";
            actionText.text = enabled ? $"{verb}  {cost}" : $"NEED {cost - gold} MORE";
        }

        actionImage.color = enabled ? ButtonOn : ButtonOff;
        actionText.color = enabled ? Color.white : Muted;
    }

    private void OnSlotClicked(int index)
    {
        ClearUiSelection();
        if (leaving || index < 0 || index >= items.Count)
        {
            return;
        }

        if (index == selected && !items[index].IsUpgrade && ShopCatalog.IsOwned(items[index]))
        {
            DoAction(); // clicking what you own again puts it on; buying always takes the button
            return;
        }

        selected = index;
        Refresh();
    }

    private void Select(int index)
    {
        if (items.Count == 0)
        {
            return;
        }

        selected = (index + items.Count) % items.Count;
        Refresh();
    }

    /// <summary>The button: equip what you own, otherwise buy (or upgrade) if the gold is there.</summary>
    private void DoAction()
    {
        ClearUiSelection();
        if (leaving || items.Count == 0)
        {
            return;
        }

        ShopItem item = items[selected];
        if (ShopCatalog.IsEquipped(item) || (item.IsUpgrade && ShopCatalog.IsMaxed(item)))
        {
            actionShake = 0f;
            return;
        }

        if (!item.IsUpgrade && ShopCatalog.IsOwned(item))
        {
            ShopCatalog.Equip(item);
            slots[selected].Pop();
        }
        else if (ShopCatalog.TryBuy(item))
        {
            slots[selected].Pop();
            goldPunch = 0f;
        }
        else
        {
            actionShake = 0f; // not enough gold
        }

        Refresh();
    }

    // ------------------------------------------------------------------ input and feedback

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        goldPunch = Mathf.Min(1f, goldPunch + dt / 0.3f);
        goldText.rectTransform.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(goldPunch * Mathf.PI));
        actionShake = Mathf.Min(1f, actionShake + dt / 0.3f);
        actionRect.anchoredPosition = new Vector2(-36f + Mathf.Sin(actionShake * Mathf.PI * 6f) * 14f * (1f - actionShake), 0f);

        if (leaving)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            leaving = true;
            return;
        }

        for (int i = 0; i < ShopCatalog.Categories.Length; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
            {
                SelectCategory(i);
            }
        }

        if (Input.GetKeyDown(KeyCode.Q)) SelectCategory(categoryIndex - 1);
        if (Input.GetKeyDown(KeyCode.E)) SelectCategory(categoryIndex + 1);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Select(selected - 1);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Select(selected + 1);
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
        {
            DoAction();
        }
    }

    /// <summary>
    /// A clicked Button stays selected in the EventSystem, and Enter/Space would then press it as
    /// well as running DoAction: one key press could buy two upgrade levels. Never keep it selected.
    /// </summary>
    private static void ClearUiSelection()
    {
        if (EventSystem.current != null)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }
    }

    // ------------------------------------------------------------------ building helpers

    private Sprite Sprite(string spriteName)
    {
        return art != null && !string.IsNullOrEmpty(spriteName) ? art.Find(spriteName) : null;
    }

    /// <summary>A sprite at <paramref name="scale"/> screen px per sprite px, centred plus an offset.</summary>
    private static Image Picture(RectTransform parent, Sprite sprite, float scale, Vector2 offset)
    {
        RectTransform rect = NewRect("Picture", parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = offset;
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.enabled = sprite != null;
        if (sprite != null)
        {
            rect.sizeDelta = sprite.rect.size * scale;
        }

        return image;
    }

    private static Image Layer(RectTransform parent, string name, Sprite sprite, Color colour)
    {
        RectTransform rect = NewRect(name, parent);
        Stretch(rect);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    private RectTransform Button(RectTransform parent, string name, Color colour, UnityEngine.Events.UnityAction onClick,
                                 out TextMeshProUGUI label)
    {
        RectTransform rect = NewRect(name, parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = colour;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colours = button.colors;
        colours.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        colours.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colours.colorMultiplier = 1.2f;
        button.colors = colours;
        button.onClick.AddListener(onClick);
        label = Text(rect, 40f, Color.white, TextAlignmentOptions.Center, false);
        return rect;
    }

    /// <summary>Fit a rect to slot art pixels x0..x1, y0..y1 (inclusive, from the art's top-left).</summary>
    private static void PlaceArt(RectTransform rect, float x0, float y0, float x1, float y1)
    {
        rect.anchorMin = new Vector2(x0 / SlotArt.x, 1f - (y1 + 1f) / SlotArt.y);
        rect.anchorMax = new Vector2((x1 + 1f) / SlotArt.x, 1f - y0 / SlotArt.y);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
    {
        rect.anchorMin = new Vector2(xMin, yMin);
        rect.anchorMax = new Vector2(xMax, yMax);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private TextMeshProUGUI Text(Transform parent, float size, Color colour, TextAlignmentOptions alignment, bool wrap)
    {
        RectTransform rect = NewRect("Text", parent);
        Stretch(rect);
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
