using UnityEngine;

/// <summary>What the caddie bag can hold (one at a time; a new one swaps out the old).</summary>
public enum BagItem
{
    None,
    Mulligan,
    MagnetPutt,
    TeeBomb,
    SlowMoSwing,
    RakeWall,
}

/// <summary>
/// The caddie bag's items: names, card text, icons, how many kills fill them, and their Caddie
/// Shack price. The effects themselves are in CaddieBag.
/// </summary>
public static class BagItems
{
    public static readonly BagItem[] All =
    {
        BagItem.Mulligan, BagItem.MagnetPutt, BagItem.TeeBomb, BagItem.SlowMoSwing, BagItem.RakeWall,
    };

    /// <summary>Kills needed to fill the item (it's used up on use and fills again).</summary>
    public static int Charges(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return 6;
            case BagItem.MagnetPutt: return 4;
            case BagItem.TeeBomb: return 3;
            case BagItem.SlowMoSwing: return 4;
            case BagItem.RakeWall: return 3;
            default: return 0;
        }
    }

    /// <summary>Charge a newly picked-up item starts with: empty, or full with the Full Bag upgrade.</summary>
    public static int StartCharge(BagItem item) => MetaUpgrades.HasFullBag ? Charges(item) : 0;

    public static string Name(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return "Mulligan";
            case BagItem.MagnetPutt: return "Magnet Putt";
            case BagItem.TeeBomb: return "Tee Bomb";
            case BagItem.SlowMoSwing: return "Slow-mo Swing";
            case BagItem.RakeWall: return "Rake Wall";
            default: return "Empty";
        }
    }

    /// <summary>Card text: fits 3 lines of about 17 characters.</summary>
    public static string Description(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return "Back to your last shot, stroke refunded";
            case BagItem.MagnetPutt: return "The cup pulls the ball in (6 tiles)";
            case BagItem.TeeBomb: return "Drop a bomb: 30 damage around it";
            case BagItem.SlowMoSwing: return "Time slows to 30% for 3 sec";
            case BagItem.RakeWall: return "A rake wall ahead of the ball for 4 sec";
            default: return "";
        }
    }

    public static string Icon(BagItem item) => "Bag_" + (item == BagItem.SlowMoSwing ? "SlowMo" : item.ToString());

    public static Sprite IconSprite(BagItem item)
    {
        HudArt art = HudArt.Default;
        return art != null && item != BagItem.None ? art.Find(Icon(item)) : null;
    }

    public static Color Accent(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return ChoiceScreen.Good;
            case BagItem.MagnetPutt: return ChoiceScreen.Bad;
            case BagItem.TeeBomb: return ChoiceScreen.Orange;
            case BagItem.SlowMoSwing: return ChoiceScreen.Cream;
            case BagItem.RakeWall: return ChoiceScreen.Steel;
            default: return ChoiceScreen.Ice;
        }
    }

    /// <summary>Base Caddie Shack price (before the per-visit rise).</summary>
    public static int Price(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return 25;
            case BagItem.TeeBomb: return 20;
            case BagItem.SlowMoSwing: return 20;
            default: return 15;
        }
    }

    /// <summary>
    /// A random unlocked item (Achievements) that isn't <paramref name="not"/> (the one already in the
    /// bag), unless that's the only one unlocked.
    /// </summary>
    public static BagItem Random(BagItem not = BagItem.None)
    {
        System.Collections.Generic.List<BagItem> pool = new System.Collections.Generic.List<BagItem>();
        foreach (BagItem item in All)
        {
            if (item != not && Achievements.IsUnlocked(item))
            {
                pool.Add(item);
            }
        }

        if (pool.Count == 0)
        {
            return not != BagItem.None ? not : All[0];
        }

        return pool[UnityEngine.Random.Range(0, pool.Count)];
    }

    /// <summary>A choice card for taking the item (chests).</summary>
    public static ChoiceScreen.Card Card(BagItem item)
    {
        string footer = $"{Charges(item)} KILLS TO FILL";
        return new ChoiceScreen.Card(Name(item), Description(item), footer, Accent(item))
        {
            Icon = IconSprite(item),
            Tag = RunState.Bag != BagItem.None ? "SWAPS " + Name(RunState.Bag).ToUpperInvariant() : "CADDIE BAG ITEM",
            Fixed = true,
        };
    }
}
