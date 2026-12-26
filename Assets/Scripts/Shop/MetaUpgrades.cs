/// <summary>
/// Permanent upgrades bought on the pro shop's upgrade board (levels in SaveData). HoleManager
/// applies the run-start ones once, when a run starts (ApplyToRun); the rest are read where they
/// act:
///  - Conditioning: more max HP
///  - Range Practice: harder shots (stacks with the Power Drive favor)
///  - Tough Love: more healing for each sunk hole (HoleManager)
///  - Study Hall: more XP
///  - Luck: card rarity odds (RunState.BonusLuck)
///  - Starting Gold: run gold to spend in the Caddie Shack
///  - Rerolls / Banish: choice-screen charges a run starts with
///  - Caddie: one more favor card after each hole (RunRewards)
///  - Scouting Report: chests other than a boss's offer 1 of 2 relics (RunRewards)
///  - Frequent Shopper: cheaper Caddie Shacks (CaddieShackStock)
///  - Warm-Up: a favor before the first hole (HoleManager)
///  - Head Start: start the run at level 2 (its level-up card pick opens when the first hole starts)
///  - Mulligan: the first knockout of a run revives the ball instead (HoleManager)
/// Refund All (ShopCatalog.RefundAll) gives back every level's price.
/// </summary>
public static class MetaUpgrades
{
    // Save ids: never rename one that has shipped.
    public const string Conditioning = "up.conditioning";
    public const string RangePractice = "up.range";
    public const string Caddie = "up.caddie";
    public const string Mulligan = "up.mulligan";
    public const string Luck = "up.luck";
    public const string Rerolls = "up.rerolls";
    public const string Banish = "up.banish";
    public const string StartingGold = "up.gold";
    public const string StudyHall = "up.study";
    public const string HeadStart = "up.headstart";
    public const string ToughLove = "up.toughlove";
    public const string ScoutingReport = "up.scouting";
    public const string WarmUp = "up.warmup";
    public const string FrequentShopper = "up.shopper";

    public const float HealthPerLevel = 10f;
    public const float PowerPerLevel = 0.06f;
    /// <summary>Share of max HP the ball gets back from a Mulligan.</summary>
    public const float MulliganHealth = 0.5f;
    /// <summary>Luck per level (a Common Lucky Tee is 1).</summary>
    public const float LuckPerLevel = 0.5f;
    public const int GoldPerLevel = 15;
    public const float ExperiencePerLevel = 0.08f;
    public const float HoleHealPerLevel = 5f;
    public const float ShackDiscountPerLevel = 0.1f;

    public static int Level(string id)
    {
        ShopItem item = ShopCatalog.Find(id);
        return item != null ? ShopCatalog.Level(item) : 0;
    }

    public static int ExtraFavorChoices => Level(Caddie) > 0 ? 1 : 0;
    /// <summary>Relics to choose from in a chest that isn't a boss's.</summary>
    public static int ChestChoices => Level(ScoutingReport) > 0 ? 2 : 1;
    /// <summary>What the Caddie Shack's prices are multiplied by.</summary>
    public static float ShackPrices => 1f - Level(FrequentShopper) * ShackDiscountPerLevel;
    public static bool HasWarmUp => Level(WarmUp) > 0;
    public static bool HasMulligan => Level(Mulligan) > 0;
    /// <summary>Extra HP healed when a hole is sunk (Tough Love).</summary>
    public static float HoleHealBonus => Level(ToughLove) * HoleHealPerLevel;

    /// <summary>
    /// Run-start upgrades. Call once, before the first hole (after RunState.Reset).
    /// Returns true if Head Start is owned: the caller gives the level once the first hole is live
    /// (ExperienceController.GainLevel), so the card pick doesn't open over the fade-in.
    /// </summary>
    public static bool ApplyToRun(Ball ball, HealthController health, ExperienceController experience)
    {
        int hp = Level(Conditioning);
        if (hp > 0 && health != null)
        {
            health.IncreaseMaximumHealth(hp * HealthPerLevel); // also heals, so the run starts full
        }

        int power = Level(RangePractice);
        if (power > 0 && ball != null)
        {
            ball.PowerMultiplier += power * PowerPerLevel;
        }

        int study = Level(StudyHall);
        if (study > 0 && experience != null)
        {
            experience.ExperienceMultiplier += study * ExperiencePerLevel;
        }

        RunState.BonusLuck += Level(Luck) * LuckPerLevel;
        RunState.AddRerolls(Level(Rerolls));
        RunState.AddBanishes(Level(Banish));
        RunState.AddStartingGold(Level(StartingGold) * GoldPerLevel);

        return Level(HeadStart) > 0 && experience != null;
    }
}
