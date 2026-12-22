using System.Collections.Generic;
using UnityEngine;

/// <summary>The pro shop's shelves. Balls, hats and trails are cosmetics; clubs change the shot; upgrades are permanent.</summary>
public enum ShopCategory
{
    Ball,
    Hat,
    Trail,
    /// <summary>Bought once, then equipped here or at the club rack (Clubs). Art is the Club name.</summary>
    Club,
    Upgrade,
    /// <summary>The Caddie Shack's run stock (heals, charges, hands): shown by its icon.</summary>
    Run,
}

/// <summary>One thing the pro shop sells. Cosmetics have one price; upgrades have one per level.</summary>
public class ShopItem
{
    /// <summary>Save id, e.g. "ball.gold". Never rename one that has shipped: saves store it.</summary>
    public string Id;
    public string Name;
    public ShopCategory Category;
    /// <summary>Art key: the skin, hat, trail or icon name in ShopArt (empty = the plain ball).</summary>
    public string Art;
    public string Description;
    public Color Accent;
    /// <summary>Cosmetics: one price (0 for the free default). Upgrades: the price of each level.</summary>
    public int[] Prices;
    /// <summary>The free look every player starts with (Classic ball, no hat, no trail).</summary>
    public bool IsDefault;
    /// <summary>Run stock: the icon shown in the slot (Art is a sprite name in ShopArt otherwise).</summary>
    public Sprite Icon;

    public bool IsUpgrade => Category == ShopCategory.Upgrade;
    public int MaxLevel => IsUpgrade ? Prices.Length : 1;
}

/// <summary>
/// Everything the clubhouse pro shop stocks, plus what the player owns and wears (from SaveData).
/// Upgrade effects live in MetaUpgrades; cosmetics are put on the ball by BallCosmetics.
/// </summary>
public static class ShopCatalog
{
    public static readonly ShopCategory[] Categories =
    {
        ShopCategory.Ball, ShopCategory.Hat, ShopCategory.Trail, ShopCategory.Club, ShopCategory.Upgrade,
    };

    public static readonly ShopItem[] All =
    {
        // Ball finishes: palette swaps of the ball's roll and sink frames (Skin_<Art>_X0..).
        Cosmetic("ball.classic", "Classic", ShopCategory.Ball, "Classic", 0, "The ball you came in with", ChoiceScreen.Ice, true),
        Cosmetic("ball.neon", "Neon", ShopCategory.Ball, "Neon", 300, "Bright enough to find in the rough", ChoiceScreen.Good),
        Cosmetic("ball.bubblegum", "Bubblegum", ShopCategory.Ball, "Bubblegum", 300, "Sweet, pink and still very hard", ChoiceScreen.Magenta),
        Cosmetic("ball.midnight", "Midnight", ShopCategory.Ball, "Midnight", 500, "For the late tee times", ChoiceScreen.Sky),
        Cosmetic("ball.crystal", "Crystal", ShopCategory.Ball, "Crystal", 600, "Polished to a shine", ChoiceScreen.Cyan),
        Cosmetic("ball.ember", "Ember", ShopCategory.Ball, "Ember", 800, "Still warm from the forge", ChoiceScreen.Orange),
        Cosmetic("ball.gold", "Gold", ShopCategory.Ball, "Gold", 1500, "Solid gold. Probably", ChoiceScreen.Gold),
        Cosmetic("ball.stopwatch", "Stopwatch", ShopCategory.Ball, "Stopwatch", 1000, "Tick tock, keep it moving", ChoiceScreen.Bad),

        // Hats: drawn on the ball, so they ride its squash and stretch (Hat_<Art>).
        Cosmetic("hat.none", "No Hat", ShopCategory.Hat, "", 0, "Let the dimples breathe", ChoiceScreen.Ice, true),
        Cosmetic("hat.cap", "Cap", ShopCategory.Hat, "Cap", 250, "Keeps the sun off", ChoiceScreen.Bad),
        Cosmetic("hat.beanie", "Beanie", ShopCategory.Hat, "Beanie", 350, "For the winter courses", ChoiceScreen.Sky),
        Cosmetic("hat.party", "Party Hat", ShopCategory.Hat, "Party", 400, "Every round is a celebration", ChoiceScreen.Magenta),
        Cosmetic("hat.tophat", "Top Hat", ShopCategory.Hat, "TopHat", 600, "Very distinguished", ChoiceScreen.Steel),
        Cosmetic("hat.crown", "Crown", ShopCategory.Hat, "Crown", 1500, "King of the course", ChoiceScreen.Gold),
        Cosmetic("hat.goose", "Goose", ShopCategory.Hat, "Goose", 1000, "It has forgiven you. Mostly", ChoiceScreen.Orange),

        // Trails: particles left behind a moving ball (Trail_<Art>_<variant>_<frame>).
        Cosmetic("trail.none", "No Trail", ShopCategory.Trail, "", 0, "Just the ball, thanks", ChoiceScreen.Ice, true),
        Cosmetic("trail.sparkle", "Sparkle", ShopCategory.Trail, "Sparkle", 400, "A little shine on every shot", ChoiceScreen.Gold),
        Cosmetic("trail.bubbles", "Bubbles", ShopCategory.Trail, "Bubbles", 500, "Pop pop pop", ChoiceScreen.Cyan),
        Cosmetic("trail.flame", "Flame", ShopCategory.Trail, "Flame", 700, "Hot off the tee", ChoiceScreen.Orange),
        Cosmetic("trail.confetti", "Confetti", ShopCategory.Trail, "Confetti", 900, "Celebrate every stroke", ChoiceScreen.Magenta),
        Cosmetic("trail.rainbow", "Rainbow", ShopCategory.Trail, "Rainbow", 1500, "Leave the whole spectrum behind", ChoiceScreen.Good),

        // Clubs: what the ball is hit with (names, text and tuning in Clubs).
        ClubItem(Club.Putter, 0),
        ClubItem(Club.Wedge, 500),
        ClubItem(Club.Iron, 750),
        ClubItem(Club.Driver, 1000),

        // The upgrade board: one level per purchase, applied to every run (MetaUpgrades). Laid out
        // as a grid of 6 per row (ShopScreen), so keep the order: stats first, then run extras.
        Upgrade(MetaUpgrades.Conditioning, "Conditioning", "Icon_Conditioning",
                $"+{MetaUpgrades.HealthPerLevel:0} max HP per level", ChoiceScreen.Bad, 400, 800, 1200),
        Upgrade(MetaUpgrades.RangePractice, "Range Practice", "Icon_RangePractice",
                $"+{MetaUpgrades.PowerPerLevel * 100f:0}% shot power per level", ChoiceScreen.Orange, 600, 1200),
        Upgrade(MetaUpgrades.ToughLove, "Tough Love", "Icon_ToughLove",
                $"+{MetaUpgrades.HoleHealPerLevel:0} HP healed per level each time you sink a hole", ChoiceScreen.Magenta, 300, 600, 900),
        Upgrade(MetaUpgrades.StudyHall, "Study Hall", "Icon_StudyHall",
                $"+{MetaUpgrades.ExperiencePerLevel * 100f:0}% experience per level", ChoiceScreen.Sky, 400, 800, 1200),
        Upgrade(MetaUpgrades.Luck, "Luck", "Icon_Luck",
                "More Rare and Epic cards (half a Lucky Tee per level)", ChoiceScreen.Good, 500, 1000, 1500),
        Upgrade(MetaUpgrades.StartingGold, "Starting Gold", "Icon_StartingGold",
                $"+{MetaUpgrades.GoldPerLevel} run gold per level, for the Caddie Shack", ChoiceScreen.Gold, 150, 300, 450),
        Upgrade(MetaUpgrades.Rerolls, "Rerolls", "Icon_Rerolls",
                "Start every run with 1 more reroll per level", ChoiceScreen.Cyan, 300, 600, 900),
        Upgrade(MetaUpgrades.Banish, "Banish", "Icon_Banish",
                "Start every run with 1 banish per level", ChoiceScreen.Bad, 500, 1000),
        Upgrade(MetaUpgrades.Caddie, "Caddie", "Icon_Caddie",
                "Choose from 4 favors after each hole, not 3", ChoiceScreen.Steel, 1500),
        Upgrade(MetaUpgrades.HeadStart, "Head Start", "Icon_HeadStart",
                "Start every run at level 2, with its blessing pick", ChoiceScreen.Cream, 1200),
        Upgrade(MetaUpgrades.Mulligan, "Mulligan", "Icon_Mulligan",
                $"Once a run, a knockout puts you back up with {MetaUpgrades.MulliganHealth * 100f:0}% HP", ChoiceScreen.Good, 2000),
    };

    private static ShopItem Cosmetic(string id, string name, ShopCategory category, string art, int price,
                                     string description, Color accent, bool isDefault = false)
    {
        return new ShopItem
        {
            Id = id, Name = name, Category = category, Art = art, Description = description,
            Accent = accent, Prices = new[] { price }, IsDefault = isDefault,
        };
    }

    private static ShopItem ClubItem(Club club, int price)
    {
        return Cosmetic(Clubs.ShopId(club), club.ToString(), ShopCategory.Club, club.ToString(), price,
                        Clubs.Description(club), Clubs.Accent(club), club == Club.Putter);
    }

    private static ShopItem Upgrade(string id, string name, string icon, string description, Color accent, params int[] prices)
    {
        return new ShopItem
        {
            Id = id, Name = name, Category = ShopCategory.Upgrade, Art = icon, Description = description,
            Accent = accent, Prices = prices,
        };
    }

    public static string Label(ShopCategory category)
    {
        switch (category)
        {
            case ShopCategory.Ball: return "BALLS";
            case ShopCategory.Hat: return "HATS";
            case ShopCategory.Trail: return "TRAILS";
            case ShopCategory.Club: return "CLUBS";
            default: return "UPGRADES";
        }
    }

    public static List<ShopItem> InCategory(ShopCategory category)
    {
        List<ShopItem> items = new List<ShopItem>();
        foreach (ShopItem item in All)
        {
            if (item.Category == category)
            {
                items.Add(item);
            }
        }

        return items;
    }

    public static ShopItem Find(string id)
    {
        foreach (ShopItem item in All)
        {
            if (item.Id == id)
            {
                return item;
            }
        }

        return null;
    }

    // ------------------------------------------------------------------ ownership

    public static bool IsOwned(ShopItem item)
    {
        return item.IsDefault || (item.IsUpgrade ? Level(item) > 0 : SaveData.Owns(item.Id));
    }

    public static int Level(ShopItem item)
    {
        return item.IsUpgrade ? Mathf.Min(SaveData.UpgradeLevel(item.Id), item.MaxLevel) : (IsOwned(item) ? 1 : 0);
    }

    /// <summary>Owned cosmetic, or an upgrade at its last level: nothing more to buy.</summary>
    public static bool IsMaxed(ShopItem item)
    {
        return item.IsUpgrade ? Level(item) >= item.MaxLevel : IsOwned(item);
    }

    /// <summary>What the next purchase costs (0 once maxed).</summary>
    public static int NextPrice(ShopItem item)
    {
        if (IsMaxed(item))
        {
            return 0;
        }

        return item.IsUpgrade ? item.Prices[Level(item)] : item.Prices[0];
    }

    /// <summary>The cosmetic worn in a slot: the saved one, or the default if it's missing or not owned.</summary>
    public static ShopItem EquippedItem(ShopCategory slot)
    {
        ShopItem item = Find(SaveData.Equipped(slot));
        if (item != null && item.Category == slot && IsOwned(item))
        {
            return item;
        }

        foreach (ShopItem candidate in All)
        {
            if (candidate.Category == slot && candidate.IsDefault)
            {
                return candidate;
            }
        }

        return null;
    }

    public static bool IsEquipped(ShopItem item)
    {
        return !item.IsUpgrade && EquippedItem(item.Category) == item;
    }

    public static bool TryBuy(ShopItem item)
    {
        if (IsMaxed(item))
        {
            return false;
        }

        if (!SaveData.TryPurchase(item.Id, NextPrice(item), item.IsUpgrade))
        {
            return false;
        }

        if (!item.IsUpgrade)
        {
            SaveData.Equip(item.Category, item.Id); // a new look goes straight on
        }

        return true;
    }

    /// <summary>Gold every upgrade level bought so far cost: what Refund All gives back.</summary>
    public static int RefundValue()
    {
        int total = 0;
        foreach (ShopItem item in All)
        {
            if (!item.IsUpgrade)
            {
                continue;
            }

            int level = Level(item);
            for (int i = 0; i < level; i++)
            {
                total += item.Prices[i];
            }
        }

        return total;
    }

    /// <summary>Refund All: every upgrade back to level 0 and its gold back in the bank. Returns the gold.</summary>
    public static int RefundAll()
    {
        int gold = RefundValue();
        if (gold <= 0)
        {
            return 0;
        }

        List<string> ids = new List<string>();
        foreach (ShopItem item in All)
        {
            if (item.IsUpgrade)
            {
                ids.Add(item.Id);
            }
        }

        SaveData.RefundUpgrades(ids, gold);
        return gold;
    }

    public static void Equip(ShopItem item)
    {
        if (!item.IsUpgrade && IsOwned(item))
        {
            SaveData.Equip(item.Category, item.IsDefault ? "" : item.Id);
        }
    }
}
