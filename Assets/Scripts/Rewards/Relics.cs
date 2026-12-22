using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Passive items found in chests (Phase 13). They last for the run (RunState.Relics); RelicEffects makes them work.</summary>
public enum Relic
{
    SolidCore,        // wall bounces cost no speed
    SpringLoadedCore, // the first wall bounces of a shot speed the ball up
    BankStatement,    // more ball damage for each wall bounce of the shot
    FollowThrough,    // hitting an enemy speeds the ball up
    DoubleEagle,      // critical hits may strike twice
    DownTheMiddle,    // more ball damage before the shot touches a wall
    ProvisionalBall,  // one revive (HoleManager)
    LuckyBallMarker,  // more critical hits
    TrickShotManual,  // a critical hit after enough bounces
    CrackedDriver,    // more ball damage, less max HP
    HomingDimples,    // wall bounces turn the ball towards an enemy
    RangeBucket,      // the first wall bounce throws out practice balls
    ClosingPutt,      // ball hits finish off weak enemies
    QuickDraw,        // more ball damage for shooting quickly
    BunkerBuster,     // sand helps instead of hindering
    Headcover,        // half damage from the first hit in each fight
    CoinOpBall,       // gold for ball kills
    SecondCaddie,     // the caddie item recharges faster
    Fore,             // each shot stuns what's in front of it
    EagleEye,         // a longer aim line, gold for strokes under par
    SweetSpot,        // full-power shots hit the first enemy harder
}

/// <summary>
/// The relics' names, card text, rarities, icons ("Icon_" + the enum name, in Resources/HudArt) and numbers.
/// A run owns at most one of each and they have no levels.
/// </summary>
public static class Relics
{
    public static readonly Relic[] All = (Relic[])Enum.GetValues(typeof(Relic));

    // Every ball hit can be critical, relics or not; blessing hits too.
    public const float BaseCritChance = 0.05f;
    public const float CritMultiplier = 2f;
    /// <summary>Relics never push the ball past this many times the speed its shot launched at.</summary>
    public const float SpeedCap = 1.3f;

    public const float SpringBoost = 1.15f;
    public const int SpringBounces = 3;
    public const float BankDamagePerBounce = 0.05f;
    public const int BankMaxBounces = 10;
    public const float FollowBoost = 1.15f;
    public const int FollowHits = 3;
    public const float EchoChance = 0.3f;
    public const float EchoDelay = 0.15f;
    public const float MiddleDamage = 0.4f;
    public const float ProvisionalHealth = 0.5f;
    public const float LuckyCritChance = 0.15f;
    public const int ManualBounces = 3;
    public const float DriverDamage = 0.5f;
    public const float DriverHealthCost = 30f;
    public const float HomingDegrees = 20f;
    public const float HomingRange = 5f;
    public const int BucketBalls = 2;
    public const float BucketDamage = 25f;
    public const float FinishShare = 0.15f;
    public const float QuickSeconds = 1f;
    public const float QuickDamage = 0.25f;
    public const float BunkerDamage = 0.3f;
    public const float HeadcoverDamageTaken = 0.5f;
    public const int CoinsPerHole = 10;
    public const float CaddieCooldown = 3f;
    public const float ForeDamage = 15f;
    public const float ForeStun = 0.7f;
    public const float ForeCooldown = 2f;
    public const float ForeRange = 4f;
    public const float ForeCone = 60f;
    public const float EagleLineLength = 1.5f;
    public const int EagleGold = 3;
    public const int EagleMaxStrokes = 3;
    public const float SweetDamage = 0.7f;

    public static bool Has(Relic relic) => RunState.HasRelic(relic);

    public static float CritChance => BaseCritChance + (Has(Relic.LuckyBallMarker) ? LuckyCritChance : 0f);

    /// <summary>Eagle Eye's gold for sinking the ball in <paramref name="strokes"/>.</summary>
    public static int SinkGold(int strokes, int par)
    {
        return Has(Relic.EagleEye) ? EagleGold * Mathf.Clamp(par - strokes, 0, EagleMaxStrokes) : 0;
    }

    public static string Name(Relic relic)
    {
        switch (relic)
        {
            case Relic.SolidCore: return "Solid Core";
            case Relic.SpringLoadedCore: return "Spring-Loaded Core";
            case Relic.BankStatement: return "Bank Statement";
            case Relic.FollowThrough: return "Follow Through";
            case Relic.DoubleEagle: return "Double Eagle";
            case Relic.DownTheMiddle: return "Down the Middle";
            case Relic.ProvisionalBall: return "Provisional Ball";
            case Relic.LuckyBallMarker: return "Lucky Ball Marker";
            case Relic.TrickShotManual: return "Trick Shot Manual";
            case Relic.CrackedDriver: return "Cracked Driver";
            case Relic.HomingDimples: return "Homing Dimples";
            case Relic.RangeBucket: return "Range Bucket";
            case Relic.ClosingPutt: return "Closing Putt";
            case Relic.QuickDraw: return "Quick Draw";
            case Relic.BunkerBuster: return "Bunker Buster";
            case Relic.Headcover: return "Headcover";
            case Relic.CoinOpBall: return "Coin-Op Ball";
            case Relic.SecondCaddie: return "Second Caddie";
            case Relic.Fore: return "Fore!";
            case Relic.EagleEye: return "Eagle Eye";
            default: return "Sweet Spot";
        }
    }

    public static string Description(Relic relic)
    {
        switch (relic)
        {
            case Relic.SolidCore: return "The ball loses no speed when it bounces off a wall";
            case Relic.SpringLoadedCore: return $"The first {SpringBounces} wall bounces of each shot speed the ball up by {Percent(SpringBoost - 1f)}";
            case Relic.BankStatement: return $"+{Percent(BankDamagePerBounce)} ball damage for each wall bounce this shot, up to +{Percent(BankDamagePerBounce * BankMaxBounces)}";
            case Relic.FollowThrough: return $"Hitting an enemy speeds the ball up by {Percent(FollowBoost - 1f)}, {FollowHits} times a shot";
            case Relic.DoubleEagle: return $"Critical hits have a {Percent(EchoChance)} chance to strike twice";
            case Relic.DownTheMiddle: return $"+{Percent(MiddleDamage)} ball damage until the shot touches a wall";
            case Relic.ProvisionalBall: return $"Once this run, a knockout revives you with {Percent(ProvisionalHealth)} HP";
            case Relic.LuckyBallMarker: return $"+{Percent(LuckyCritChance)} critical hit chance";
            case Relic.TrickShotManual: return $"The first enemy hit after {ManualBounces} wall bounces in a shot is a critical hit";
            case Relic.CrackedDriver: return $"+{Percent(DriverDamage)} ball damage, but -{DriverHealthCost:0} max HP";
            case Relic.HomingDimples: return "Wall bounces turn the ball towards the nearest enemy";
            case Relic.RangeBucket: return $"The first wall bounce of each shot throws out {BucketBalls} balls that deal {BucketDamage:0} damage";
            case Relic.ClosingPutt: return $"Ball hits finish off enemies left below {Percent(FinishShare)} HP (not bosses)";
            case Relic.QuickDraw: return $"+{Percent(QuickDamage)} ball damage if you shoot within {QuickSeconds:0} sec of being ready";
            case Relic.BunkerBuster: return $"Sand doesn't slow you, and shots from it deal +{Percent(BunkerDamage)} ball damage";
            case Relic.Headcover: return "The first hit you take in each locked room or arena does half damage";
            case Relic.CoinOpBall: return $"Kills with the ball pay +1 gold, up to {CoinsPerHole} a hole";
            case Relic.SecondCaddie: return $"Bump and Stop recharge in {CaddieCooldown:0} sec";
            case Relic.Fore: return $"Each shot deals {ForeDamage:0} damage and stuns enemies ahead for {ForeStun:0.0} sec";
            case Relic.EagleEye: return $"The aim line shows a bounce. +{EagleGold} gold per stroke under par, up to {EagleMaxStrokes}";
            default: return $"Shots at {Percent(Ball.FullPower)} power deal +{Percent(SweetDamage)} ball damage to the first enemy hit";
        }
    }

    private static string Percent(float share) => $"{Mathf.RoundToInt(share * 100f)}%";

    public static CardRarity RarityOf(Relic relic)
    {
        switch (relic)
        {
            case Relic.SpringLoadedCore:
            case Relic.DoubleEagle:
            case Relic.ProvisionalBall:
            case Relic.CrackedDriver:
                return CardRarity.Epic;

            case Relic.SolidCore:
            case Relic.BankStatement:
            case Relic.FollowThrough:
            case Relic.TrickShotManual:
            case Relic.HomingDimples:
            case Relic.RangeBucket:
            case Relic.ClosingPutt:
            case Relic.Fore:
            case Relic.SweetSpot:
                return CardRarity.Rare;

            default:
                return CardRarity.Common;
        }
    }

    public static Sprite Icon(Relic relic) => HudArt.Default != null ? HudArt.Default.Find("Icon_" + relic) : null;

    public static ChoiceScreen.Card Card(Relic relic)
    {
        CardRarity rarity = RarityOf(relic);
        return new ChoiceScreen.Card(Name(relic), Description(relic), Rarity.Word(rarity), ChoiceScreen.Cream)
        {
            Icon = Icon(relic),
            Tag = "RELIC",
            Fixed = true,
            Rarity = rarity,
        };
    }

    /// <summary>
    /// A random relic this run doesn't own, or null once it owns them all. A Common one is three times as likely
    /// as an Epic one and a Rare one twice; Luck makes Rare and Epic ones likelier.
    /// </summary>
    public static Relic? Offer()
    {
        float total = 0f;
        foreach (Relic relic in All)
        {
            total += Weight(relic);
        }

        float roll = Random.value * total;
        Relic? last = null;
        foreach (Relic relic in All)
        {
            float weight = Weight(relic);
            if (weight <= 0f)
            {
                continue;
            }

            last = relic;
            roll -= weight;
            if (roll < 0f)
            {
                break;
            }
        }

        return last;
    }

    private static float Weight(Relic relic)
    {
        if (Has(relic))
        {
            return 0f;
        }

        CardRarity rarity = RarityOf(relic);
        return rarity == CardRarity.Common ? 3f : (rarity == CardRarity.Rare ? 2f : 1f) + 0.5f * RunState.Luck;
    }
}
