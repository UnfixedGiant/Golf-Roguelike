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
/// - Odds: Common 80%, Rare 15%, Epic 5%. Each point of Luck (RunState.Luck: the Lucky Tee favor,
///   later the upgrade board) moves 6% to Rare and 4% to Epic, out of Common.
/// - Blessings: every card is one level. A Rare card also gives that blessing +25% damage and an Epic
///   +50%, for the rest of the run (RunState.BlessingBonus); bonuses from several cards add up.
///   (Before 2026-12-20, Rare and Epic cards gave +2 and +3 levels instead.)
/// - Favors: a Rare card is 1.5x the effect and an Epic 2x, but still one stack.
/// - Chests roll one tier higher (Rare at least).
/// </summary>
public static class Rarity
{
    public const float BaseRare = 0.15f;
    public const float BaseEpic = 0.05f;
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

    public const float RareBlessingBonus = 0.25f;
    public const float EpicBlessingBonus = 0.5f;

    /// <summary>Extra damage a blessing card of this tier adds to its blessing: 0, +25% or +50%.</summary>
    public static float BlessingBonus(CardRarity rarity)
    {
        switch (rarity)
        {
            case CardRarity.Rare: return RareBlessingBonus;
            case CardRarity.Epic: return EpicBlessingBonus;
            default: return 0f;
        }
    }

    /// <summary>
    /// The bonus line on a Rare or Epic blessing card, e.g. "+25% damage" (null for Common).
    /// <paramref name="noun"/> is what the blessing's bonus raises (AbilityDefinition.BonusNoun).
    /// </summary>
    public static string BlessingBonusText(CardRarity rarity, string noun = "damage")
    {
        float bonus = BlessingBonus(rarity);
        return bonus > 0f ? $"+{bonus * 100f:0}% {noun}" : null;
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
