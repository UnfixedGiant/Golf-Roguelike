using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>Passive items found in chests. They last for the run (RunState.Relics); RelicEffects makes them work.</summary>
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

    // Opened by courses (UnlockStages).
    Thermos,          // one heal a hole when badly hurt
    IceBucket,        // using the ability chills what's near
    SnowballEffect,   // more ball damage the further the shot rolls
    CurlingStone,     // ball hits slide enemies into things
    FrozenRope,       // critical hits freeze
    ShotgunStart,     // ball kills blast what's near

    // These need blessings (Relics.IsUseful).
    IcePick,          // more ball damage to cold enemies
    Matchbook,        // a ball hit deals the rest of a burn at once
    JumperCables,     // lightning charges up the next ball hit
    PrayerBeads,      // healing throws bolts of light
    Whetstone,        // weapon blessings crit more
    LooseGravity,     // more ball damage to pulled or marked enemies
    PracticeSwing,    // each shot's first hit speeds up timed blessings
    MatchingSet,      // elements owned twice deal more damage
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
    public const float CaddieCooldown = 0.6f; // of the ability's own
    public const float ForeDamage = 15f;
    public const float ForeStun = 0.7f;
    public const float ForeCooldown = 2f;
    public const float ForeRange = 4f;
    public const float ForeCone = 60f;
    public const float EagleLineLength = 1.5f;
    public const int EagleGold = 3;
    public const int EagleMaxStrokes = 3;
    public const float SweetDamage = 0.7f;
    public const float ThermosBelow = 0.3f; // share of max HP
    public const float ThermosHealing = 15f;
    public const float BucketRadius = 3f;
    public const float BucketSlow = 0.4f;
    public const float BucketSeconds = 2f;
    public const float SnowballPerTile = 0.04f;
    public const float SnowballMax = 0.4f;
    public const float StoneDistance = 2f;
    public const float StoneSeconds = 0.25f;
    public const float StoneDamage = 40f;
    public const float RopeFreeze = 1f;
    public const float ShotgunShare = 0.4f; // of the hit that killed
    public const float ShotgunRadius = 2f;
    public const float IceDamage = 0.6f;
    public const float CableDamage = 0.05f;
    public const int CableMaxHits = 10;
    public const float BeadHealing = 10f;
    public const float BeadDamage = 30f;
    public const float WhetstoneCrit = 0.2f;
    public const float GravityDamage = 0.4f;
    public const float SwingSeconds = 1f;
    public const float SetDamage = 0.25f;
    public const int SetSize = 2;

    public static bool Has(Relic relic) => RunState.HasRelic(relic);

    /// <summary>The relic every run starts with, equipped on the pro shop's Locker tab (null: none).</summary>
    public static Relic? Locker =>
        Enum.TryParse(ShopCatalog.EquippedItem(ShopCategory.Relic).Art, out Relic relic) ? relic : (Relic?)null;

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
            case Relic.IcePick: return "Ice Pick";
            case Relic.Matchbook: return "Matchbook";
            case Relic.JumperCables: return "Jumper Cables";
            case Relic.PrayerBeads: return "Prayer Beads";
            case Relic.Whetstone: return "Whetstone";
            case Relic.LooseGravity: return "Loose Gravity";
            case Relic.PracticeSwing: return "Practice Swing";
            case Relic.MatchingSet: return "Matching Set";
            case Relic.Thermos: return "Thermos";
            case Relic.IceBucket: return "Ice Bucket";
            case Relic.SnowballEffect: return "Snowball Effect";
            case Relic.CurlingStone: return "Curling Stone";
            case Relic.FrozenRope: return "Frozen Rope";
            case Relic.ShotgunStart: return "Shotgun Start";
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
            case Relic.CrackedDriver: return $"+{Percent(DriverDamage)} ball damage, but {DriverHealthCost:0} less max HP";
            case Relic.HomingDimples: return "Wall bounces turn the ball towards the nearest enemy";
            case Relic.RangeBucket: return $"The first wall bounce of each shot throws out {BucketBalls} balls that deal {BucketDamage:0} damage";
            case Relic.ClosingPutt: return $"Ball hits finish off enemies left below {Percent(FinishShare)} HP (not bosses)";
            case Relic.QuickDraw: return $"+{Percent(QuickDamage)} ball damage if you shoot within {QuickSeconds:0} sec of being ready";
            case Relic.BunkerBuster: return $"Sand doesn't slow you, and shots from it deal +{Percent(BunkerDamage)} ball damage";
            case Relic.Headcover: return "The first hit you take in each locked room or arena does half damage";
            case Relic.CoinOpBall: return $"Kills with the ball pay +1 gold, up to {CoinsPerHole} a hole";
            case Relic.SecondCaddie: return $"Your ability recharges in {(1f - CaddieCooldown) * 100f:0}% less time";
            case Relic.Fore: return $"Each shot deals {ForeDamage:0} damage and stuns enemies ahead for {ForeStun:0.0} sec";
            case Relic.EagleEye: return $"The aim line shows a bounce. +{EagleGold} gold per stroke under par, up to {EagleMaxStrokes}";
            case Relic.IcePick: return $"+{Percent(IceDamage)} ball damage to chilled or frozen enemies";
            case Relic.Matchbook: return "Hitting a burning enemy with the ball deals the rest of its burn at once";
            case Relic.JumperCables: return $"Each enemy your lightning hits adds +{Percent(CableDamage)} to the next ball hit, up to +{Percent(CableDamage * CableMaxHits)}";
            case Relic.PrayerBeads: return $"Every {BeadHealing:0} HP you heal throws a bolt of light that deals {BeadDamage:0} damage";
            case Relic.Whetstone: return $"Weapon blessings have +{Percent(WhetstoneCrit)} critical hit chance";
            case Relic.LooseGravity: return $"+{Percent(GravityDamage)} ball damage to enemies being pulled or marked";
            case Relic.PracticeSwing: return $"The first enemy each shot hits takes {SwingSeconds:0} sec off your timed blessings";
            case Relic.MatchingSet: return $"Blessings deal +{Percent(SetDamage)} damage if you own {SetSize} or more of their element";
            case Relic.Thermos: return $"Once a hole, dropping below {Percent(ThermosBelow)} HP heals {ThermosHealing:0}";
            case Relic.IceBucket: return $"Using your ability slows enemies within {BucketRadius:0} tiles by {Percent(BucketSlow)} for {BucketSeconds:0} sec";
            case Relic.SnowballEffect: return $"+{Percent(SnowballPerTile)} ball damage for each tile the shot has rolled, up to +{Percent(SnowballMax)}";
            case Relic.CurlingStone: return $"Ball hits slide enemies back. Slamming into something deals {StoneDamage:0} damage";
            case Relic.FrozenRope: return $"Critical hits freeze enemies for {RopeFreeze:0} sec";
            case Relic.ShotgunStart: return $"Kills with the ball deal {Percent(ShotgunShare)} of the hit to enemies within {ShotgunRadius:0} tiles";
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
            case Relic.PracticeSwing:
            case Relic.MatchingSet:
            case Relic.FrozenRope:
            case Relic.ShotgunStart:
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
            case Relic.IcePick:
            case Relic.Matchbook:
            case Relic.JumperCables:
            case Relic.LooseGravity:
            case Relic.SnowballEffect:
            case Relic.CurlingStone:
                return CardRarity.Rare;

            default:
                return CardRarity.Common;
        }
    }

    public static Sprite Icon(Relic relic) => HudArt.Default.Find("Icon_" + relic);

    public static ChoiceScreen.Card Card(Relic relic)
    {
        CardRarity rarity = RarityOf(relic);
        return new ChoiceScreen.Card(Name(relic), Description(relic), Rarity.Word(rarity), ChoiceScreen.Cream)
        {
            Icon = Icon(relic),
            Tag = "RELIC",
            Fixed = true,
            Relic = true,
            Rarity = rarity,
        };
    }

    /// <summary>
    /// Up to <paramref name="count"/> different random relics from the <see cref="Pool"/>: fewer, or none, once the run
    /// has nearly all of them. Those in <paramref name="avoid"/> (a reroll: the ones showing) only fill up a hand
    /// that would be short without them. A Common one is three times as likely as an Epic one and a Rare one twice;
    /// Luck makes Rare and Epic ones likelier.
    /// </summary>
    public static List<Relic> Offer(int count, ICollection<Relic> avoid = null)
    {
        List<Relic> offer = new List<Relic>();
        List<Relic> pool = Pool();
        List<Relic> seen = avoid != null ? pool.FindAll(avoid.Contains) : new List<Relic>();
        pool.RemoveAll(seen.Contains);
        foreach (List<Relic> from in new[] { pool, seen })
        {
            while (offer.Count < count && from.Count > 0)
            {
                Relic relic = Pick(from);
                from.Remove(relic);
                offer.Add(relic);
            }
        }

        return offer;
    }

    /// <summary>What a chest can hold now: not owned, unlocked, and with the blessings it needs.</summary>
    public static List<Relic> Pool() => All.Where(relic => !Has(relic) && IsUnlocked(relic) && IsUseful(relic)).ToList();

    /// <summary>The newer relics wait for a course's boss or its finish.</summary>
    public static bool IsUnlocked(Relic relic) => UnlockStages.For(relic)?.IsReached ?? true;

    private static Relic Pick(List<Relic> pool)
    {
        float total = pool.Sum(relic => Weight(relic));

        float roll = Random.value * total;
        foreach (Relic relic in pool)
        {
            roll -= Weight(relic);
            if (roll < 0f)
            {
                return relic;
            }
        }

        return pool[pool.Count - 1];
    }

    /// <summary>Does the build have what the relic works with? The ones that need blessings aren't offered without.</summary>
    public static bool IsUseful(Relic relic)
    {
        BallAbilities build = RelicEffects.Active != null ? RelicEffects.Active.Blessings : null;
        int Count(BlessingElement element) => build != null ? build.CountOf(element) : 0;
        switch (relic)
        {
            case Relic.IcePick: return Count(BlessingElement.Winter) > 0;
            case Relic.Matchbook: return Count(BlessingElement.Fire) > 0;
            case Relic.JumperCables: return Count(BlessingElement.Lightning) > 0;
            case Relic.PrayerBeads: return Count(BlessingElement.Holy) > 0;
            case Relic.Whetstone: return Count(BlessingElement.Weapon) > 0;
            case Relic.LooseGravity: return Count(BlessingElement.Void) > 0;
            case Relic.PracticeSwing: return build != null && build.HasTimedBlessing;
            case Relic.MatchingSet: return build != null && build.Owned.Count > build.ElementCount; // some element twice
            default: return true;
        }
    }

    private static float Weight(Relic relic)
    {
        CardRarity rarity = RarityOf(relic);
        return rarity == CardRarity.Common ? 3f : (rarity == CardRarity.Rare ? 2f : 1f) + 0.5f * RunState.Luck;
    }
}
