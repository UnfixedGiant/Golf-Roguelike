using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Stat upgrades offered after each sunk hole (pick 1 of 3). Separate from XP level-ups, which
/// grant blessings. Stacks are kept in RunState, so they last for the run and reset with it.
/// They're picked on a clipboard, one line each (FavorClipboard). Each rolls a rarity: a Rare favor is 1.5x the effect and an Epic 2x, but each
/// still counts as one stack (RunState.FavorPower keeps the weighted total).
/// </summary>
public enum FavorType
{
    PowerDrive,  // harder shots
    ToughShell,  // more max HP
    RubberCore,  // walls return more speed
    OnTheMove,   // hit the ball again while it is still rolling slowly
    ThickSkin,   // take less damage
    SmoothRoll,  // the ball rolls further
    SponsorDeal, // more gold
    QuickStudy,  // more experience
    LuckyTee,    // better card rarity odds
    WaterBreak,  // heal; only offered to fill the row once the others are maxed out
}

public static class Favors
{
    public const float PowerPerStack = 0.12f;
    public const float HealthPerStack = 20f;
    public const float BouncePerStack = 0.08f;
    public const float MaxBounciness = 0.95f;
    public const float WaterBreakHeal = 30f;
    public const float ArmourPerStack = 0.1f;       // damage taken -10% per stack
    // On The Move: a rolling ball slower than RollingShotSpeed (units/s; a full shot launches at 14)
    // can be hit again, once RollingShotCooldown seconds have passed since the last shot. Without
    // the favor the ball allows it below 3 units/s, after 1 s (Ball.readySpeed, rollingShotCooldown).
    // One Common stack: 4.5 u/s after 0.85 s; each further point of power adds 1.5 u/s and takes
    // 0.15 s off, up to 9 u/s and 0.4 s (Rare and Epic stacks reach the cap sooner).
    public const int OnTheMoveStacks = 3;
    private const float RollingSpeedBase = 4.5f, RollingSpeedPerPower = 1.5f, RollingSpeedMax = 9f;
    private const float RollingCooldownBase = 0.85f, RollingCooldownPerPower = 0.15f, RollingCooldownMin = 0.4f;
    public const float MinDamageTaken = 0.4f;       // Thick Skin never cuts damage by more than 60%
    public const float LuckPerStack = 1f;
    public const float RollDragPerStack = 0.88f;    // multiplies rolling drag: the ball rolls further
    public const float GoldPerStack = 0.25f;
    public const float ExperiencePerStack = 0.2f;

    private static readonly FavorType[] Upgrades =
    {
        FavorType.PowerDrive, FavorType.ToughShell, FavorType.RubberCore, FavorType.OnTheMove,
        FavorType.ThickSkin, FavorType.SmoothRoll, FavorType.SponsorDeal, FavorType.QuickStudy,
        FavorType.LuckyTee,
    };

    public static int MaxStacks(FavorType type)
    {
        switch (type)
        {
            case FavorType.PowerDrive: return 4;
            case FavorType.ToughShell: return 5;
            case FavorType.RubberCore: return 3;
            case FavorType.OnTheMove: return OnTheMoveStacks;
            case FavorType.ThickSkin: return 3;
            case FavorType.SmoothRoll: return 3;
            case FavorType.SponsorDeal: return 3;
            case FavorType.QuickStudy: return 3;
            case FavorType.LuckyTee: return 3;
            default: return int.MaxValue;
        }
    }

    public static string Name(FavorType type)
    {
        switch (type)
        {
            case FavorType.PowerDrive: return "Power Drive";
            case FavorType.ToughShell: return "Tough Shell";
            case FavorType.RubberCore: return "Rubber Core";
            case FavorType.OnTheMove: return "On The Move";
            case FavorType.ThickSkin: return "Thick Skin";
            case FavorType.SmoothRoll: return "Smooth Roll";
            case FavorType.SponsorDeal: return "Sponsor Deal";
            case FavorType.QuickStudy: return "Quick Study";
            case FavorType.LuckyTee: return "Lucky Tee";
            default: return "Water Break";
        }
    }

    public static Color Accent(FavorType type)
    {
        switch (type)
        {
            case FavorType.PowerDrive: return ChoiceScreen.Orange;
            case FavorType.ToughShell: return ChoiceScreen.Bad;
            case FavorType.RubberCore: return ChoiceScreen.Sky;
            case FavorType.OnTheMove: return ChoiceScreen.Good;
            case FavorType.ThickSkin: return ChoiceScreen.Steel;
            case FavorType.SmoothRoll: return ChoiceScreen.Cyan;
            case FavorType.SponsorDeal: return ChoiceScreen.Gold;
            case FavorType.QuickStudy: return ChoiceScreen.Magenta;
            case FavorType.LuckyTee: return ChoiceScreen.Good;
            default: return ChoiceScreen.Ice;
        }
    }

    /// <summary>
    /// Up to <paramref name="count"/> different favors that aren't maxed out or banished, in random
    /// order, preferring ones not in <paramref name="avoid"/> (a reroll shows new cards where it can,
    /// then tops up with the old ones). Water Break fills an empty slot (once).
    /// </summary>
    public static List<FavorType> Offer(int count, ICollection<FavorType> avoid = null)
    {
        List<FavorType> fresh = Pool();
        List<FavorType> seen = new List<FavorType>();
        if (avoid != null)
        {
            seen = fresh.FindAll(avoid.Contains);
            fresh.RemoveAll(avoid.Contains);
        }

        List<FavorType> offer = new List<FavorType>();
        foreach (List<FavorType> pool in new[] { fresh, seen })
        {
            while (offer.Count < count && pool.Count > 0)
            {
                int i = Random.Range(0, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
        }

        if (offer.Count < count)
        {
            offer.Add(FavorType.WaterBreak);
        }

        return offer;
    }

    /// <summary>Favors that can still be offered: not maxed out, not banished.</summary>
    public static List<FavorType> Pool()
    {
        return Upgrades.Where(type => RunState.FavorStacks(type) < MaxStacks(type) && !RunState.IsBanished(type)).ToList();
    }

    /// <summary>A favor's card. Fillers (Water Break) are always Common.</summary>
    public static ChoiceScreen.Card Card(FavorType type, Ball ball, HealthController health, CardRarity rarity = CardRarity.Common)
    {
        bool heal = type == FavorType.WaterBreak;
        if (heal)
        {
            rarity = CardRarity.Common;
        }

        (string text, string now, string next) = Describe(type, ball, health, Rarity.FavorMultiplier(rarity));
        return new ChoiceScreen.Card(Name(type), text, heal ? "HEAL" : null, Accent(type))
        {
            Now = now,
            Next = next,
            Icon = CardStyle.FindIcon("Icon_" + type),
            Tag = "FAVOR",
            Level = heal ? 0 : RunState.FavorStacks(type),
            MaxLevel = heal ? 0 : MaxStacks(type), // one pip per stack
            Fixed = heal, // Water Break is a filler, not in the pool
            Rarity = rarity,
        };
    }

    /// <summary>What taking the favor at <paramref name="m"/>x strength does, in 26 letters or so, and the value it changes from and to (Water Break has none).</summary>
    private static (string text, string now, string next) Describe(FavorType type, Ball ball, HealthController health, float m)
    {
        switch (type)
        {
            case FavorType.PowerDrive:
                int now = Mathf.RoundToInt(ball.PowerMultiplier * 100f);
                int next = Mathf.RoundToInt((ball.PowerMultiplier + PowerPerStack * m) * 100f);
                return ("Shots hit harder", $"{now}%", $"{next}%");

            case FavorType.ToughShell:
                float max = health != null ? health.MaximumHealth : 100f;
                float gain = HealthPerStack * m;
                return ($"+{gain:0} max HP and heal {gain:0}", $"{max:0}", $"{max + gain:0}");

            case FavorType.RubberCore:
                int bounce = Mathf.RoundToInt(ball.Bounciness * 100f);
                int bounceNext = Mathf.RoundToInt(Mathf.Min(ball.Bounciness + BouncePerStack * m, MaxBounciness) * 100f);
                return ("Walls give back more speed", $"{bounce}%", $"{bounceNext}%");

            case FavorType.OnTheMove:
            {
                // As a share of a full shot's launch speed: it can be hit once it's down to 32% speed.
                float power = RunState.FavorPower(type);
                return ("Hit it while rolling faster", $"{SpeedPercent(ball, ball.RollingReadySpeed)}%",
                        $"{SpeedPercent(ball, ball.RollingReadySpeedWith(RollingSpeed(power + m)))}%");
            }

            case FavorType.ThickSkin:
            {
                float power = RunState.FavorPower(type);
                int taken = Mathf.RoundToInt(DamageTaken(power) * 100f);
                int takenNext = Mathf.RoundToInt(DamageTaken(power + m) * 100f);
                return ("Take less damage", $"{taken}%", $"{takenNext}%");
            }

            case FavorType.SmoothRoll:
            {
                int drag = Mathf.RoundToInt(ball.DragMultiplier * 100f);
                int dragNext = Mathf.RoundToInt(ball.DragMultiplier * Mathf.Pow(RollDragPerStack, m) * 100f);
                return ("Less drag, rolls further", $"{drag}%", $"{dragNext}%");
            }

            case FavorType.SponsorDeal:
                return BonusChange("Earn more gold", GoldPerStack, RunState.FavorPower(type), m);

            case FavorType.QuickStudy:
                return BonusChange("Earn more experience", ExperiencePerStack, RunState.FavorPower(type), m);

            case FavorType.LuckyTee:
            {
                int odds = Mathf.RoundToInt(Rarity.RareOrBetter(RunState.Luck) * 100f);
                int oddsNext = Mathf.RoundToInt(Rarity.RareOrBetter(RunState.Luck + LuckPerStack * m) * 100f);
                return ("More Rare and Epic picks", $"{odds}%", $"{oddsNext}%");
            }

            default:
                return ($"Restore {WaterBreakHeal * m:0} HP", null, null);
        }
    }

    private static int SpeedPercent(Ball ball, float speed) => Mathf.RoundToInt(speed / ball.MaxPower * 100f);

    /// <summary>On The Move's rolling-shot speed limit at this much favor power (0: none taken).</summary>
    public static float RollingSpeed(float power)
    {
        return Mathf.Min(RollingSpeedMax, RollingSpeedBase + RollingSpeedPerPower * Mathf.Max(0f, power - 1f));
    }

    public static float RollingCooldown(float power)
    {
        return Mathf.Max(RollingCooldownMin, RollingCooldownBase - RollingCooldownPerPower * Mathf.Max(0f, power - 1f));
    }

    /// <summary>Share of damage still taken with this much Thick Skin power (1 = all of it).</summary>
    private static float DamageTaken(float power) => Mathf.Max(MinDamageTaken, 1f - ArmourPerStack * power);

    /// <summary>"100%" to "125%" for a percentage bonus per point of power.</summary>
    private static (string, string, string) BonusChange(string text, float perStack, float power, float m)
    {
        int now = Mathf.RoundToInt((1f + perStack * power) * 100f);
        int next = Mathf.RoundToInt((1f + perStack * (power + m)) * 100f);
        return (text, $"{now}%", $"{next}%");
    }

    /// <summary>Record the pick and apply it to the ball straight away, at the card's rarity.</summary>
    public static void Apply(FavorType type, Ball ball, HealthController health, CardRarity rarity = CardRarity.Common)
    {
        float m = type == FavorType.WaterBreak ? 1f : Rarity.FavorMultiplier(rarity);
        RunState.AddFavor(type, m);

        switch (type)
        {
            case FavorType.PowerDrive:
                ball.PowerMultiplier += PowerPerStack * m;
                break;

            case FavorType.ToughShell:
                if (health != null)
                {
                    health.IncreaseMaximumHealth(HealthPerStack * m);
                }

                break;

            case FavorType.RubberCore:
                ball.Bounciness = Mathf.Min(ball.Bounciness + BouncePerStack * m, MaxBounciness);
                break;

            case FavorType.OnTheMove:
            {
                float power = RunState.FavorPower(type);
                ball.RollingShotSpeed = RollingSpeed(power);
                ball.RollingShotCooldown = RollingCooldown(power);
                break;
            }

            case FavorType.ThickSkin:
                if (health != null)
                {
                    health.DamageTakenMultiplier = DamageTaken(RunState.FavorPower(type));
                }

                break;

            case FavorType.SmoothRoll:
                ball.DragMultiplier *= Mathf.Pow(RollDragPerStack, m);
                break;

            case FavorType.SponsorDeal:
                RunState.GoldMultiplier += GoldPerStack * m;
                break;

            case FavorType.QuickStudy:
                if (!ball.TryGetComponent(out ExperienceController experience))
                {
                    experience = Object.FindAnyObjectByType<ExperienceController>();
                }

                if (experience != null)
                {
                    experience.ExperienceMultiplier += ExperiencePerStack * m;
                }

                break;

            case FavorType.LuckyTee:
                break; // RunState.Luck reads the favor's power

            case FavorType.WaterBreak:
                if (health != null)
                {
                    health.AddHealth(WaterBreakHeal);
                }

                break;
        }
    }
}
