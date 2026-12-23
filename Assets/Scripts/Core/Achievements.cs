using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What an achievement unlocks: a blessing, a favor, a pro shop item or an ability.</summary>
public enum UnlockKind
{
    Blessing, // Key: the AbilityDefinition asset name (Resources/Blessings)
    Favor,    // Key: the FavorType name
    ShopItem, // Key: the ShopCatalog id (cosmetics and upgrade-board entries)
    Ability,  // Key: the SpaceItem name
}

public struct Unlock
{
    public UnlockKind Kind;
    public string Key;

    public Unlock(UnlockKind kind, string key)
    {
        Kind = kind;
        Key = key;
    }

    private SpaceItem Item => (SpaceItem)Enum.Parse(typeof(SpaceItem), Key);

    /// <summary>The name shown on the trophy case and the results screen ("Fireball", "Crown").</summary>
    public string Name
    {
        get
        {
            switch (Kind)
            {
                case UnlockKind.Blessing:
                    AbilityDefinition blessing = Achievements.FindBlessing(Key);
                    return blessing != null ? blessing.DisplayName : Key;
                case UnlockKind.Favor:
                    return Enum.TryParse(Key, out FavorType favor) ? Favors.Name(favor) : Key;
                case UnlockKind.Ability:
                    return SpaceItems.Name(Item);
                default:
                    ShopItem shopItem = ShopCatalog.Find(Key);
                    return shopItem != null ? shopItem.Name : Key;
            }
        }
    }

    /// <summary>"BLESSING", "FAVOR", "HAT", "UPGRADE"...</summary>
    public string KindLabel
    {
        get
        {
            switch (Kind)
            {
                case UnlockKind.Blessing: return "BLESSING";
                case UnlockKind.Favor: return "FAVOR";
                case UnlockKind.Ability: return "ABILITY";
                default:
                    ShopItem shopItem = ShopCatalog.Find(Key);
                    if (shopItem == null) return "SHOP ITEM";
                    switch (shopItem.Category)
                    {
                        case ShopCategory.Ball: return "BALL";
                        case ShopCategory.Hat: return "HAT";
                        case ShopCategory.Trail: return "TRAIL";
                        default: return "UPGRADE";
                    }
            }
        }
    }

    /// <summary>A 12x12 icon for the unlock (null if it has none).</summary>
    public Sprite Icon
    {
        get
        {
            switch (Kind)
            {
                case UnlockKind.Blessing:
                    AbilityDefinition blessing = Achievements.FindBlessing(Key);
                    return blessing != null ? blessing.Icon : null;
                case UnlockKind.Favor:
                    return CardStyle.FindIcon("Icon_" + Key);
                case UnlockKind.Ability:
                    return SpaceItems.Icon(Item);
                default:
                    ShopItem shopItem = ShopCatalog.Find(Key);
                    if (shopItem == null) return null;
                    switch (shopItem.Category)
                    {
                        case ShopCategory.Ball: return ShopArt.Get($"Skin_{shopItem.Art}_X0");
                        case ShopCategory.Hat: return ShopArt.Get("Hat_" + shopItem.Art);
                        case ShopCategory.Trail: return ShopArt.Get("TrailIcon_" + shopItem.Art);
                        default: return ShopArt.Get(shopItem.Art);
                    }
            }
        }
    }

    public Color Accent
    {
        get
        {
            switch (Kind)
            {
                case UnlockKind.Blessing:
                    AbilityDefinition blessing = Achievements.FindBlessing(Key);
                    return blessing != null ? AbilityDefinition.ElementColor(blessing.Element) : ChoiceScreen.Gold;
                case UnlockKind.Ability:
                    return SpaceItems.Accent(Item);
                case UnlockKind.Favor:
                    return Enum.TryParse(Key, out FavorType favor) ? Favors.Accent(favor) : ChoiceScreen.Gold;
                default:
                    ShopItem shopItem = ShopCatalog.Find(Key);
                    return shopItem != null ? shopItem.Accent : ChoiceScreen.Gold;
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
    public int Elites, Chests, Evolutions, Rounds, BonusRounds, Runs, GoldBanked, BossesBeaten;
    public int Eagles, FullPowerKills, Geese, MarshalsInTime, BankShots, Freezes, CleanHoles;
    /// <summary>A full round was finished at or under par, on any course.</summary>
    public bool ScratchRound;
    public readonly HashSet<BossKind> Bosses = new HashSet<BossKind>();
    // This run only.
    public int MostBlessings, ShackSpend, MostVoid, MostWeapons, RunEnemyBosses;

    public int EnemyBossKinds
    {
        get
        {
            int count = 0;
            foreach (BossKind kind in Bosses)
            {
                if (kind != BossKind.GolfCart) count++;
            }

            return count;
        }
    }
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
/// what a run does, and each unlocks something for later runs: blessings and favors
/// join their pools, and pro shop items go on sale. Anything no achievement lists is open from the
/// start. Earned achievements are saved straight away; the trophy case in the clubhouse lists them
/// all (locked ones as "???" with their hint).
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
        Make("tee_time", "Tee Time", "Sink your first hole", p => p.HolesSunk >= 1,
             new Unlock(UnlockKind.Favor, nameof(FavorType.SponsorDeal))),
        Make("ace", "Ace", "Sink a hole in one", p => p.HolesInOne >= 1),
        Make("big_game", "Big Game", "Beat an enemy boss", p => p.EnemyBossKinds >= 1,
             new Unlock(UnlockKind.Blessing, "BallLightning")),
        Make("cart_wrecker", "Cart Wrecker", "Wreck the Golf Cart", p => p.Bosses.Contains(BossKind.GolfCart),
             new Unlock(UnlockKind.Blessing, "Fireball")),
        Make("clean_sweep", "Clean Sweep", "Defeat 4 enemies with one shot", p => p.CleanSweeps >= 1,
             new Unlock(UnlockKind.Blessing, "Shuriken")),
        Counted("card_signed", "Card Signed", "Finish an 18-hole round", p => p.Rounds, 1,
                new Unlock(UnlockKind.Blessing, "Blizzard")),
        Counted("evolution", "Evolution", "Evolve a blessing", p => p.Evolutions, 1,
                new Unlock(UnlockKind.ShopItem, MetaUpgrades.HeadStart)),
        Make("full_house", "Full House", $"Own {BallAbilities.MaxBlessings} blessings in one run",
             p => p.MostBlessings >= BallAbilities.MaxBlessings,
             new Unlock(UnlockKind.Ability, nameof(SpaceItem.Block))),
        Make("big_spender", "Big Spender", "Spend 300 gold in shacks in one run", p => p.ShackSpend >= 300),
        Counted("treasure_hunter", "Treasure Hunter", "Open 10 chests", p => p.Chests, 10,
                new Unlock(UnlockKind.Favor, nameof(FavorType.LuckyTee)), new Unlock(UnlockKind.ShopItem, MetaUpgrades.Luck)),
        Counted("elite_hunter", "Elite Hunter", "Defeat 25 elite enemies", p => p.Elites, 25),
        Counted("birdie_watcher", "Birdie Watcher", "Sink 25 holes under par", p => p.UnderPar, 25,
                new Unlock(UnlockKind.Blessing, "Combustion")),
        Counted("trick_artist", "Trick Artist", "Land 50 trick shots", p => p.Tricks, 50),
        Counted("pinball_wizard", "Pinball Wizard", "Make 10 Pinball kills", p => p.Pinballs, 10),
        Counted("regular", "Regular", "Play 10 runs", p => p.Runs, 10,
                new Unlock(UnlockKind.Blessing, "StaticTrail")),
        Counted("groundskeeper", "Groundskeeper", "Defeat 500 enemies", p => p.Kills, 500,
                new Unlock(UnlockKind.Blessing, "FlyingSword")),
        Counted("royal_court", "Royal Court", "Beat all four enemy bosses", p => p.EnemyBossKinds, 4,
                new Unlock(UnlockKind.Blessing, "Smite")),
        Counted("overtime", "Overtime", "Finish the bonus holes", p => p.BonusRounds, 1,
                new Unlock(UnlockKind.ShopItem, "hat.crown")),
        Counted("chip_shot", "Chip Shot", "Make 10 Chip-ins", p => p.ChipIns, 10,
                new Unlock(UnlockKind.ShopItem, "trail.rainbow")),
        Counted("nest_egg", "Nest Egg", "Bank 5000 gold in total", p => p.GoldBanked, 5000,
                new Unlock(UnlockKind.ShopItem, "ball.gold")),
        Make("scratch_golfer", "Scratch Golfer", "Finish 18 holes at or under par", p => p.ScratchRound,
             new Unlock(UnlockKind.Ability, nameof(SpaceItem.DeepBreath))),
        Counted("eagle_eyed", "Eagle Eyed", "Sink 5 holes 2+ under par", p => p.Eagles, 5,
                new Unlock(UnlockKind.Ability, nameof(SpaceItem.Drop))),
        Counted("pure_strike", "Pure Strike", "25 kills with full-power shots", p => p.FullPowerKills, 25),
        Counted("goose_chase", "Goose Chase", "Defeat 50 geese", p => p.Geese, 50,
                new Unlock(UnlockKind.ShopItem, "hat.goose")),
        Counted("pace_of_play", "Pace of Play", "Beat 10 Marshals before they whistle", p => p.MarshalsInTime, 10,
                new Unlock(UnlockKind.ShopItem, "ball.stopwatch")),
        Make("into_the_void", "Into the Void", "Beat 3 enemy bosses in one run", p => p.RunEnemyBosses >= 3,
             new Unlock(UnlockKind.Blessing, "GravityWell"), new Unlock(UnlockKind.Blessing, "Hex")),
        Make("void_walker", "Void Walker", "Own 2 Void blessings at once", p => p.MostVoid >= 2,
             new Unlock(UnlockKind.Blessing, "Wormhole"), new Unlock(UnlockKind.Blessing, "BlackHole")),
        Counted("cold_front", "Cold Front", "Freeze 200 enemies", p => p.Freezes, 200,
                new Unlock(UnlockKind.Blessing, "ColdSnap"), new Unlock(UnlockKind.Blessing, "Frostbite")),
        Counted("live_current", "Live Current", "Make 50 Bank Shot kills", p => p.BankShots, 50,
                new Unlock(UnlockKind.Blessing, "TeslaCoil"), new Unlock(UnlockKind.Blessing, "Overcharge")),
        Counted("guardian", "Guardian", "Finish 10 holes unhurt", p => p.CleanHoles, 10,
                new Unlock(UnlockKind.Blessing, "GuardianAngel")),
        Make("armoury", "Armoury", "Own 3 Weapon blessings at once", p => p.MostWeapons >= 3,
             new Unlock(UnlockKind.Blessing, "Caltrops")),
    };

    private static readonly List<Achievement> earnedThisRun = new List<Achievement>();
    private static Dictionary<string, Achievement> lockedBy;

    /// <summary>Everything earned since the run started (the results screen lists them).</summary>
    public static IReadOnlyList<Achievement> EarnedThisRun => earnedThisRun;

    public static int EarnedCount
    {
        get
        {
            int count = 0;
            foreach (Achievement achievement in All)
            {
                if (achievement.IsEarned) count++;
            }

            return count;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        earnedThisRun.Clear();
        lockedBy = null;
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

    private static string KeyOf(UnlockKind kind, string key) => $"{kind}:{key}";

    /// <summary>The achievement that unlocks <paramref name="key"/>, or null if it's open from the start.</summary>
    public static Achievement LockedBy(UnlockKind kind, string key)
    {
        if (lockedBy == null)
        {
            lockedBy = new Dictionary<string, Achievement>();
            foreach (Achievement achievement in All)
            {
                foreach (Unlock unlock in achievement.Unlocks)
                {
                    lockedBy[KeyOf(unlock.Kind, unlock.Key)] = achievement;
                }
            }
        }

        return lockedBy.TryGetValue(KeyOf(kind, key), out Achievement found) ? found : null;
    }

    public static bool IsLocked(UnlockKind kind, string key)
    {
        Achievement achievement = LockedBy(kind, key);
        return achievement != null && !achievement.IsEarned;
    }

    /// <summary>Winter blessings also wait for the Glacier. Ice Pick and Absolute Zero need one owned, so they wait too.</summary>
    public static bool IsUnlocked(AbilityDefinition blessing) => blessing != null && !IsLocked(UnlockKind.Blessing, blessing.name)
        && (blessing.Element != BlessingElement.Winter || Courses.IsUnlocked(Courses.Find("Glacier")));

    public static bool IsUnlocked(SpaceItem ability) => !IsLocked(UnlockKind.Ability, ability.ToString());
    public static bool IsUnlocked(FavorType favor) => !IsLocked(UnlockKind.Favor, favor.ToString());

    /// <summary>
    /// A pro shop item that can't be bought yet. Anything already owned (or levelled) stays open, so
    /// nothing bought before achievements existed is taken away.
    /// </summary>
    public static bool IsLocked(ShopItem item)
    {
        if (item == null || item.IsDefault || ShopCatalog.Level(item) > 0 || (!item.IsUpgrade && SaveData.Owns(item.Id)))
        {
            return false;
        }

        return IsLocked(UnlockKind.ShopItem, item.Id);
    }

    public static AbilityDefinition FindBlessing(string assetName)
    {
        foreach (AbilityDefinition blessing in AbilityLibrary.All)
        {
            if (blessing.name == assetName)
            {
                return blessing;
            }
        }

        return null;
    }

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
            BossesBeaten = life.bossesBeaten,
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

        foreach (BossKind kind in RunState.BossesBeaten)
        {
            if (kind != BossKind.GolfCart) p.RunEnemyBosses++;
        }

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
            p.BossesBeaten += run.bossesBeaten;
            p.Eagles += run.eagles;
            p.FullPowerKills += run.fullPowerKills;
            p.Geese += run.geese;
            p.MarshalsInTime += run.marshalsInTime;
            p.BankShots += run.bankShots;
            p.Freezes += run.freezes;
            p.CleanHoles += run.cleanHoles;
            p.ScratchRound |= RunState.RoundComplete && RunState.RoundToPar <= 0;
            foreach (BossKind kind in RunState.BossesBeaten)
            {
                p.Bosses.Add(kind);
            }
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
            bonusRounds = ending == RunState.Ending.BonusFinished ? 1 : 0,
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

        foreach (BossKind kind in RunState.BossesBeaten)
        {
            run.bossKinds.Add(kind.ToString());
        }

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

        foreach (Achievement achievement in All)
        {
            if (!achievement.IsEarned && achievement.Met(progress))
            {
                earned.Add(achievement);
            }
        }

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

    /// <summary>"NEW: FIREBALL" or "NEW: LUCKY TEE + LUCK" (empty if it unlocks nothing).</summary>
    public static string UnlockLine(Achievement achievement)
    {
        if (achievement.Unlocks.Length == 0)
        {
            return "";
        }

        List<string> names = new List<string>();
        foreach (Unlock unlock in achievement.Unlocks)
        {
            names.Add(unlock.Name.ToUpperInvariant());
        }

        return "NEW: " + string.Join(" + ", names);
    }
}
