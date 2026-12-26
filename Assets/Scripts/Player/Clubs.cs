using System;
using UnityEngine;

/// <summary>What the ball is hit with for a whole run. Bought in the pro shop, chosen in the clubhouse from the Inventory and saved.</summary>
public enum Club
{
    /// <summary>The balanced shot.</summary>
    Putter,
    /// <summary>A harder launch, but a rolling ball takes longer to be ready again.</summary>
    Driver,
    /// <summary>The ball holds its pace after a kill.</summary>
    Iron,
    /// <summary>The ball flies the first part of its way and lands on enemies.</summary>
    Wedge,
    /// <summary>A rolling ball is ready again sooner, but its hits are weaker.</summary>
    HockeyStick,
}

/// <summary>
/// The clubs: names, card text, icons (12x12, "Club_Driver" etc. in Resources/HudArt), tuning and which one
/// is equipped (SaveData). All but the Putter are bought in the pro shop (prices in ShopCatalog). Ball reads its Club when it shoots.
/// </summary>
public static class Clubs
{
    public static readonly Club[] All = { Club.Putter, Club.Wedge, Club.Iron, Club.Driver, Club.HockeyStick };

    /// <summary>Launch speed. The ball deals damage per unit of speed, so this is its damage bonus too.</summary>
    public const float DriverLaunch = 1.3f;
    public const float DriverReadySpeed = 2f / 3f;
    public const float DriverCooldown = 1.5f;
    public const float HockeyReadySpeed = 2f;
    public const float HockeyCooldown = 0.6f;
    public const float HockeyDamage = 0.85f;
    /// <summary>Seconds the ball rolls without slowing down after each of its kills.</summary>
    public const float IronGlide = 1f;
    /// <summary>
    /// Share of the way flown, and the power (0-1) below which the ball just rolls (a putt). The share sets the time in
    /// the air: 0.25 is about half a second, short enough that a walking enemy is still under the landing.
    /// </summary>
    public const float WedgeShare = 0.25f;
    public const float WedgeMinPower = 0.2f;
    /// <summary>The landing hits everything this close, as hard as a ball at this many times the launch speed.</summary>
    public const float LandingRadius = 1.5f;
    public const float WedgeLanding = 1.5f;

    /// <summary>The equipped club (the Putter on a new save, or if the saved one is unknown or not owned).</summary>
    public static Club Equipped
    {
        get => (Club)Enum.Parse(typeof(Club), ShopCatalog.EquippedItem(ShopCategory.Club).Art);
        set => ShopCatalog.Equip(Item(value));
    }

    /// <summary>"club.driver": saves store it.</summary>
    public static string ShopId(Club club) => "club." + club.ToString().ToLowerInvariant();

    public static ShopItem Item(Club club) => ShopCatalog.Find(ShopId(club));

    public static string Name(Club club) => club == Club.HockeyStick ? "Hockey Stick" : club.ToString();

    public static string Description(Club club)
    {
        switch (club)
        {
            case Club.Driver: return "+30% speed and damage. Rolling shots come later.";
            case Club.Iron: return "A kill keeps the ball at full pace for 1 sec.";
            case Club.Wedge: return "Flies over enemies and hazards, then lands hard. Soft putts roll.";
            case Club.HockeyStick: return $"Rolling shots are ready much sooner. -{(1f - HockeyDamage) * 100f:0}% ball damage.";
            default: return "The balanced shot: nothing gained, nothing lost.";
        }
    }

    public static Color Accent(Club club)
    {
        switch (club)
        {
            case Club.Driver: return ChoiceScreen.Bad;
            case Club.Iron: return ChoiceScreen.Steel;
            case Club.Wedge: return ChoiceScreen.Good;
            case Club.HockeyStick: return ChoiceScreen.Cyan;
            default: return ChoiceScreen.Cream;
        }
    }

    public static Sprite Icon(Club club) => HudArt.Default.Find("Club_" + club);
}
