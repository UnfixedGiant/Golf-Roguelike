using UnityEngine;

/// <summary>How strong a blessing or favor card is (Phase 7c). Stored nowhere: rolled per card as it's dealt.</summary>
public enum CardRarity
{
    Common,
    Rare,
    Epic,
}

/// <summary>
/// Card rarity rolls and what each tier is worth.
/// - Odds: Common 70%, Rare 22%, Epic 8%. Each point of Luck (RunState.Luck: the Lucky Tee favor,
///   later the upgrade board) moves 6% to Rare and 4% to Epic, out of Common.
/// - Blessings: a Rare card gives +2 levels and an Epic +3 (a new blessing starts at level 2 or 3).
///   The tier is lowered to what the blessing has room for, so a card never promises levels past the cap.
/// - Favors: a Rare card is 1.5x the effect and an Epic 2x, but still one stack.
/// - Chests roll one tier higher (Rare at least).
/// </summary>
public static class Rarity
{
    public const float BaseRare = 0.22f;
    public const float BaseEpic = 0.08f;
    public const float RarePerLuck = 0.06f;
    public const float EpicPerLuck = 0.04f;
    /// <summary>Common never drops below this share, however much Luck there is.</summary>
    public const float MinCommon = 0.2f;

    public static readonly Color RareColour = new Color32(0x63, 0x9b, 0xff, 0xff);
    public static readonly Color EpicColour = new Color32(0xd7, 0x7b, 0xba, 0xff);

    /// <summary>Chance of an Epic and of a Rare with <paramref name="luck"/>.</summary>
    public static void Odds(float luck, out float rare, out float epic)
    {
        luck = Mathf.Max(0f, luck);
        epic = BaseEpic + EpicPerLuck * luck;
        rare = BaseRare + RarePerLuck * luck;
        float over = epic + rare - (1f - MinCommon);
        if (over > 0f)
        {
            // Keep a floor of Commons: take the excess from Rare first.
            rare = Mathf.Max(0f, rare - over);
            epic = Mathf.Min(epic, 1f - MinCommon);
        }
    }

    /// <summary>Chance a card is Rare or better (shown on the Lucky Tee card).</summary>
    public static float RareOrBetter(float luck)
    {
        Odds(luck, out float rare, out float epic);
        return rare + epic;
    }

    /// <summary>Roll a tier with the run's Luck, <paramref name="boost"/> tiers higher (chests: 1).</summary>
    public static CardRarity Roll(int boost = 0)
    {
        Odds(RunState.Luck, out float rare, out float epic);
        float roll = Random.value;
        int tier = roll < epic ? 2 : roll < epic + rare ? 1 : 0;
        return (CardRarity)Mathf.Clamp(tier + boost, 0, 2);
    }

    /// <summary>Levels a blessing card of this tier adds: 1, 2 or 3.</summary>
    public static int BlessingLevels(CardRarity rarity) => 1 + (int)rarity;

    /// <summary>The tier that fits a blessing with only <paramref name="levelsLeft"/> levels to go.</summary>
    public static CardRarity FitBlessing(CardRarity rarity, int levelsLeft)
    {
        return (CardRarity)Mathf.Clamp(Mathf.Min((int)rarity, levelsLeft - 1), 0, 2);
    }

    /// <summary>A favor card's effect multiplier: 1, 1.5 or 2.</summary>
    public static float FavorMultiplier(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return 1.5f;
            case CardRarity.Epic: return 2f;
            default: return 1f;
        }
    }

    public static string Word(CardRarity rarity) => rarity.ToString().ToUpperInvariant();

    public static Color Colour(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return RareColour;
            case CardRarity.Epic: return EpicColour;
            default: return Color.white;
        }
    }
}
