using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What pressing a shop's button did.</summary>
public enum ShopResult
{
    /// <summary>Nothing (not enough gold, already owned...): the button shakes.</summary>
    Refused,
    /// <summary>Equipped something: the slot pops.</summary>
    Done,
    /// <summary>Paid: the slot pops and the gold line punches.</summary>
    Bought,
}

/// <summary>
/// What a ShopScreen sells and how: the clubhouse pro shop (ProShopStock, banked gold) or the
/// mid-run Caddie Shack (CaddieShackStock, this run's gold). The screen draws shelves of
/// ShopItems and asks the stock for every label and price.
/// </summary>
public interface IShopStock
{
    string Title { get; }
    int Gold { get; }
    string GoldLine(int gold);
    /// <summary>Tab labels; with one shelf the tabs are left out.</summary>
    IList<string> Shelves { get; }
    List<ShopItem> Items(int shelf);
    /// <summary>Worn right now (a shelf opens on it).</summary>
    bool IsEquipped(ShopItem item);
    /// <summary>Level pips filled (upgrades).</summary>
    int Level(ShopItem item);
    /// <summary>The line under the slot: a price (with the coin) or a word like OWNED or SOLD.</summary>
    string Status(ShopItem item, int gold, out Color colour, out bool price);
    string DetailTitle(ShopItem item);
    /// <summary>The details panel's text (the item's description, plus how to unlock it while it's locked).</summary>
    string DetailBody(ShopItem item);
    /// <summary>Not for sale until an achievement unlocks it: the slot is drawn dark with a padlock.</summary>
    bool IsLocked(ShopItem item);
    string ActionLabel(ShopItem item, int gold, out bool enabled);
    /// <summary>Clicking the selected slot again presses the button (equipping what you own).</summary>
    bool ClickActs(ShopItem item);
    /// <summary>Press the button. <paramref name="followUp"/>, if set, runs with the shop hidden (a hand of cards).</summary>
    ShopResult Act(ShopItem item, out IEnumerator followUp);
}

/// <summary>A stock with a Refund All button on some shelves (the pro shop's upgrade board).</summary>
public interface IRefundStock
{
    bool CanRefund(int shelf);
    /// <summary>Gold a refund would give back now (0: nothing to refund).</summary>
    int RefundValue { get; }
    /// <summary>Refund everything; returns the gold given back.</summary>
    int RefundAll();
}

/// <summary>The clubhouse pro shop: cosmetics and permanent upgrades, paid with banked gold (ShopCatalog).</summary>
public class ProShopStock : IShopStock, IRefundStock
{
    private readonly List<string> shelves = new List<string>();

    public ProShopStock()
    {
        foreach (ShopCategory category in ShopCatalog.Categories)
        {
            shelves.Add(ShopCatalog.Label(category));
        }
    }

    public string Title => "PRO SHOP";
    public int Gold => SaveData.Gold;
    public string GoldLine(int gold) => $"BANKED GOLD  {gold}";
    public IList<string> Shelves => shelves;
    public List<ShopItem> Items(int shelf) => ShopCatalog.InCategory(ShopCatalog.Categories[shelf]);
    public bool IsEquipped(ShopItem item) => ShopCatalog.IsEquipped(item);
    public int Level(ShopItem item) => ShopCatalog.Level(item);
    public bool ClickActs(ShopItem item) => !item.IsUpgrade && ShopCatalog.IsOwned(item);
    public bool IsLocked(ShopItem item) => Achievements.IsLocked(item);
    public bool CanRefund(int shelf) => ShopCatalog.Categories[shelf] == ShopCategory.Upgrade;
    public int RefundValue => ShopCatalog.RefundValue();
    public int RefundAll() => ShopCatalog.RefundAll();

    public string Status(ShopItem item, int gold, out Color colour, out bool price)
    {
        price = false;
        if (Achievements.IsLocked(item))
        {
            colour = ChoiceScreen.Muted;
            return "LOCKED";
        }

        if (ShopCatalog.IsEquipped(item))
        {
            colour = ChoiceScreen.Good;
            return "EQUIPPED";
        }

        if (ShopCatalog.IsMaxed(item))
        {
            colour = item.IsUpgrade ? ChoiceScreen.Good : ChoiceScreen.Ice;
            return item.IsUpgrade ? "MAXED" : "OWNED";
        }

        int cost = ShopCatalog.NextPrice(item);
        colour = cost <= gold ? ChoiceScreen.Gold : ChoiceScreen.Bad;
        price = true;
        return cost.ToString();
    }

    public string DetailTitle(ShopItem item)
    {
        if (Achievements.IsLocked(item))
        {
            return $"{item.Name.ToUpperInvariant()}  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Steel)}>LOCKED</color>";
        }

        return item.IsUpgrade
            ? $"{item.Name.ToUpperInvariant()}  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Steel)}>LV {ShopCatalog.Level(item)}/{item.MaxLevel}</color>"
            : item.Name.ToUpperInvariant();
    }

    public string DetailBody(ShopItem item)
    {
        Achievement by = Achievements.IsLocked(item) ? Achievements.LockedBy(UnlockKind.ShopItem, item.Id) : null;
        if (by == null)
        {
            return item.Description;
        }

        return $"{item.Description}\n<color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Gold)}>TO UNLOCK: {by.Hint.ToUpperInvariant()}</color>";
    }

    public string ActionLabel(ShopItem item, int gold, out bool enabled)
    {
        if (Achievements.IsLocked(item))
        {
            enabled = false;
            return "LOCKED";
        }

        if (ShopCatalog.IsEquipped(item))
        {
            enabled = false;
            return "EQUIPPED";
        }

        if (!item.IsUpgrade && ShopCatalog.IsOwned(item))
        {
            enabled = true;
            return "EQUIP";
        }

        if (ShopCatalog.IsMaxed(item))
        {
            enabled = false;
            return "MAXED";
        }

        int cost = ShopCatalog.NextPrice(item);
        enabled = cost <= gold;
        string verb = item.IsUpgrade && ShopCatalog.Level(item) > 0 ? "UPGRADE" : "BUY";
        return enabled ? $"{verb}  {cost}" : $"NEED {cost - gold} MORE";
    }

    public ShopResult Act(ShopItem item, out IEnumerator followUp)
    {
        followUp = null;
        if (Achievements.IsLocked(item) || ShopCatalog.IsEquipped(item) || (item.IsUpgrade && ShopCatalog.IsMaxed(item)))
        {
            return ShopResult.Refused;
        }

        if (!item.IsUpgrade && ShopCatalog.IsOwned(item))
        {
            ShopCatalog.Equip(item);
            return ShopResult.Done;
        }

        return ShopCatalog.TryBuy(item) ? ShopResult.Bought : ShopResult.Refused;
    }
}
