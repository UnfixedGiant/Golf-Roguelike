using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// A look an achievement puts on sale in the pro shop. Only looks: courses open what makes a run stronger (UnlockStages).
/// </summary>
public struct Unlock
{
    private readonly string id;

    public Unlock(string shopId)
    {
        id = shopId;
    }

    public ShopItem Item => ShopCatalog.Find(id);
    public string Id => id;

    /// <summary>The name shown on the trophy case and the results screen ("Crown").</summary>
    public string Name => Item.Name;

    /// <summary>"BALL", "HAT" or "TRAIL".</summary>
    public string KindLabel => Item.Category.ToString().ToUpperInvariant();

    public Color Accent => Item.Accent;

    public Sprite Icon
    {
        get
        {
            switch (Item.Category)
            {
                case ShopCategory.Ball: return ShopArt.Get($"Skin_{Item.Art}_X0");
                case ShopCategory.Hat: return ShopArt.Get("Hat_" + Item.Art);
                default: return ShopArt.Get("TrailIcon_" + Item.Art);
            }
        }
    }
}

/// <summary>
/// What achievements are checked against: lifetime totals from SaveData, plus (during a run) what
/// this run has done so far, and a few things that only count within one run.
/// </summary>
public class AchievementProgress
{
    public int Kills, HolesSunk, HolesInOne, UnderPar, Tricks, CleanSweeps, Pinballs, ChipIns;
    public int Elites, Chests, Evolutions, Rounds, BonusRounds, Runs, GoldBanked;
    public int Eagles, FullPowerKills, Geese, MarshalsInTime, BankShots, Freezes, CleanHoles;
    /// <summary>A full round was finished at or under par, on any course.</summary>
    public bool ScratchRound;
    public readonly HashSet<BossKind> Bosses = new HashSet<BossKind>();
    // This run only.
    public int MostBlessings, ShackSpend, MostVoid, MostWeapons, RunEnemyBosses;

    public int EnemyBossKinds => Bosses.Count(kind => !BossCatalog.IsCourseBoss(kind));
}

/// <summary>One achievement: a hint for how to earn it, and what it unlocks.</summary>
public class Achievement
{
    /// <summary>Save id: never rename one that has shipped.</summary>
    public string Id;
    public string Name;
    /// <summary>How to earn it, shown on the trophy case even while it's locked (fits one line of about 36 characters).</summary>
    public string Hint;
    public Func<AchievementProgress, bool> Met;
    /// <summary>For counting achievements: progress towards <see cref="Goal"/> (null otherwise).</summary>
    public Func<AchievementProgress, int> Count;
    public int Goal;
    public Unlock[] Unlocks = new Unlock[0];

    public bool IsEarned => SaveData.HasAchievement(Id);
    public bool IsNew => SaveData.IsUnseen(Id);
}

/// <summary>
/// The achievement catalogue. Achievements are earned from lifetime totals (SaveData) and
/// what a run does, and some put a look on sale in the pro shop. Everything that makes a run stronger is
/// opened by courses instead (UnlockStages, and CourseDefinition.elements for blessings). Earned achievements
/// are saved straight away; the trophy case in the clubhouse lists them all (locked ones as "???" with their hint).
///
/// When they're checked:
///  - after every sunk hole (HoleManager: a TROPHY callout), against lifetime totals plus the run so far
///  - when a run ends (GameSession.FinishRun banks the run's totals first); the results screen then
///    lists everything the run earned (EarnedThisRun)
///  - when the clubhouse loads, so totals carried over from an older save count too
/// </summary>
public static class Achievements
{
    public static readonly Achievement[] All =
    {
        Make("tee_time", "Tee Time", "Sink your first hole", p => p.HolesSunk >= 1),
        Make("ace", "Ace", "Sink a hole in one", p => p.HolesInOne >= 1,
             new Unlock("ball.ace")),
        Make("big_game", "Big Game", "Beat an enemy boss", p => p.EnemyBossKinds >= 1),
        Make("cart_wrecker", "Cart Wrecker", "Wreck the Golf Cart", p => p.Bosses.Contains(BossKind.GolfCart)),
        Make("clean_sweep", "Clean Sweep", "Defeat 4 enemies with one shot", p => p.CleanSweeps >= 1),
        Counted("card_signed", "Card Signed", "Finish an 18-hole round", p => p.Rounds, 1),
        Counted("evolution", "Evolution", "Evolve a blessing", p => p.Evolutions, 1),
        Make("full_house", "Full House", $"Own {BallAbilities.MaxBlessings} blessings in one run",
             p => p.MostBlessings >= BallAbilities.MaxBlessings),
        Make("big_spender", "Big Spender", "Spend 300 gold in shacks in one run", p => p.ShackSpend >= 300),
        Counted("treasure_hunter", "Treasure Hunter", "Open 10 chests", p => p.Chests, 10),
        Counted("elite_hunter", "Elite Hunter", "Defeat 25 elite enemies", p => p.Elites, 25),
        Counted("birdie_watcher", "Birdie Watcher", "Sink 25 holes under par", p => p.UnderPar, 25),
        Counted("trick_artist", "Trick Artist", "Land 50 trick shots", p => p.Tricks, 50),
        Counted("pinball_wizard", "Pinball Wizard", "Make 10 Pinball kills", p => p.Pinballs, 10),
        Counted("regular", "Regular", "Play 10 runs", p => p.Runs, 10),
        Counted("groundskeeper", "Groundskeeper", "Defeat 500 enemies", p => p.Kills, 500),
        Counted("royal_court", "Royal Court", "Beat 4 different enemy bosses", p => p.EnemyBossKinds, 4),
        Counted("overtime", "Overtime", "Sink hole 24 in one run", p => p.BonusRounds, 1,
                new Unlock("hat.crown")),
        Counted("chip_shot", "Chip Shot", "Make 10 Chip-ins", p => p.ChipIns, 10,
                new Unlock("trail.rainbow")),
        Counted("nest_egg", "Nest Egg", "Bank 5000 gold in total", p => p.GoldBanked, 5000,
                new Unlock("ball.gold")),
        Make("scratch_golfer", "Scratch Golfer", "Finish 18 holes at or under par", p => p.ScratchRound),
        Counted("eagle_eyed", "Eagle Eyed", "Sink 5 holes 2+ under par", p => p.Eagles, 5),
        Counted("pure_strike", "Pure Strike", "25 kills with full-power shots", p => p.FullPowerKills, 25),
        Counted("goose_chase", "Goose Chase", "Defeat 50 geese", p => p.Geese, 50,
                new Unlock("hat.goose")),
        Counted("pace_of_play", "Pace of Play", "Beat 10 Marshals before they whistle", p => p.MarshalsInTime, 10,
                new Unlock("ball.stopwatch")),
        Make("into_the_void", "Into the Void", "Beat 3 enemy bosses in one run", p => p.RunEnemyBosses >= 3),
        Make("void_walker", "Void Walker", "Own 2 Void blessings at once", p => p.MostVoid >= 2),
        Counted("cold_front", "Cold Front", "Freeze 200 enemies", p => p.Freezes, 200),
        Counted("live_current", "Live Current", "Make 50 Bank Shot kills", p => p.BankShots, 50),
        Counted("guardian", "Guardian", "Finish 10 holes unhurt", p => p.CleanHoles, 10),
        Make("armoury", "Armoury", "Own 3 Weapon blessings at once", p => p.MostWeapons >= 3),
    };

    private static readonly List<Achievement> earnedThisRun = new List<Achievement>();

    /// <summary>Everything earned since the run started (the results screen lists them).</summary>
    public static IReadOnlyList<Achievement> EarnedThisRun => earnedThisRun;

    public static int EarnedCount => All.Count(achievement => achievement.IsEarned);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        earnedThisRun.Clear();
    }

    /// <summary>A new run starts (GameSession.StartCourse).</summary>
    public static void BeginRun()
    {
        earnedThisRun.Clear();
    }

    private static Achievement Make(string id, string name, string hint, Func<AchievementProgress, bool> met, params Unlock[] unlocks)
    {
        return new Achievement { Id = id, Name = name, Hint = hint, Met = met, Unlocks = unlocks };
    }

    private static Achievement Counted(string id, string name, string hint, Func<AchievementProgress, int> count, int goal,
                                       params Unlock[] unlocks)
    {
        return new Achievement
        {
            Id = id, Name = name, Hint = hint, Met = p => count(p) >= goal, Count = goal > 1 ? count : null, Goal = goal,
            Unlocks = unlocks,
        };
    }

    // ------------------------------------------------------------------ locks

    /// <summary>The achievement that puts a pro shop item on sale, or null (ShopCatalog.LockHint).</summary>
    public static Achievement LockedBy(string shopId) => Array.Find(All, a => Array.Exists(a.Unlocks, unlock => unlock.Id == shopId));

    /// <summary>
    /// A blessing waits for the course that opens its element (Winter: the Glacier). What needs one owned
    /// (Ice Pick, Absolute Zero) waits with it.
    /// </summary>
    public static bool IsUnlocked(AbilityDefinition blessing) => blessing != null
        && Courses.All.All(course => Courses.IsUnlocked(course) || !course.elements.Contains(blessing.Element));

    // ------------------------------------------------------------------ checking

    /// <summary>
    /// Lifetime totals, plus the run so far when <paramref name="addRun"/> (during a run; once the run
    /// is banked its totals are already in SaveData). The one-run stats always come from RunState.
    /// </summary>
    public static AchievementProgress Progress(bool addRun)
    {
        SaveData.Lifetime life = SaveData.Totals;
        AchievementProgress p = new AchievementProgress
        {
            Kills = life.kills,
            HolesSunk = life.holesSunk,
            HolesInOne = life.holesInOne,
            UnderPar = life.underPar,
            Tricks = life.tricks,
            CleanSweeps = life.cleanSweeps,
            Pinballs = life.pinballs,
            ChipIns = life.chipIns,
            Elites = life.elites,
            Chests = life.chests,
            Evolutions = life.evolutions,
            Rounds = life.rounds,
            BonusRounds = life.bonusRounds,
            Runs = SaveData.RunsPlayed,
            GoldBanked = life.goldBanked,
            Eagles = life.eagles,
            FullPowerKills = life.fullPowerKills,
            Geese = life.geese,
            MarshalsInTime = life.marshalsInTime,
            BankShots = life.bankShots,
            Freezes = life.freezes,
            CleanHoles = life.cleanHoles,
            ScratchRound = SaveData.BestRoundToPar <= 0,
            MostBlessings = RunState.MostBlessings,
            ShackSpend = RunState.GoldSpent,
            MostVoid = RunState.MostVoid,
            MostWeapons = RunState.MostWeapons,
        };

        p.RunEnemyBosses += RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind));

        foreach (string boss in life.bossKinds)
        {
            if (Enum.TryParse(boss, out BossKind kind))
            {
                p.Bosses.Add(kind);
            }
        }

        if (addRun && GameSession.InRun)
        {
            SaveData.Lifetime run = RunTotals(null);
            p.Kills += run.kills;
            p.HolesSunk += run.holesSunk;
            p.HolesInOne += run.holesInOne;
            p.UnderPar += run.underPar;
            p.Tricks += run.tricks;
            p.CleanSweeps += run.cleanSweeps;
            p.Pinballs += run.pinballs;
            p.ChipIns += run.chipIns;
            p.Elites += run.elites;
            p.Chests += run.chests;
            p.Evolutions += run.evolutions;
            p.Rounds += run.rounds;
            p.BonusRounds += run.bonusRounds;
            p.Eagles += run.eagles;
            p.FullPowerKills += run.fullPowerKills;
            p.Geese += run.geese;
            p.MarshalsInTime += run.marshalsInTime;
            p.BankShots += run.bankShots;
            p.Freezes += run.freezes;
            p.CleanHoles += run.cleanHoles;
            p.ScratchRound |= RunState.RoundComplete && RunState.RoundToPar <= 0;
            p.Bosses.UnionWith(RunState.BossesBeaten);
        }

        return p;
    }

    /// <summary>This run's contribution to the lifetime totals (gold and runs are banked by SaveData.BankRun).</summary>
    public static SaveData.Lifetime RunTotals(RunState.Ending? ending)
    {
        SaveData.Lifetime run = new SaveData.Lifetime
        {
            kills = RunState.Kills,
            holesSunk = RunState.HolesPlayed,
            tricks = RunState.TrickShots,
            cleanSweeps = RunState.TrickCount(TrickType.CleanSweep),
            pinballs = RunState.TrickCount(TrickType.Pinball),
            chipIns = RunState.TrickCount(TrickType.ChipIn),
            elites = RunState.ElitesKilled,
            chests = RunState.ChestsOpened,
            evolutions = RunState.Evolutions,
            rounds = RunState.RoundComplete ? 1 : 0,
            bonusRounds = RunState.HolesPlayed >= 24 ? 1 : 0,
            bossesBeaten = RunState.BossesBeaten.Count,
            fullPowerKills = RunState.FullPowerKills,
            geese = RunState.GeeseKilled,
            marshalsInTime = RunState.MarshalsInTime,
            bankShots = RunState.TrickCount(TrickType.BankShot),
            freezes = RunState.Freezes,
            cleanHoles = RunState.CleanHoles,
        };

        foreach (RunState.HoleScore hole in RunState.Holes)
        {
            if (hole.Strokes == 1) run.holesInOne++;
            if (hole.Strokes < hole.Par) run.underPar++;
            if (hole.Strokes <= hole.Par - 2) run.eagles++;
        }

        run.bossKinds.AddRange(RunState.BossesBeaten.Select(kind => kind.ToString()));

        return run;
    }

    /// <summary>Mid-run check (after each sunk hole): returns what was just earned, already saved.</summary>
    public static List<Achievement> CheckDuringRun() => Check(Progress(true));

    /// <summary>
    /// The run is over: add its totals to the lifetime ones and check everything. Called once by
    /// GameSession.FinishRun, after the run's gold is banked.
    /// </summary>
    public static List<Achievement> CompleteRun(RunState.Ending ending)
    {
        SaveData.AddToTotals(RunTotals(ending));
        return Check(Progress(false));
    }

    /// <summary>Outside a run (the clubhouse): totals carried over from an older save may already qualify.</summary>
    public static List<Achievement> CheckOutsideRun() => Check(Progress(false));

    private static List<Achievement> Check(AchievementProgress progress)
    {
        List<Achievement> earned = new List<Achievement>();
        if (BossTest.Active)
        {
            return earned; // a dev test run (Golf > Test Boss) earns nothing
        }

        earned.AddRange(All.Where(achievement => !achievement.IsEarned && achievement.Met(progress)));

        if (earned.Count > 0)
        {
            List<string> ids = earned.ConvertAll(a => a.Id);
            SaveData.GrantAchievements(ids);
            if (GameSession.InRun)
            {
                earnedThisRun.AddRange(earned);
            }
        }

        return earned;
    }

    /// <summary>"NEW: CROWN" (empty if it unlocks nothing).</summary>
    public static string UnlockLine(Achievement achievement)
    {
        if (achievement.Unlocks.Length == 0)
        {
            return "";
        }

        return "NEW: " + string.Join(" + ", achievement.Unlocks.Select(unlock => unlock.Name.ToUpperInvariant()));
    }
}
