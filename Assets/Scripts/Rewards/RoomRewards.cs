using UnityEngine;

/// <summary>What clearing a side room pays (shown on signs by its doorways before you go in).</summary>
public enum RewardKind
{
    None,
    Gold,
    Heal,
    BlessingHand,
    FavorHand,
    Chest,
    CaddieShack,
}

/// <summary>
/// Doorway rewards (Hades-style): CourseGenerator rolls one for every optional side room with a
/// fight in it, signs by its doorways show the icon, and clearing the room leaves the reward on a
/// plate in its middle (RewardPickup). Holes after the 18th roll better ones. RunRewards grants them.
/// </summary>
public static class RoomRewards
{
    public const int GoldAmount = 20;
    public const float HealAmount = 30f;

    private static readonly RewardKind[] Kinds =
    {
        RewardKind.Gold, RewardKind.Heal, RewardKind.BlessingHand, RewardKind.FavorHand, RewardKind.Chest, RewardKind.CaddieShack,
    };

    // Weights per kind, in the order above.
    private static readonly int[] MainWeights = { 30, 22, 20, 16, 7, 5 };
    private static readonly int[] BonusWeights = { 15, 15, 25, 20, 15, 10 };

    /// <summary>Roll a reward. <paramref name="allowShack"/> is false once a hole already has one.</summary>
    public static RewardKind Roll(System.Random rng, bool bonusHole, bool allowShack)
    {
        int[] weights = bonusHole ? BonusWeights : MainWeights;
        int total = 0;
        for (int i = 0; i < Kinds.Length; i++)
        {
            total += Kinds[i] == RewardKind.CaddieShack && !allowShack ? 0 : weights[i];
        }

        int roll = rng.Next(total);
        for (int i = 0; i < Kinds.Length; i++)
        {
            int w = Kinds[i] == RewardKind.CaddieShack && !allowShack ? 0 : weights[i];
            if (roll < w)
            {
                return Kinds[i];
            }

            roll -= w;
        }

        return RewardKind.Gold;
    }

    public static string IconName(RewardKind kind)
    {
        switch (kind)
        {
            case RewardKind.Gold: return "Reward_Gold";
            case RewardKind.Heal: return "Reward_Heal";
            case RewardKind.BlessingHand: return "Reward_Blessing";
            case RewardKind.FavorHand: return "Reward_Favor";
            case RewardKind.Chest: return "Reward_Chest";
            case RewardKind.CaddieShack: return "Reward_Shack";
            default: return null;
        }
    }

    public static Sprite Icon(RewardKind kind)
    {
        HudArt art = HudArt.Default;
        string name = IconName(kind);
        return art != null && name != null ? art.Find(name) : null;
    }

    /// <summary>The room-clear banner's line about what's waiting.</summary>
    public static string ClearLine(RewardKind kind)
    {
        switch (kind)
        {
            case RewardKind.Gold: return "GOLD";
            case RewardKind.Heal: return "A HEAL";
            case RewardKind.BlessingHand: return "A BLESSING";
            case RewardKind.FavorHand: return "A FAVOR";
            case RewardKind.Chest: return "A CHEST";
            case RewardKind.CaddieShack: return "THE CADDIE SHACK";
            default: return "";
        }
    }
}
