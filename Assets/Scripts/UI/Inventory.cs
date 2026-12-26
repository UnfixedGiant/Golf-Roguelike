using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What the player owns, on Tab (Tab again, or Esc, closes it): the club on the left, the caddie item over the ball,
/// the blessings with their levels on the right (the legendary in its own slot under them) and the relics along the bottom. Hovering a slot describes it.
/// In the clubhouse, clicking the club or the caddie item swaps it for the next one owned; a run keeps what it
/// started with. Drawn on the shared ChoiceScreen's panel, which pauses the game and keeps other menus away.
/// </summary>
public class Inventory : MonoBehaviour
{
    // Body layout in screen px (1920x1080 reference), from the body's top-left corner.
    private const float PanelWidth = 1096f;
    private const float BodyWidth = 1000f;
    private const float BodyHeight = 640f;
    private const float FrameSize = 96f;  // 16 art px at 6 screen px each
    private const float IconInset = 24f;  // a 12 px icon in the 16 px frame
    private const float BallScale = 10f;  // screen px per art px
    private const float RelicStep = 55f;
    private const int RelicsPerRow = 18;  // two rows hold every relic
    private const float TipWidth = 460f;

    private static readonly Color TipBack = new Color32(0x32, 0x25, 0x33, 0xff);

    private Ball ball;
    private BallAbilities abilities;
    private RectTransform body;
    private RectTransform tip;
    private TextMeshProUGUI tipText;
    private Outline tipEdge;

    public static void Create(Ball ball)
    {
        Inventory inventory = new GameObject("Inventory").AddComponent<Inventory>();
        inventory.ball = ball;
        inventory.abilities = ball.GetComponent<BallAbilities>();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab) && PauseMenu.CanOpenMenu)
        {
            StartCoroutine(Show());
        }
    }

    public IEnumerator Show()
    {
        ChoiceScreen screen = ChoiceScreen.Shared;
        yield return screen.ShowPanel("INVENTORY", "", PanelWidth, Build, "CLOSE", true, closeKey: KeyCode.Tab);
        yield return screen.Hide();
    }

    // ------------------------------------------------------------------ building

    private float Build(RectTransform parent, float width)
    {
        body = parent;
        BuildClub();
        BuildCaddieItem();
        BuildBall();
        BuildBlessings();
        BuildRelics();
        BuildTip(); // last: drawn over the slots
        return BodyHeight;
    }

    private void BuildClub()
    {
        Club[] owned = Array.FindAll(Clubs.All, club => ShopCatalog.IsOwned(Clubs.Item(club)));
        ChoiceScreen.Card? upgrade = RunState.ClubUpgrade.HasValue ? ClubUpgrades.Card(RunState.ClubUpgrade.Value, ball.Club) : (ChoiceScreen.Card?)null;
        string upgradeText = upgrade.HasValue
            ? $"\n<color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>{upgrade.Value.Title}: {upgrade.Value.Body}</color>"
            : "";
        Label("CLUB", 130f, 16f, 260f, 30f, ChoiceScreen.Muted);
        Gear(new Vector2(130f, 136f), 192f, 260f,
             () => new ChoiceScreen.Card(Clubs.Name(ball.Club), Clubs.Description(ball.Club) + upgradeText, null, Clubs.Accent(ball.Club))
             {
                 Icon = Clubs.Icon(ball.Club),
                 Tag = "CLUB",
             },
             () =>
             {
                 Clubs.Equipped = Next(owned, Clubs.Equipped);
                 ball.Club = Clubs.Equipped;
             });

        if (upgrade.HasValue)
        {
            Slot(new Vector2(212f, 214f), 72f, upgrade.Value.Icon, ChoiceScreen.Gold, () => upgrade.Value); // on the club's corner
        }

        if (!GameSession.InRun)
        {
            Label(owned.Length > 1 ? "CLICK TO SWAP" : "MORE IN THE PRO SHOP", 130f, 292f, 260f, 24f, ChoiceScreen.Muted);
        }
    }

    private void BuildCaddieItem()
    {
        Label("ABILITY", 500f, 16f, 400f, 30f, ChoiceScreen.Muted);
        Gear(new Vector2(500f, 88f), FrameSize, 400f,
             () => new ChoiceScreen.Card(SpaceItems.Name(ball.SpaceItem), SpaceItems.Description(ball.SpaceItem), null,
                                         SpaceItems.Accent(ball.SpaceItem))
             {
                 Icon = SpaceItems.Icon(ball.SpaceItem),
                 Tag = $"ABILITY  [{ball.SpaceKey.ToString().ToUpperInvariant()}]   EVERY {ball.SpaceCooldown:0.#} SEC",
             },
             () =>
             {
                 SpaceItems.Equipped = Next(SpaceItems.Owned, SpaceItems.Equipped);
                 ball.SpaceItem = SpaceItems.Equipped;
             });

        if (!GameSession.InRun)
        {
            Label("CLICK TO SWAP", 500f, 186f, 400f, 24f, ChoiceScreen.Muted);
        }
    }

    private void BuildBall()
    {
        RectTransform box = Box(500f, 324f, 240f, 240f);
        string hatArt = ShopCatalog.EquippedItem(ShopCategory.Hat)?.Art;
        Sprite hat = string.IsNullOrEmpty(hatArt) ? null : ShopArt.Get("Hat_" + hatArt);

        // The hat's offset from the ball is the pro shop preview's.
        ShopScreen.Picture(box, ShopScreen.EquippedBallSprite(), BallScale, new Vector2(0f, hat != null ? -4f * BallScale : 0f));
        if (hat != null)
        {
            ShopScreen.Picture(box, hat, BallScale, new Vector2(0f, -2f * BallScale));
        }
    }

    private void BuildBlessings()
    {
        IReadOnlyList<AbilityDefinition> owned = abilities.Owned;
        Label($"BLESSINGS  {owned.Count}/{BallAbilities.MaxBlessings}", 870f, 16f, 260f, 30f, ChoiceScreen.Muted);
        Label($"ELEMENTS  {abilities.ElementCount}/{BallAbilities.MaxElements}", 870f, 44f, 260f, 24f, ChoiceScreen.Muted);
        for (int i = 0; i < BallAbilities.MaxBlessings; i++)
        {
            Vector2 centre = new Vector2(830f, 94f + i * 70f);
            if (i >= owned.Count)
            {
                Slot(centre, 64f, null, ChoiceScreen.Steel, null);
                continue;
            }

            ChoiceScreen.Card card = BlessingCard(owned[i]);
            Slot(centre, 64f, card.Icon, card.Accent, () => card);
            Label(card.Footer, centre.x + 95f, centre.y, 90f, 34f, card.Evolved ? ChoiceScreen.Gold : Color.white);
        }

        Vector2 below = new Vector2(830f, 446f);
        AbilityDefinition legendary = GameSession.InRun ? RunState.Legendary : null;
        if (legendary == null)
        {
            Slot(below, 64f, null, ChoiceScreen.Gold, null);
            return;
        }

        ChoiceScreen.Card legend = new ChoiceScreen.Card(legendary.DisplayName, legendary.Summary, null, ChoiceScreen.Gold)
        {
            Icon = legendary.IconAt(1),
            Tag = legendary.CardTag(),
        };
        Slot(below, 64f, legend.Icon, legend.Accent, () => legend);
        Label("LEGEND", below.x + 95f, below.y, 110f, 28f, ChoiceScreen.Gold);
    }

    private ChoiceScreen.Card BlessingCard(AbilityDefinition blessing)
    {
        int level = abilities.GetLevel(blessing);
        bool evolved = blessing.IsEvolved(level);
        string text = evolved ? blessing.EvolvedSummary : blessing.Summary;
        float bonus = RunState.BlessingBonus(blessing);
        if (bonus > 0f)
        {
            text += $"\n<color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>+{bonus * 100f:0}% {blessing.BonusNoun}</color>";
        }

        return new ChoiceScreen.Card(blessing.NameAt(level), text, evolved ? "EVO" : $"LV {level}",
                                     AbilityDefinition.ElementColor(blessing.Element))
        {
            Icon = blessing.IconAt(level),
            Tag = evolved ? blessing.EvolutionTag() : $"{blessing.CardTag()}   LEVEL {level}/{blessing.MaxLevel}",
            Evolved = evolved,
        };
    }

    private void BuildRelics()
    {
        // RunState keeps the last run's relics until the next one starts: the clubhouse shows the Locker's.
        Relic? locker = Relics.Locker;
        IReadOnlyList<Relic> relics = GameSession.InRun ? RunState.Relics : locker.HasValue ? new[] { locker.Value } : new Relic[0];
        int count = relics.Count;
        Label("RELICS", 500f, 474f, BodyWidth, 30f, ChoiceScreen.Muted);
        Box(500f, 562f, BodyWidth, 156f);
        if (count == 0)
        {
            Label("NONE YET", 500f, 562f, BodyWidth, 30f, ChoiceScreen.Muted);
        }

        float left = (BodyWidth - (RelicsPerRow - 1) * RelicStep) * 0.5f;
        for (int i = 0; i < count; i++)
        {
            ChoiceScreen.Card card = Relics.Card(relics[i]);
            Vector2 centre = new Vector2(left + i % RelicsPerRow * RelicStep, 528f + i / RelicsPerRow * 68f);
            Slot(centre, 52f, card.Icon, card.Accent, () => card);
        }
    }

    /// <summary>The club or the caddie item: a slot with its name under it, swapped with a click in the clubhouse.</summary>
    private void Gear(Vector2 centre, float size, float nameWidth, Func<ChoiceScreen.Card> read, Action swap)
    {
        ChoiceScreen.Card card = read();
        InventorySlot slot = Slot(centre, size, card.Icon, card.Accent, read);
        TextMeshProUGUI name = Label(card.Title.ToUpperInvariant(), centre.x, centre.y + size * 0.5f + 24f, nameWidth, 34f, card.Accent);
        if (GameSession.InRun)
        {
            return;
        }

        Image icon = slot.transform.Find("Icon").GetComponent<Image>();
        Image rim = slot.transform.Find("Rim").GetComponent<Image>();
        slot.Clicked = () =>
        {
            swap();
            ChoiceScreen.Card now = read();
            icon.sprite = now.Icon;
            rim.color = name.color = now.Accent;
            name.text = now.Title.ToUpperInvariant();
            slot.Entered(); // describe the new one
        };
    }

    private static T Next<T>(T[] all, T current) => all[(Array.IndexOf(all, current) + 1) % all.Length];

    /// <summary>A framed icon that shows <paramref name="describe"/> while hovered; null for an empty slot.</summary>
    private InventorySlot Slot(Vector2 centre, float size, Sprite icon, Color rim, Func<ChoiceScreen.Card> describe)
    {
        RectTransform rect = Box(centre.x, centre.y, FrameSize, FrameSize);
        rect.localScale = Vector3.one * (size / FrameSize);
        rect.Find("Rim").GetComponent<Image>().color = rim;
        if (describe == null)
        {
            rect.gameObject.AddComponent<CanvasGroup>().alpha = 0.35f;
            return null;
        }

        Image picture = ChoiceScreen.Layer(rect, "Icon", icon, Color.white);
        picture.rectTransform.sizeDelta = new Vector2(-IconInset, -IconInset);
        picture.enabled = icon != null;
        rect.Find("Base").GetComponent<Image>().raycastTarget = true;

        InventorySlot slot = rect.gameObject.AddComponent<InventorySlot>();
        slot.Entered = () => ShowTip(centre, size, describe());
        slot.Exited = () => tip.gameObject.SetActive(false);
        return slot;
    }

    // ------------------------------------------------------------------ description

    private void BuildTip()
    {
        tip = Place(UiKit.NewRect("Description", body), 0f, 0f, TipWidth, 0f);
        tip.gameObject.AddComponent<Image>().color = TipBack;
        tip.GetComponent<Image>().raycastTarget = false; // it may cover the slot it describes
        tipEdge = tip.gameObject.AddComponent<Outline>();
        tipEdge.effectDistance = new Vector2(4f, 4f);
        VerticalLayoutGroup column = tip.gameObject.AddComponent<VerticalLayoutGroup>();
        column.padding = new RectOffset(24, 24, 18, 18);
        column.childControlWidth = column.childControlHeight = true;
        tip.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        tipText = ChoiceScreen.Shared.Text(tip, 30f, ChoiceScreen.Ice, TextAlignmentOptions.Center, true);
        tipText.enableAutoSizing = false; // the box grows to fit the text instead
        tip.gameObject.SetActive(false);
    }

    /// <summary>Above the slot in the lower half of the panel, below it in the upper half, and never past the sides.</summary>
    private void ShowTip(Vector2 centre, float size, ChoiceScreen.Card card)
    {
        tipText.text = $"<size=40><color=#{ColorUtility.ToHtmlStringRGB(card.Accent)}>{card.Title}</color></size>\n" +
                       $"<size=24><color=#9badb7>{card.Tag}</color></size>\n{card.Body}";
        tipEdge.effectColor = card.Accent;

        bool above = centre.y > BodyHeight * 0.5f;
        tip.pivot = new Vector2(0.5f, above ? 0f : 1f);
        float gap = size * 0.5f + 12f;
        tip.anchoredPosition = new Vector2(Mathf.Clamp(centre.x, TipWidth * 0.5f, BodyWidth - TipWidth * 0.5f),
                                           -(centre.y + (above ? -gap : gap)));
        tip.gameObject.SetActive(true);
    }

    // ------------------------------------------------------------------ helpers

    private RectTransform Box(float x, float y, float width, float height)
    {
        HudArt art = HudArt.Default;
        RectTransform rect = Place(UiKit.NewRect("Slot", body), x, y, width, height);
        ChoiceScreen.SlicedLayer(rect, "Base", art.Find("Btn_Base"), Color.white);
        ChoiceScreen.SlicedLayer(rect, "Rim", art.Find("Btn_Rim"), ChoiceScreen.Steel);
        return rect;
    }

    private TextMeshProUGUI Label(string text, float x, float y, float width, float size, Color colour)
    {
        TextMeshProUGUI label = ChoiceScreen.Shared.Text(body, size, colour, TextAlignmentOptions.Center, false);
        Place(label.rectTransform, x, y, width, size + 6f);
        label.text = text;
        return label;
    }

    /// <summary>Centre a rect on (x, y), measured right and down from the body's top-left corner.</summary>
    private static RectTransform Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(x, -y);
        return rect;
    }
}
