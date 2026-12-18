using UnityEngine;

/// <summary>
/// Permanent upgrades bought in the pro shop (levels in SaveData). HoleManager applies them once,
/// when a run starts:
///  - Conditioning: more max HP
///  - Range Practice: harder shots (stacks with the Power Drive favor)
///  - Caddie: one more favor card after each hole
///  - Mulligan: the first knockout of a run revives the ball instead
/// </summary>
public static class MetaUpgrades
{
    public const string Conditioning = "up.conditioning";
    public const string RangePractice = "up.range";
    public const string Caddie = "up.caddie";
    public const string Mulligan = "up.mulligan";

    public const float HealthPerLevel = 10f;
    public const float PowerPerLevel = 0.06f;
    /// <summary>Share of max HP the ball gets back from a Mulligan.</summary>
    public const float MulliganHealth = 0.5f;

    public static int Level(string id)
    {
        ShopItem item = ShopCatalog.Find(id);
        return item != null ? ShopCatalog.Level(item) : 0;
    }

    public static int ExtraFavorChoices => Level(Caddie) > 0 ? 1 : 0;
    public static bool HasMulligan => Level(Mulligan) > 0;

    /// <summary>Stat upgrades for a fresh run. Call once, before the first hole.</summary>
    public static void ApplyToRun(Ball ball, HealthController health)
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
    }
}
