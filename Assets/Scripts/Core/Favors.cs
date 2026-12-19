using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Stat upgrades offered after each sunk hole (pick 1 of 3). Separate from XP level-ups, which
/// grant blessings. Stacks are kept in RunState, so they last for the run and reset with it.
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
    // On The Move, per stack: a rolling ball slower than this (units/s; a full shot launches at 14)
    // can be hit again, once this many seconds have passed since the last shot. Without the favor
    // the ball allows it below 3 units/s, after 1 s (Ball.readySpeed, rollingShotCooldown).
    private static readonly float[] RollingShotSpeeds = { 4.5f, 6f, 7.5f };
    private static readonly float[] RollingShotCooldowns = { 0.85f, 0.7f, 0.55f };
    public const float RollDragPerStack = 0.88f;    // multiplies rolling drag: the ball rolls further
    public const float GoldPerStack = 0.25f;
    public const float ExperiencePerStack = 0.2f;

    private static readonly FavorType[] Upgrades =
    {
        FavorType.PowerDrive, FavorType.ToughShell, FavorType.RubberCore, FavorType.OnTheMove,
        FavorType.ThickSkin, FavorType.SmoothRoll, FavorType.SponsorDeal, FavorType.QuickStudy,
    };

    public static int MaxStacks(FavorType type)
    {
        switch (type)
        {
            case FavorType.PowerDrive: return 4;
            case FavorType.ToughShell: return 5;
            case FavorType.RubberCore: return 3;
            case FavorType.OnTheMove: return RollingShotSpeeds.Length;
            case FavorType.ThickSkin: return 3;
            case FavorType.SmoothRoll: return 3;
            case FavorType.SponsorDeal: return 3;
            case FavorType.QuickStudy: return 3;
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
        List<FavorType> pool = new List<FavorType>();
        foreach (FavorType type in Upgrades)
        {
            if (RunState.FavorStacks(type) < MaxStacks(type) && !RunState.IsBanished(type))
            {
                pool.Add(type);
            }
        }

        return pool;
    }

    public static ChoiceScreen.Card Card(FavorType type, Ball ball, HealthController health)
    {
        bool heal = type == FavorType.WaterBreak;
        return new ChoiceScreen.Card(Name(type), Describe(type, ball, health), heal ? "HEAL" : null, Accent(type))
        {
            Icon = CardStyle.FindIcon("Icon_" + type),
            Tag = "FAVOR",
            Level = heal ? 0 : RunState.FavorStacks(type),
            MaxLevel = heal ? 0 : MaxStacks(type), // one pip per stack
            Fixed = heal, // Water Break is a filler, not in the pool
        };
    }

    private static string Describe(FavorType type, Ball ball, HealthController health)
    {
        switch (type)
        {
            case FavorType.PowerDrive:
                int now = Mathf.RoundToInt(ball.PowerMultiplier * 100f);
                int next = Mathf.RoundToInt((ball.PowerMultiplier + PowerPerStack) * 100f);
                return $"Shots hit harder\n\n{now}% > {next}%";

            case FavorType.ToughShell:
                float max = health != null ? health.MaximumHealth : 100f;
                return $"+{HealthPerStack:0} max HP and heal {HealthPerStack:0}\n\n{max:0} > {max + HealthPerStack:0} HP";

            case FavorType.RubberCore:
                int bounce = Mathf.RoundToInt(ball.Bounciness * 100f);
                int bounceNext = Mathf.RoundToInt(Mathf.Min(ball.Bounciness + BouncePerStack, MaxBounciness) * 100f);
                return $"Walls give back more speed\n\n{bounce}% > {bounceNext}%";

            case FavorType.OnTheMove:
            {
                // As a share of a full shot's launch speed: "hit it once it's down to 32% speed".
                int stacks = RunState.FavorStacks(type);
                int nextSpeed = SpeedPercent(ball, RollingShotSpeeds[Mathf.Min(stacks, RollingShotSpeeds.Length - 1)]);
                return $"Hit while rolling\n\n{SpeedPercent(ball, ball.RollingReadySpeed)}% > {nextSpeed}% speed";
            }

            case FavorType.ThickSkin:
                int taken = Mathf.RoundToInt(DamageTaken(RunState.FavorStacks(type)) * 100f);
                int takenNext = Mathf.RoundToInt(DamageTaken(RunState.FavorStacks(type) + 1) * 100f);
                return $"Take less damage\n\n{taken}% > {takenNext}%";

            case FavorType.SmoothRoll:
                return "The ball rolls further";

            case FavorType.SponsorDeal:
                return "Earn more gold\n\n" + BonusChange(GoldPerStack, RunState.FavorStacks(type));

            case FavorType.QuickStudy:
                return "Earn more experience\n\n" + BonusChange(ExperiencePerStack, RunState.FavorStacks(type));

            default:
                return $"Restore {WaterBreakHeal:0} HP";
        }
    }

    private static int SpeedPercent(Ball ball, float speed) => Mathf.RoundToInt(speed / ball.MaxPower * 100f);

    /// <summary>Share of damage still taken with this many Thick Skin stacks (1 = all of it).</summary>
    private static float DamageTaken(int stacks) => Mathf.Max(0.1f, 1f - ArmourPerStack * stacks);

    /// <summary>"100% > 125%" style text for a percentage bonus per stack.</summary>
    private static string BonusChange(float perStack, int stacks)
    {
        int now = Mathf.RoundToInt((1f + perStack * stacks) * 100f);
        int next = Mathf.RoundToInt((1f + perStack * (stacks + 1)) * 100f);
        return $"{now}% > {next}%";
    }

    /// <summary>Record the pick and apply it to the ball straight away.</summary>
    public static void Apply(FavorType type, Ball ball, HealthController health)
    {
        RunState.AddFavor(type);

        switch (type)
        {
            case FavorType.PowerDrive:
                ball.PowerMultiplier += PowerPerStack;
                break;

            case FavorType.ToughShell:
                if (health != null)
                {
                    health.IncreaseMaximumHealth(HealthPerStack);
                }

                break;

            case FavorType.RubberCore:
                ball.Bounciness = Mathf.Min(ball.Bounciness + BouncePerStack, MaxBounciness);
                break;

            case FavorType.OnTheMove:
            {
                int stack = Mathf.Clamp(RunState.FavorStacks(type), 1, RollingShotSpeeds.Length) - 1;
                ball.RollingShotSpeed = RollingShotSpeeds[stack];
                ball.RollingShotCooldown = RollingShotCooldowns[stack];
                break;
            }

            case FavorType.ThickSkin:
                if (health != null)
                {
                    health.DamageTakenMultiplier = DamageTaken(RunState.FavorStacks(type));
                }

                break;

            case FavorType.SmoothRoll:
                ball.DragMultiplier *= RollDragPerStack;
                break;

            case FavorType.SponsorDeal:
                RunState.GoldMultiplier += GoldPerStack;
                break;

            case FavorType.QuickStudy:
                ExperienceController experience = ball.GetComponent<ExperienceController>();
                if (experience == null)
                {
                    experience = Object.FindObjectOfType<ExperienceController>();
                }

                if (experience != null)
                {
                    experience.ExperienceMultiplier += ExperiencePerStack;
                }

                break;

            case FavorType.WaterBreak:
                if (health != null)
                {
                    health.AddHealth(WaterBreakHeal);
                }

                break;
        }
    }
}
