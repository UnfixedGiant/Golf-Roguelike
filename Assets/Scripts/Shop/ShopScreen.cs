using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// A shop screen, built at runtime in the choice cards' pixel style: shelves of item slots and a
/// details panel with one action button. What it sells comes from an <see cref="IShopStock"/>:
/// the clubhouse pro shop (ProShopStock: shelves of cosmetics, clubs and upgrades, banked gold, the
/// ball behind the screen re-dressing itself as things are equipped) or the mid-run Caddie Shack
/// (CaddieShackStock: one shelf, this run's gold). A purchase with a follow-up (a hand of cards)
/// hides the shop while the cards are up.
///
/// Controls: click a slot to select it (click it again to equip something you own), then the
/// button. Keys: 1-5 or Q/E change shelf, Left/Right (A/D) browse, Up/Down (W/S) change row on a
/// grid shelf, Enter/Space buy or equip, Esc leaves. A stock that can refund (IRefundStock: the
/// upgrade board) gets a Refund All button right of Leave, which asks for a second click.
///
/// Slot art is 30x32 (Tools/ArtGen shop_slot_layers) drawn at ArtScale; text and previews are
/// placed in its art pixels. A shelf with more than MaxRow items becomes a grid of GridColumns
/// per row, its slots drawn at GridScale (6 screen px per art px) so two rows fit. Runs on
/// unscaled time.
/// </summary>
public class ShopScreen : MonoBehaviour
{
    public const float ArtScale = 8f;
    private static readonly Vector2 SlotArt = new Vector2(30f, 32f);
    // The preview well, inclusive art pixels from the slot's top-left (SLOT_WELL in the generator).
    private const int WellX0 = 3, WellY0 = 3, WellX1 = 26, WellY1 = 19;
    private const float SlotSpacing = 16f;
    private const int MaxRow = 7;
    private const int GridColumns = 6;
    private const float GridScale = 0.75f;
    private const float ConfirmSeconds = 3f;

    private static readonly Color Dim = new Color(0.07f, 0.05f, 0.09f, 0.84f);
    private static readonly Color Panel = new Color32(0x1c, 0x13, 0x1a, 0xf0);
    private static readonly Color ButtonOn = new Color32(0x37, 0x94, 0x6e, 0xff);
    private static readonly Color ButtonOff = new Color32(0x45, 0x3d, 0x48, 0xff);
    private static readonly Color Muted = new Color(1f, 1f, 1f, 0.45f);
    // A locked item's art is drawn as a dark silhouette, in a grey rim.
    private static readonly Color LockedTint = new Color(0.16f, 0.13f, 0.18f, 1f);
    private static readonly Color LockedRim = new Color(0.42f, 0.45f, 0.5f, 1f);

    private static ShopScreen current;

    /// <summary>Is the shop showing? (PauseMenu and others stay out of the way.)</summary>
    public static bool IsOpen => current != null;

    private TMP_FontAsset font;
    private IShopStock stock;
    private bool busy;
    private ShopArt art;
    private CardStyle style;
    private CanvasGroup group;
    private RectTransform content;

    private TextMeshProUGUI goldText;
    private float goldPunch = 1f;
    private readonly List<TextMeshProUGUI> tabLabels = new List<TextMeshProUGUI>();
    private readonly List<Image> tabBars = new List<Image>();

    private RectTransform shelf;
    private GridLayoutGroup shelfGrid;
    private int columns = 1;
    private float slotScale = 1f;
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

    private RectTransform refundRect;
    private Image refundImage;
    private TextMeshProUGUI refundText;
    private float refundConfirmUntil = -1f;

    private bool leaving;

    /// <summary>Open the pro shop and wait until the player leaves it.</summary>
    public static IEnumerator Run(TMP_FontAsset font)
    {
        return Run(font, new ProShopStock());
    }

    /// <summary>Open a shop selling <paramref name="stock"/> and wait until the player leaves it.</summary>
    public static IEnumerator Run(TMP_FontAsset font, IShopStock stock)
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
        screen.stock = stock;
        screen.Build();

        for (float t = 0f; t < 0.2f && screen != null; t += Time.unscaledDeltaTime)
        {
            screen.group.alpha = t / 0.2f;
            yield return null;
        }

        while (screen != null && !screen.leaving)
        {
            if (screen.group.alpha < 1f && !screen.busy)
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
        title.text = stock.Title;

        goldText = Text(content, 48f, ChoiceScreen.Gold, TextAlignmentOptions.Center, false);
        Place(goldText.rectTransform, 0f, 0.80f, 1f, 0.86f);

        BuildTabs();

        shelf = NewRect("Shelf", content);
        shelfGrid = shelf.gameObject.AddComponent<GridLayoutGroup>();
        shelfGrid.childAlignment = TextAnchor.MiddleCenter;
        shelfGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
        shelfGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        ContentSizeFitter fitter = shelf.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        BuildDetails();

        RectTransform leave = Button(content, "Leave", ButtonOff, () => leaving = true, out TextMeshProUGUI leaveText);
        leave.anchorMin = leave.anchorMax = new Vector2(0.5f, 0.065f);
        leave.sizeDelta = new Vector2(440f, 76f);
        leaveText.fontSize = 40f;
        leaveText.text = "LEAVE  [ESC]";

        if (stock is IRefundStock)
        {
            refundRect = Button(content, "Refund", ButtonOff, DoRefund, out refundText);
            refundRect.anchorMin = refundRect.anchorMax = new Vector2(0.5f, 0.065f);
            refundRect.anchoredPosition = new Vector2(480f, 0f); // right of Leave: the clubhouse HUD hint is bottom left
            refundRect.sizeDelta = new Vector2(440f, 76f);
            refundImage = refundRect.GetComponent<Image>();
            refundText.fontSize = 36f;
        }

        SelectCategory(0);
    }

    private void BuildTabs()
    {
        IList<string> shelves = stock.Shelves;
        if (shelves.Count <= 1)
        {
            return; // one shelf: no tabs to switch between
        }

        for (int i = 0; i < shelves.Count; i++)
        {
            int index = i;
            RectTransform tab = Button(content, "Tab", Color.clear, () => SelectCategory(index), out TextMeshProUGUI label);
            tab.anchorMin = tab.anchorMax = new Vector2(0.5f, 0.745f);
            tab.anchoredPosition = new Vector2((i - (shelves.Count - 1) / 2f) * 340f, 0f);
            tab.sizeDelta = new Vector2(320f, 80f);
            label.fontSize = 44f;
            label.text = $"{i + 1}  {shelves[i]}";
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
        int count = Mathf.Max(1, stock.Shelves.Count);
        index = (index + count) % count;
        if (index == categoryIndex)
        {
            return;
        }

        categoryIndex = index;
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
        items = stock.Items(index);
        selected = 0;
        refundConfirmUntil = -1f;
        LayoutShelf(items.Count);
        for (int i = 0; i < items.Count; i++)
        {
            ShopSlot slot = BuildSlot(items[i], i);
            slot.Appear(0.03f + i * 0.04f);
            slots.Add(slot);
            if (stock.IsEquipped(items[i]))
            {
                selected = i; // open a cosmetics shelf on what the ball is wearing
            }
        }

        Refresh();
    }

    /// <summary>One row of full-size slots, or a grid of smaller ones for a long shelf (the upgrade board).</summary>
    private void LayoutShelf(int count)
    {
        bool grid = count > MaxRow;
        columns = grid ? GridColumns : Mathf.Max(1, count);
        slotScale = grid ? GridScale : 1f;
        int rows = Mathf.CeilToInt(count / (float)columns);
        float spacing = SlotSpacing * slotScale;
        shelfGrid.constraintCount = columns;
        shelfGrid.cellSize = SlotArt * ArtScale * slotScale;
        shelfGrid.spacing = new Vector2(spacing, spacing);
        // Two rows sit midway between the tabs and the details panel; one row a little lower.
        Vector2 anchor = new Vector2(0.5f, rows > 1 ? 0.497f : 0.47f);
        shelf.anchorMin = shelf.anchorMax = shelf.pivot = anchor;
        shelf.anchoredPosition = Vector2.zero;
    }

    private ShopSlot BuildSlot(ShopItem item, int index)
    {
        Vector2 size = SlotArt * ArtScale;
        RectTransform root = NewRect($"Slot {index + 1}", shelf);
        Image hit = root.gameObject.AddComponent<Image>();
        hit.color = Color.clear;
        Button button = root.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.targetGraphic = hit;
        button.onClick.AddListener(() => OnSlotClicked(index));

        // The slot is built at full size and scaled as one piece, so text and art keep their places.
        RectTransform scaler = NewRect("Scaler", root);
        scaler.anchorMin = scaler.anchorMax = scaler.pivot = new Vector2(0.5f, 0.5f);
        scaler.sizeDelta = size;
        scaler.localScale = Vector3.one * slotScale;

        RectTransform visual = NewRect("Visual", scaler);
        visual.anchorMin = visual.anchorMax = visual.pivot = new Vector2(0.5f, 0.5f);
        visual.sizeDelta = size;
        CanvasGroup slotGroup = visual.gameObject.AddComponent<CanvasGroup>();
        slotGroup.blocksRaycasts = false;

        Image glow = Layer(visual, "Glow", Sprite("Slot_Glow"), ChoiceScreen.Gold);
        glow.color = new Color(ChoiceScreen.Gold.r, ChoiceScreen.Gold.g, ChoiceScreen.Gold.b, 0f);
        Layer(visual, "Base", Sprite("Slot_Base"), art != null ? Color.white : Panel);
        bool locked = stock.IsLocked(item);
        Layer(visual, "Rim", Sprite("Slot_Rim"), locked ? LockedRim : item.Accent);

        RectTransform well = NewRect("Preview", visual);
        PlaceArt(well, WellX0, WellY0, WellX1, WellY1);
        Image[] pips = BuildPreview(well, item);
        if (locked)
        {
            // Locked (an achievement unlocks it): the art goes dark, a padlock sits in front of it.
            foreach (Image image in well.GetComponentsInChildren<Image>())
            {
                image.color = LockedTint;
            }

            Sprite padlock = HudArt.Default != null ? HudArt.Default.Find("Trophy_Lock") : null;
            if (padlock != null)
            {
                Picture(well, padlock, ArtScale, Vector2.zero);
            }
        }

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

            case ShopCategory.Club:
                Picture(well, HudArt.Default != null ? HudArt.Default.Find("Club_" + item.Art) : null, s, Vector2.zero);
                return null;

            case ShopCategory.Run:
                Picture(well, item.Icon, s, Vector2.zero);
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

    public static Sprite EquippedBallSprite()
    {
        ShopItem skin = ShopCatalog.EquippedItem(ShopCategory.Ball);
        return ShopArt.Get($"Skin_{(skin != null ? skin.Art : "Classic")}_X0");
    }

    // ------------------------------------------------------------------ state

    private void Refresh()
    {
        int gold = stock.Gold;
        goldText.text = stock.GoldLine(gold);

        for (int i = 0; i < slots.Count; i++)
        {
            ShopItem item = items[i];
            ShopSlot slot = slots[i];
            slot.Selected = i == selected;

            string status = stock.Status(item, gold, out Color colour, out bool price);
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

            if (slot.Pips != null && !stock.IsLocked(item))
            {
                int level = stock.Level(item);
                for (int p = 0; p < slot.Pips.Length; p++)
                {
                    bool owned = p < level;
                    slot.Pips[p].sprite = owned ? style.pipFull : style.pipEmpty;
                    slot.Pips[p].color = owned ? item.Accent : Color.white;
                }
            }
        }

        RefreshDetails(gold);
        RefreshRefund();
    }

    private void RefreshRefund()
    {
        if (refundRect == null)
        {
            return;
        }

        IRefundStock refunds = (IRefundStock)stock;
        bool shown = refunds.CanRefund(categoryIndex);
        refundRect.gameObject.SetActive(shown);
        if (!shown)
        {
            return;
        }

        int value = refunds.RefundValue;
        bool confirming = value > 0 && Time.unscaledTime < refundConfirmUntil;
        refundText.text = value <= 0 ? "REFUND ALL" : confirming ? $"CONFIRM  +{value}" : $"REFUND ALL  +{value}";
        refundImage.color = confirming ? ChoiceScreen.Bad : ButtonOff;
        refundText.color = value > 0 ? Color.white : Muted;
    }

    /// <summary>Refund All: the first click asks, a second within ConfirmSeconds gives the gold back.</summary>
    private void DoRefund()
    {
        ClearUiSelection();
        IRefundStock refunds = stock as IRefundStock;
        if (leaving || busy || refunds == null || refunds.RefundValue <= 0)
        {
            return;
        }

        if (Time.unscaledTime >= refundConfirmUntil)
        {
            refundConfirmUntil = Time.unscaledTime + ConfirmSeconds;
            RefreshRefund();
            return;
        }

        refundConfirmUntil = -1f;
        refunds.RefundAll();
        goldPunch = 0f;
        foreach (ShopSlot slot in slots)
        {
            slot.Pop();
        }

        Refresh();
    }

    private void RefreshDetails(int gold)
    {
        if (items.Count == 0)
        {
            return;
        }

        ShopItem item = items[selected];
        detailName.color = item.Accent;
        detailName.text = stock.DetailTitle(item);
        detailBody.text = stock.DetailBody(item);
        actionText.text = stock.ActionLabel(item, gold, out bool enabled);

        actionImage.color = enabled ? ButtonOn : ButtonOff;
        actionText.color = enabled ? Color.white : Muted;
    }

    private void OnSlotClicked(int index)
    {
        ClearUiSelection();
        if (leaving || busy || index < 0 || index >= items.Count)
        {
            return;
        }

        if (index == selected && stock.ClickActs(items[index]))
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

    /// <summary>Up or down a row on a grid shelf, wrapping top to bottom; same column where it exists.</summary>
    private void SelectRow(int step)
    {
        int rows = Mathf.CeilToInt(items.Count / (float)columns);
        int column = selected % columns;
        int row = (selected / columns + step + rows) % rows;
        Select(Mathf.Min(row * columns + column, items.Count - 1));
    }

    /// <summary>The button: equip what you own, otherwise buy (or upgrade) if the gold is there.</summary>
    private void DoAction()
    {
        ClearUiSelection();
        if (leaving || busy || items.Count == 0)
        {
            return;
        }

        ShopItem item = items[selected];
        ShopResult result = stock.Act(item, out IEnumerator followUp);
        switch (result)
        {
            case ShopResult.Done:
                slots[selected].Pop();
                break;
            case ShopResult.Bought:
                slots[selected].Pop();
                goldPunch = 0f;
                break;
            default:
                actionShake = 0f; // not enough gold, or nothing to do
                break;
        }

        Refresh();
        if (followUp != null)
        {
            StartCoroutine(RunFollowUp(followUp));
        }
    }

    /// <summary>A purchase that deals cards: hide the shop while they're up, then come back.</summary>
    private IEnumerator RunFollowUp(IEnumerator followUp)
    {
        busy = true;
        group.alpha = 0f;
        group.blocksRaycasts = false;
        yield return followUp;
        if (this == null)
        {
            yield break;
        }

        group.blocksRaycasts = true;
        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / 0.2f;
            yield return null;
        }

        group.alpha = 1f;
        busy = false;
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
        if (refundConfirmUntil > 0f && Time.unscaledTime >= refundConfirmUntil)
        {
            refundConfirmUntil = -1f; // the confirm timed out
            RefreshRefund();
        }

        if (leaving || busy)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            leaving = true;
            return;
        }

        for (int i = 0; i < stock.Shelves.Count && stock.Shelves.Count > 1; i++)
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
        if (columns < items.Count)
        {
            if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) SelectRow(-1);
            if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) SelectRow(1);
        }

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
    public static Image Picture(RectTransform parent, Sprite sprite, float scale, Vector2 offset)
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
