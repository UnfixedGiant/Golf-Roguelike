using UnityEngine;

/// <summary>What the club fitting after hole 9 can do to the club, for the rest of the run. Three for each club.</summary>
public enum ClubUpgrade
{
    // Putter
    Blade,
    ShortGame,
    LongPutter,
    // Driver
    BigDog,
    LightShaft,
    TeeItHigh,
    // Iron
    Forged,
    Stinger,
    FollowUp,
    // Wedge
    FlopShot,
    SkipShot,
    SandWedge,
}

/// <summary>
/// The club upgrades: names, card text, icons (12x12, "Upgrade_Blade" etc. in Resources/HudArt) and tuning. The run
/// has at most one (RunState.ClubUpgrade), picked in RunRewards.ClubFitting. Ball does the parts about how the ball
/// moves, RelicEffects the damage, and PlayerDamage the landing.
/// </summary>
public static class ClubUpgrades
{
    public const float BladeDamage = 0.15f;       // per enemy the shot has hit
    public const float ShortGamePower = 0.5f;
    public const float ShortGameDamage = 1f;
    /// <summary>Together these make a rolling ball ready about 30% sooner.</summary>
    public const float LongPutterReadySpeed = 1.5f;
    public const float LongPutterCooldown = 0.7f;
    public const float BigDogDistance = 3f;
    public const float BigDogSeconds = 0.25f;
    public const float BigDogDaze = 0.4f;
    public const float BigDogDamage = 60f;
    public const float TeeItHighDamage = 0.6f;
    public const float ForgedGlide = 2f;
    public const float FollowUpDamage = 0.1f;     // per kill during a glide
    public const float FlopRadius = 1.5f;
    public const float SkipSeconds = 0.3f;
    public const float SkipLanding = 0.6f;
    public const float SandDaze = 0.7f;

    public static bool Has(ClubUpgrade upgrade) => RunState.ClubUpgrade == upgrade;

    /// <summary>How far from the ball a lob's landing hits.</summary>
    public static float LandingRadius => Clubs.LandingRadius * (Has(ClubUpgrade.FlopShot) ? FlopRadius : 1f);

    /// <summary>The three upgrades of a club.</summary>
    public static ClubUpgrade[] For(Club club)
    {
        switch (club)
        {
            case Club.Driver: return new[] { ClubUpgrade.BigDog, ClubUpgrade.LightShaft, ClubUpgrade.TeeItHigh };
            case Club.Iron: return new[] { ClubUpgrade.Forged, ClubUpgrade.Stinger, ClubUpgrade.FollowUp };
            case Club.Wedge: return new[] { ClubUpgrade.FlopShot, ClubUpgrade.SkipShot, ClubUpgrade.SandWedge };
            default: return new[] { ClubUpgrade.Blade, ClubUpgrade.ShortGame, ClubUpgrade.LongPutter };
        }
    }

    public static string Name(ClubUpgrade upgrade)
    {
        switch (upgrade)
        {
            case ClubUpgrade.ShortGame: return "Short Game";
            case ClubUpgrade.LongPutter: return "Long Putter";
            case ClubUpgrade.BigDog: return "Big Dog";
            case ClubUpgrade.LightShaft: return "Light Shaft";
            case ClubUpgrade.TeeItHigh: return "Tee It High";
            case ClubUpgrade.FollowUp: return "Follow Up";
            case ClubUpgrade.FlopShot: return "Flop Shot";
            case ClubUpgrade.SkipShot: return "Skip Shot";
            case ClubUpgrade.SandWedge: return "Sand Wedge";
            default: return upgrade.ToString();
        }
    }

    public static string Description(ClubUpgrade upgrade)
    {
        switch (upgrade)
        {
            case ClubUpgrade.Blade: return $"Each enemy a shot hits adds +{BladeDamage * 100f:0}% to its next hit";
            case ClubUpgrade.ShortGame: return $"Shots under {ShortGamePower * 100f:0}% power deal double damage";
            case ClubUpgrade.LongPutter: return "A rolling ball is ready again 30% sooner";
            case ClubUpgrade.BigDog: return "Full-power hits knock enemies back, and hurt them if they hit something";
            case ClubUpgrade.LightShaft: return "The Driver's rolling shots no longer come later";
            case ClubUpgrade.TeeItHigh: return $"The first shot in each locked room deals +{TeeItHighDamage * 100f:0}% damage";
            case ClubUpgrade.Forged: return $"A kill keeps the ball at full pace for {ForgedGlide:0} sec, not {Clubs.IronGlide:0}";
            case ClubUpgrade.Stinger: return "Nothing can hurt the ball while a kill keeps it at full pace";
            case ClubUpgrade.FollowUp: return $"Each kill at full pace after another adds +{FollowUpDamage * 100f:0}% damage, until the ball stops";
            case ClubUpgrade.FlopShot: return "The landing hits 50% wider";
            case ClubUpgrade.SkipShot: return "The ball hops on for a second, weaker landing";
            default: return $"The landing stuns enemies for {SandDaze:0.#} sec";
        }
    }

    public static ChoiceScreen.Card Card(ClubUpgrade upgrade, Club club)
    {
        return new ChoiceScreen.Card(Name(upgrade), Description(upgrade), null, Clubs.Accent(club))
        {
            Icon = HudArt.Default != null ? HudArt.Default.Find("Upgrade_" + upgrade) : null,
            Tag = $"{club.ToString().ToUpperInvariant()} UPGRADE",
            Fixed = true,
        };
    }
}
