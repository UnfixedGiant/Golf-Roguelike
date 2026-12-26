using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The Caddie Shack's stock for one visit: a relic the run doesn't own, and 4 things rolled from heals, reroll
/// and banish charges, and hands of blessings or favors, paid with this run's gold (spent gold is
/// not banked at the end of the run). Prices rise 20% with each visit, and Frequent Shopper takes 10% off per level. Everything sells once.
/// Shown by ShopScreen; RunRewards opens it after every sixth hole, and
/// when a side room's reward is the shack.
/// </summary>
public class CaddieShackStock : IShopStock
{
    public const int ItemsPerVisit = 4;
    public const float PriceRisePerVisit = 0.2f;
    public const float HealAmount = 30f;

    private enum Kind { Heal, FullHeal, Reroll, Banish, BlessingHand, FavorHand, Relic }

    private class Entry
    {
        public Kind Kind;
        public Relic Relic;
        public bool Sold;
    }

    private static readonly IList<string> OneShelf = new[] { "CADDIE SHACK" };

    private readonly RunRewards rewards;
    private readonly HealthController health;
    private readonly bool midHole;
    private readonly List<ShopItem> items = new List<ShopItem>();
    private readonly Dictionary<ShopItem, Entry> entries = new Dictionary<ShopItem, Entry>();

    public CaddieShackStock(RunRewards rewards, HealthController health, int visit, bool midHole)
    {
        this.rewards = rewards;
        this.health = health;
        this.midHole = midHole;

        List<Kind> kinds = new List<Kind>((Kind[])System.Enum.GetValues(typeof(Kind)));
        float rise = Mathf.Pow(1f + PriceRisePerVisit, Mathf.Max(0, visit)) * MetaUpgrades.ShackPrices;
        kinds.Remove(Kind.Relic); // always stocked, on top of the rolled ones
        foreach (Relic relic in Relics.Offer(1))
        {
            Stock(new Entry { Kind = Kind.Relic, Relic = relic }, rise);
        }

        for (int i = 0; i < ItemsPerVisit && kinds.Count > 0; i++)
        {
            Kind kind = kinds[Random.Range(0, kinds.Count)];
            kinds.Remove(kind);
            Stock(new Entry { Kind = kind }, rise);
        }
    }

    private void Stock(Entry entry, float rise)
    {
        ShopItem item = Describe(entry, Mathf.RoundToInt(BasePrice(entry) * rise));
        items.Add(item);
        entries[item] = entry;
    }

    private static int BasePrice(Entry entry)
    {
        switch (entry.Kind)
        {
            case Kind.Heal: return 15;
            case Kind.FullHeal: return 35;
            case Kind.Reroll: return 12;
            case Kind.Banish: return 18;
            case Kind.BlessingHand: return 45;
            case Kind.Relic:
                CardRarity rarity = Relics.RarityOf(entry.Relic);
                return rarity == CardRarity.Common ? 60 : rarity == CardRarity.Rare ? 90 : 130;
            default: return 30;
        }
    }

    private static ShopItem Describe(Entry entry, int price)
    {
        HudArt art = HudArt.Default;
        Sprite Find(string name) => art.Find(name);
        ShopItem item = new ShopItem { Category = ShopCategory.Run, Prices = new[] { price } };
        switch (entry.Kind)
        {
            case Kind.Heal:
                item.Name = "First Aid"; item.Icon = Find("Reward_Heal"); item.Accent = ChoiceScreen.Bad;
                item.Description = $"Restore {HealAmount:0} HP";
                break;
            case Kind.FullHeal:
                item.Name = "Full Rest"; item.Icon = Find("Reward_FullHeal"); item.Accent = ChoiceScreen.Good;
                item.Description = "Restore all of your HP";
                break;
            case Kind.Reroll:
                item.Name = "Reroll"; item.Icon = Find("Act_Reroll"); item.Accent = ChoiceScreen.Sky;
                item.Description = "+1 reroll charge: deal a new hand on a choice screen";
                break;
            case Kind.Banish:
                item.Name = "Banish"; item.Icon = Find("Act_Banish"); item.Accent = ChoiceScreen.Bad;
                item.Description = "+1 banish charge: take a new card out of the pool for the run";
                break;
            case Kind.BlessingHand:
                item.Name = "Blessing"; item.Icon = Find("Reward_Blessing"); item.Accent = ChoiceScreen.Magenta;
                item.Description = "Choose a blessing, as on a level-up";
                break;
            case Kind.Relic:
                item.Name = Relics.Name(entry.Relic); item.Icon = Relics.Icon(entry.Relic); item.Accent = ChoiceScreen.Gold;
                item.Description = Relics.Description(entry.Relic);
                break;
            default:
                item.Name = "Favor"; item.Icon = Find("Reward_Favor"); item.Accent = ChoiceScreen.Sky;
                item.Description = "Choose a favor, as after a hole";
                break;
        }

        item.Id = "shack." + entry.Kind;
        return item;
    }

    public string Title => "CADDIE SHACK";
    public int Gold => RunState.Gold;
    public string GoldLine(int gold) => $"RUN GOLD  {gold}   <size=70%><color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Ice)}>SPENT GOLD ISN'T BANKED</color></size>";
    public IList<string> Shelves => OneShelf;
    public List<ShopItem> Items(int shelf) => items;
    public bool IsEquipped(ShopItem item) => false;
    public int Level(ShopItem item) => 0;
    public bool ClickActs(ShopItem item) => false;
    public string DetailTitle(ShopItem item) => item.Name.ToUpperInvariant();
    public string DetailBody(ShopItem item) => item.Description;
    public bool IsLocked(ShopItem item) => false;

    private bool Sold(ShopItem item) => entries.TryGetValue(item, out Entry entry) && entry.Sold;

    /// <summary>Why it can't be bought right now (null: it can).</summary>
    private string Blocked(ShopItem item)
    {
        Entry entry = entries[item];
        bool full = health != null && health.CurrentHealth >= health.MaximumHealth;
        if ((entry.Kind == Kind.Heal || entry.Kind == Kind.FullHeal) && full)
        {
            return "FULL HP";
        }

        return null;
    }

    public string Status(ShopItem item, int gold, out Color colour, out bool price)
    {
        if (Sold(item))
        {
            colour = ChoiceScreen.Ice;
            price = false;
            return "SOLD";
        }

        price = true;
        colour = item.Prices[0] <= gold ? ChoiceScreen.Gold : ChoiceScreen.Bad;
        return item.Prices[0].ToString();
    }

    public string ActionLabel(ShopItem item, int gold, out bool enabled)
    {
        enabled = false;
        if (Sold(item))
        {
            return "SOLD";
        }

        string blocked = Blocked(item);
        if (blocked != null)
        {
            return blocked;
        }

        int cost = item.Prices[0];
        enabled = cost <= gold;
        return enabled ? $"BUY  {cost}" : $"NEED {cost - gold} MORE";
    }

    public ShopResult Act(ShopItem item, out IEnumerator followUp)
    {
        followUp = null;
        if (Sold(item) || Blocked(item) != null || !RunState.SpendGold(item.Prices[0]))
        {
            return ShopResult.Refused;
        }

        Entry entry = entries[item];
        entry.Sold = true;
        switch (entry.Kind)
        {
            case Kind.Heal:
                health.AddHealth(HealAmount);
                break;
            case Kind.FullHeal:
                health.AddHealth(health.MaximumHealth);
                break;
            case Kind.Reroll:
                RunState.AddRerolls(1);
                break;
            case Kind.Banish:
                RunState.AddBanishes(1);
                break;
            case Kind.BlessingHand:
                followUp = Paused(rewards.BlessingHand("BLESSING", "FROM THE CADDIE SHACK"));
                break;
            case Kind.Relic:
                RelicEffects.Active.Gain(entry.Relic);
                break;
            default:
                followUp = Paused(rewards.FavorHand("FROM THE CADDIE SHACK"));
                break;
        }

        return ShopResult.Bought;
    }

    /// <summary>The cards un-pause the game when they close: inside a hole, pause it again for the shop.</summary>
    private IEnumerator Paused(IEnumerator hand)
    {
        yield return hand;
        if (midHole)
        {
            Time.timeScale = 0f;
        }
    }
}
