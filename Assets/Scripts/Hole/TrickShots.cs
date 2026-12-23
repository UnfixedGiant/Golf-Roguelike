using System;
using System.Collections.Generic;
using UnityEngine;

public enum TrickType
{
    Double,     // 2 kills with one shot
    Triple,     // 3 kills
    CleanSweep, // 4 or more
    BankShot,   // a kill after a wall bounce
    Pinball,    // a kill after touching a bumper
    TrickPutt,  // sinking the ball after a wall or bumper bounce
    ChipIn,     // sinking from more than ChipInDistance away
}

/// <summary>
/// Watches each shot, from Ball.Shoot until the next shot, for trick shots: several kills with
/// one shot, a kill off a wall or a bumper, a putt off a wall, a long chip-in. Only the ball's own
/// kills count (PlayerDamage.BallKilled), not blessing kills. Each trick pays gold (multi-kills
/// also XP) and is counted in the run stats. HoleManager owns one and shows the callouts.
///
/// Each trick pays once per shot. A multi-kill grows in place: the second kill pays Double, a third
/// tops it up to Triple, a fourth to Clean Sweep.
/// </summary>
public class TrickShots : IDisposable
{
    /// <summary>Gold and bonus XP for each trick (multi-kills are the totals for that tier).</summary>
    public static int Gold(TrickType type)
    {
        switch (type)
        {
            case TrickType.Double: return 3;
            case TrickType.Triple: return 6;
            case TrickType.CleanSweep: return 10;
            case TrickType.BankShot: return 3;
            case TrickType.Pinball: return 4;
            default: return 5; // Trick Putt, Chip-in
        }
    }

    public static int Experience(TrickType type)
    {
        switch (type)
        {
            case TrickType.Double: return 10;
            case TrickType.Triple: return 25;
            case TrickType.CleanSweep: return 45;
            default: return 0;
        }
    }

    public static string Title(TrickType type)
    {
        switch (type)
        {
            case TrickType.Double: return "DOUBLE!";
            case TrickType.Triple: return "TRIPLE!";
            case TrickType.CleanSweep: return "CLEAN SWEEP!";
            case TrickType.BankShot: return "BANK SHOT!";
            case TrickType.Pinball: return "PINBALL!";
            case TrickType.TrickPutt: return "TRICK PUTT!";
            default: return "CHIP-IN!";
        }
    }

    /// <summary>Tiles (world units) between the last shot and the cup for a Chip-in.</summary>
    public const float ChipInDistance = 8f;

    /// <summary>
    /// Tricks landed together (one kill can be a Double and a Bank Shot), with the gold and XP
    /// actually added for them (a multi-kill tier only adds the difference from the last tier).
    /// </summary>
    public struct Result
    {
        public List<TrickType> Tricks;
        public int Gold;
        public int Experience;

        public string Titles => string.Join("  ", Tricks.ConvertAll(Title));
    }

    /// <summary>Raised for tricks landed mid-shot (kills). Sinking tricks are returned by <see cref="Sink"/>.</summary>
    public event Action<Result> OnTrick;

    private readonly Ball ball;
    private readonly ExperienceController experience;

    private int kills;
    private int wallBounces;
    private int bumperHits;
    private bool bankPaid;
    private bool pinballPaid;
    private bool active; // a shot has been taken on this hole

    public TrickShots(Ball ball, ExperienceController experience)
    {
        this.ball = ball;
        this.experience = experience;
        ball.OnShot += HandleShot;
        ball.OnBounce += HandleBounce;
        ball.OnTeleported += HandleTeleported;
        PlayerDamage.BallKilled += HandleBallKill;
    }

    public void Dispose()
    {
        if (ball != null)
        {
            ball.OnShot -= HandleShot;
            ball.OnBounce -= HandleBounce;
            ball.OnTeleported -= HandleTeleported;
        }

        PlayerDamage.BallKilled -= HandleBallKill;
    }

    private void Clear()
    {
        kills = 0;
        wallBounces = 0;
        bumperHits = 0;
        bankPaid = false;
        pinballPaid = false;
    }

    private void HandleShot(Vector2 launch)
    {
        Clear();
        active = true;
    }

    /// <summary>A new hole or a water respawn: the shot is over.</summary>
    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        Clear();
        active = false;
    }

    private void HandleBounce(Collision2D coll)
    {
        if (!active || !coll.gameObject.CompareTag("Wall"))
        {
            return;
        }

        if (coll.gameObject.GetComponent<Bumper>() != null)
        {
            bumperHits++;
        }
        else
        {
            wallBounces++;
        }
    }

    private void HandleBallKill(HealthController enemy)
    {
        if (!active)
        {
            return;
        }

        kills++;
        if (ball.LastShotPower01 >= Ball.FullPower)
        {
            RunState.RecordFullPowerKill(); // achievements: Pure Strike
        }

        Result result = NewResult();

        TrickType? tier = Tier(kills);
        if (tier != null)
        {
            TrickType? previous = Tier(kills - 1);
            if (previous == null)
            {
                RunState.RecordTrick(tier.Value);
                Pay(ref result, tier.Value, Gold(tier.Value), Experience(tier.Value));
            }
            else if (previous.Value != tier.Value)
            {
                RunState.UpgradeTrick(previous.Value, tier.Value);
                Pay(ref result, tier.Value, Gold(tier.Value) - Gold(previous.Value),
                    Experience(tier.Value) - Experience(previous.Value));
            }
        }

        if (wallBounces > 0 && !bankPaid)
        {
            bankPaid = true;
            RunState.RecordTrick(TrickType.BankShot);
            Pay(ref result, TrickType.BankShot, Gold(TrickType.BankShot), 0);
        }

        if (bumperHits > 0 && !pinballPaid)
        {
            pinballPaid = true;
            RunState.RecordTrick(TrickType.Pinball);
            Pay(ref result, TrickType.Pinball, Gold(TrickType.Pinball), 0);
        }

        if (result.Tricks.Count > 0)
        {
            OnTrick?.Invoke(result);
        }
    }

    /// <summary>
    /// The ball dropped into the cup at <paramref name="cup"/>: pay any sinking tricks (Trick Putt,
    /// Chip-in) and return them, for the hole's result banner. Ends the shot.
    /// </summary>
    public Result Sink(Vector2 cup)
    {
        Result result = NewResult();
        if (active)
        {
            if (wallBounces + bumperHits > 0)
            {
                RunState.RecordTrick(TrickType.TrickPutt);
                Pay(ref result, TrickType.TrickPutt, Gold(TrickType.TrickPutt), 0);
            }

            if (Vector2.Distance(ball.LastShotPosition, cup) > ChipInDistance)
            {
                RunState.RecordTrick(TrickType.ChipIn);
                Pay(ref result, TrickType.ChipIn, Gold(TrickType.ChipIn), 0);
            }
        }

        Clear();
        active = false;
        return result;
    }

    private static TrickType? Tier(int killCount)
    {
        if (killCount >= 4) return TrickType.CleanSweep;
        if (killCount == 3) return TrickType.Triple;
        if (killCount == 2) return TrickType.Double;
        return null;
    }

    private static Result NewResult() => new Result { Tricks = new List<TrickType>() };

    private void Pay(ref Result result, TrickType type, int gold, int xp)
    {
        result.Tricks.Add(type);
        if (gold > 0)
        {
            result.Gold += RunState.AddGold(gold, GoldSource.Tricks); // after Sponsor Deal
        }

        if (xp > 0 && experience != null)
        {
            experience.AddExperience(xp); // Quick Study applies
            result.Experience += xp;
        }
    }
}
