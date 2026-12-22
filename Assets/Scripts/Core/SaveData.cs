using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Progress kept between runs, saved as JSON in Application.persistentDataPath/save.json.
/// Every finished (or abandoned / knocked-out) run banks its gold here; the clubhouse shop
/// spends it on cosmetics (owned + equipped per slot) and permanent upgrades (a level each).
/// Item ids come from ShopCatalog. It also keeps the run history (the last HistoryLength runs)
/// and each course's best score, shown on the clubhouse scoreboard, plus lifetime totals and the
/// achievements they earned (Achievements; version 4), and the equipped Space item (SpaceItems) and club (Clubs).
/// Version 5 (PLAN.md 9a) adds the unlocked courses and each course's fastest round.
/// </summary>
public static class SaveData
{
    private const string FileName = "save.json";
    public const int HistoryLength = 20;

    /// <summary>One finished run, for the clubhouse scoreboard.</summary>
    [Serializable]
    public class RunRecord
    {
        public string course = "";
        public int holes;        // holes sunk
        public int endHole;      // the hole it ended on (or the last one sunk, when finished)
        public int strokes;
        public int par;
        public int gold;
        public int ending;       // RunState.Ending
        public int level;
        public int kills;
        public int tricks;
        public bool roundComplete;
        public int roundToPar;   // over holes 1-18, when roundComplete
        public float roundSeconds; // play time over holes 1-18, when roundComplete (version 5; 0 before)

        public int ToPar => strokes - par;
        public RunState.Ending Ending => (RunState.Ending)ending;
    }

    /// <summary>A course's records: the best score over a full round, and the furthest hole reached.</summary>
    [Serializable]
    public class CourseBest
    {
        public string course = "";
        public bool hasRound;    // a full 18-hole round was finished at least once
        public int bestToPar;    // the best of those rounds
        public int furthestHole;
        public float fastestRound; // seconds; 0 = no timed round yet (version 5)
    }

    /// <summary>Lifetime totals over every run, for achievements (version 4).</summary>
    [Serializable]
    public class Lifetime
    {
        public int kills;
        public int holesSunk;
        public int holesInOne;
        public int underPar;      // holes sunk under par
        public int tricks;
        public int cleanSweeps;
        public int pinballs;
        public int chipIns;
        public int elites;
        public int chests;
        public int evolutions;
        public int rounds;        // 18-hole rounds finished
        public int bonusRounds;   // bonus holes finished
        public int goldBanked;
        public int bossesBeaten;
        public int eagles;        // holes sunk two or more under par (Phase 11; 0 in older saves)
        public int fullPowerKills; // ball kills on full-power shots (Phase 11; 0 in older saves)
        public int geese;         // these two: Phase 10, 0 in older saves
        public int marshalsInTime;
        public int bankShots;     // these three: Phase 11, 0 in older saves
        public int freezes;
        public int cleanHoles;    // holes finished without taking damage
        public List<string> bossKinds = new List<string>(); // BossKind names beaten at least once
    }

    [Serializable]
    private class ItemLevel
    {
        public string id;
        public int level;
    }

    [Serializable]
    private class Data
    {
        public int version = 5;
        public int gold;
        public int runsPlayed;
        // Version 2: the pro shop. Older saves load with these empty.
        public List<string> owned = new List<string>();
        public List<ItemLevel> upgrades = new List<ItemLevel>();
        public string ball = "";
        public string hat = "";
        public string trail = "";
        // Version 3: run history (newest first) and best scores.
        public List<RunRecord> history = new List<RunRecord>();
        public List<CourseBest> bests = new List<CourseBest>();
        // Version 4: lifetime totals and achievements (earned ids; unseen = not yet looked at in the trophy case).
        public Lifetime lifetime = new Lifetime();
        public List<string> achievements = new List<string>();
        public List<string> unseen = new List<string>();
        // The Space item (SpaceItems; "" = Bump). Added without a version bump: older saves load it empty.
        public string spaceItem = "";
        // The club's shop id (Clubs; "" = the Putter). Added the same way.
        public string club = "";
        // Version 5: course ids unlocked (the first course is always open: CourseDefinition.openFromStart),
        // and those not yet shown in the clubhouse (its gate lowers with a banner).
        public List<string> courses = new List<string>();
        public List<string> newCourses = new List<string>();
    }

    private static Data data;

    public static event Action<int> OnGoldChanged;

    public static int Gold => Current.gold;
    public static int RunsPlayed => Current.runsPlayed;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    private static Data Current
    {
        get
        {
            if (data == null)
            {
                data = Load();
            }

            return data;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        data = null;
        OnGoldChanged = null;
        OnShopChanged = null;
    }

    /// <summary>
    /// A run ended: add its gold to the bank, count it and (with a record) add it to the history and
    /// the course's bests. Returns true if it set a new best score for a full round on its course.
    /// </summary>
    public static bool BankRun(int gold, RunRecord record = null)
    {
        Current.gold += Mathf.Max(0, gold);
        Current.lifetime.goldBanked += Mathf.Max(0, gold);
        Current.runsPlayed++;
        bool newBest = false;
        if (record != null)
        {
            Current.history.Insert(0, record);
            if (Current.history.Count > HistoryLength)
            {
                Current.history.RemoveRange(HistoryLength, Current.history.Count - HistoryLength);
            }

            CourseBest best = Current.bests.Find(b => b.course == record.course);
            if (best == null)
            {
                best = new CourseBest { course = record.course };
                Current.bests.Add(best);
            }

            best.furthestHole = Mathf.Max(best.furthestHole, record.endHole);
            if (record.roundComplete && (!best.hasRound || record.roundToPar < best.bestToPar))
            {
                newBest = true;
                best.hasRound = true;
                best.bestToPar = record.roundToPar;
            }

            if (record.roundComplete && record.roundSeconds > 0f && (best.fastestRound <= 0f || record.roundSeconds < best.fastestRound))
            {
                best.fastestRound = record.roundSeconds;
            }
        }

        Save();
        OnGoldChanged?.Invoke(Current.gold);
        return newBest;
    }

    /// <summary>The last HistoryLength runs, newest first.</summary>
    public static IReadOnlyList<RunRecord> History => Current.history;

    /// <summary>A course's records, or null if it has never been played.</summary>
    public static CourseBest BestFor(string course)
    {
        return Current.bests.Find(b => b.course == course);
    }

    /// <summary>The best score to par over a full round on any course, or null if none was finished yet.</summary>
    public static int? BestRoundToPar
    {
        get
        {
            int? lowest = null;
            foreach (CourseBest best in Current.bests)
            {
                if (best.hasRound && (lowest == null || best.bestToPar < lowest.Value))
                {
                    lowest = best.bestToPar;
                }
            }

            return lowest;
        }
    }

    /// <summary>Spend banked gold (the shop). False, and nothing spent, if there isn't enough.</summary>
    public static bool TrySpend(int amount)
    {
        if (amount < 0 || Current.gold < amount)
        {
            return false;
        }

        Current.gold -= amount;
        Save();
        OnGoldChanged?.Invoke(Current.gold);
        return true;
    }

    // ------------------------------------------------------------------ courses

    public static bool IsCourseUnlocked(string id) => !string.IsNullOrEmpty(id) && Current.courses.Contains(id);

    /// <summary>Unlocked since the clubhouse last showed it (its gate lowers with a banner).</summary>
    public static bool IsCourseNew(string id) => Current.newCourses.Contains(id);

    /// <summary>
    /// Unlock a course (finishing a round on the course before it). Saved with the next write
    /// (GameSession.FinishRun banks the run straight after). False if it was already open.
    /// </summary>
    public static bool UnlockCourse(string id)
    {
        if (string.IsNullOrEmpty(id) || Current.courses.Contains(id))
        {
            return false;
        }

        Current.courses.Add(id);
        Current.newCourses.Add(id);
        return true;
    }

    /// <summary>The clubhouse showed a course's unlock.</summary>
    public static void MarkCourseSeen(string id)
    {
        if (Current.newCourses.Remove(id))
        {
            Save();
        }
    }

    // ------------------------------------------------------------------ lifetime totals and achievements

    /// <summary>Lifetime totals (read only: add to them with AddToTotals).</summary>
    public static Lifetime Totals => Current.lifetime;

    /// <summary>Add a finished run's totals (Achievements.CompleteRun). Gold and runs are counted by BankRun.</summary>
    public static void AddToTotals(Lifetime run)
    {
        Lifetime life = Current.lifetime;
        life.kills += run.kills;
        life.holesSunk += run.holesSunk;
        life.holesInOne += run.holesInOne;
        life.underPar += run.underPar;
        life.tricks += run.tricks;
        life.cleanSweeps += run.cleanSweeps;
        life.pinballs += run.pinballs;
        life.chipIns += run.chipIns;
        life.elites += run.elites;
        life.chests += run.chests;
        life.evolutions += run.evolutions;
        life.rounds += run.rounds;
        life.bonusRounds += run.bonusRounds;
        life.bossesBeaten += run.bossesBeaten;
        life.eagles += run.eagles;
        life.fullPowerKills += run.fullPowerKills;
        life.geese += run.geese;
        life.marshalsInTime += run.marshalsInTime;
        life.bankShots += run.bankShots;
        life.freezes += run.freezes;
        life.cleanHoles += run.cleanHoles;
        foreach (string boss in run.bossKinds)
        {
            if (!life.bossKinds.Contains(boss))
            {
                life.bossKinds.Add(boss);
            }
        }

        Save();
    }

    public static bool HasAchievement(string id) => Current.achievements.Contains(id);
    public static bool IsUnseen(string id) => Current.unseen.Contains(id);
    public static int UnseenCount => Current.unseen.Count;

    /// <summary>Earn achievements (new ones are also marked unseen for the trophy case), in one save.</summary>
    public static void GrantAchievements(IList<string> ids)
    {
        bool changed = false;
        foreach (string id in ids)
        {
            if (!Current.achievements.Contains(id))
            {
                Current.achievements.Add(id);
                Current.unseen.Add(id);
                changed = true;
            }
        }

        if (changed)
        {
            Save();
        }
    }

    /// <summary>The trophy case was looked at: nothing is new any more.</summary>
    public static void MarkAchievementsSeen()
    {
        if (Current.unseen.Count == 0)
        {
            return;
        }

        Current.unseen.Clear();
        Save();
    }

    // ------------------------------------------------------------------ pro shop

    /// <summary>Fired after a cosmetic is equipped or an upgrade bought, so the ball can re-dress.</summary>
    public static event Action OnShopChanged;

    public static bool Owns(string id)
    {
        return !string.IsNullOrEmpty(id) && Current.owned.Contains(id);
    }

    public static int UpgradeLevel(string id)
    {
        foreach (ItemLevel entry in Current.upgrades)
        {
            if (entry.id == id)
            {
                return entry.level;
            }
        }

        return 0;
    }

    /// <summary>The Space item's name (SpaceItems.Equipped reads and writes it; "" = the default, Bump).</summary>
    public static string SpaceItem
    {
        get => Current.spaceItem ?? "";
        set
        {
            Current.spaceItem = value ?? "";
            Save();
        }
    }

    /// <summary>The id equipped in a cosmetic or club slot ("" = the default).</summary>
    public static string Equipped(ShopCategory slot)
    {
        switch (slot)
        {
            case ShopCategory.Ball: return Current.ball;
            case ShopCategory.Hat: return Current.hat;
            case ShopCategory.Trail: return Current.trail;
            case ShopCategory.Club: return Current.club;
            default: return "";
        }
    }

    public static void Equip(ShopCategory slot, string id)
    {
        id = id ?? "";
        switch (slot)
        {
            case ShopCategory.Ball: Current.ball = id; break;
            case ShopCategory.Hat: Current.hat = id; break;
            case ShopCategory.Trail: Current.trail = id; break;
            case ShopCategory.Club: Current.club = id; break;
            default: return;
        }

        Save();
        OnShopChanged?.Invoke();
    }

    /// <summary>
    /// Buy a cosmetic (owned from now on) or the next level of an upgrade, in one save.
    /// False, and nothing changes, if there isn't enough gold.
    /// </summary>
    public static bool TryPurchase(string id, int price, bool isUpgrade)
    {
        if (string.IsNullOrEmpty(id) || price < 0 || Current.gold < price)
        {
            return false;
        }

        Current.gold -= price;
        if (isUpgrade)
        {
            ItemLevel entry = Current.upgrades.Find(e => e.id == id);
            if (entry == null)
            {
                entry = new ItemLevel { id = id };
                Current.upgrades.Add(entry);
            }

            entry.level++;
        }
        else if (!Current.owned.Contains(id))
        {
            Current.owned.Add(id);
        }

        Save();
        OnGoldChanged?.Invoke(Current.gold);
        OnShopChanged?.Invoke();
        return true;
    }

    /// <summary>Clear the levels of <paramref name="ids"/> and bank <paramref name="gold"/>, in one save (Refund All).</summary>
    public static void RefundUpgrades(IList<string> ids, int gold)
    {
        Current.upgrades.RemoveAll(e => ids.Contains(e.id));
        Current.gold += Mathf.Max(0, gold);
        Save();
        OnGoldChanged?.Invoke(Current.gold);
        OnShopChanged?.Invoke();
    }

    // ------------------------------------------------------------------ file

    private static Data Load()
    {
        string path = FilePath;
        if (!File.Exists(path))
        {
            return new Data();
        }

        try
        {
            Data loaded = JsonUtility.FromJson<Data>(File.ReadAllText(path));
            if (loaded != null)
            {
                loaded.owned = loaded.owned ?? new List<string>();
                loaded.upgrades = loaded.upgrades ?? new List<ItemLevel>();
                loaded.ball = loaded.ball ?? "";
                loaded.hat = loaded.hat ?? "";
                loaded.trail = loaded.trail ?? "";
                loaded.history = loaded.history ?? new List<RunRecord>();
                loaded.bests = loaded.bests ?? new List<CourseBest>();
                loaded.achievements = loaded.achievements ?? new List<string>();
                loaded.unseen = loaded.unseen ?? new List<string>();
                if (loaded.lifetime == null || loaded.version < 4)
                {
                    loaded.lifetime = SeedTotals(loaded);
                }

                loaded.lifetime.bossKinds = loaded.lifetime.bossKinds ?? new List<string>();
                loaded.courses = loaded.courses ?? new List<string>();
                loaded.newCourses = loaded.newCourses ?? new List<string>();
                if (loaded.version < 5)
                {
                    UnlockFromBests(loaded);
                }

                loaded.version = 5;
                return loaded;
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveData: could not read {path} ({e.Message}). Starting fresh; the old file is kept as {FileName}.bak.");
        }

        // Unreadable: keep a copy so a bad save never silently wipes progress.
        try
        {
            File.Copy(path, path + ".bak", true);
        }
        catch (Exception)
        {
            // best effort
        }

        return new Data();
    }

    /// <summary>
    /// A save from before version 4 has no lifetime totals: start them from the run history (its last
    /// HistoryLength runs), so earlier play still counts towards achievements.
    /// </summary>
    private static Lifetime SeedTotals(Data old)
    {
        Lifetime life = new Lifetime();
        foreach (RunRecord run in old.history ?? new List<RunRecord>())
        {
            life.kills += run.kills;
            life.holesSunk += run.holes;
            life.tricks += run.tricks;
            life.goldBanked += run.gold;
            if (run.roundComplete) life.rounds++;
            if (run.Ending == RunState.Ending.BonusFinished) life.bonusRounds++;
        }

        return life;
    }

    /// <summary>
    /// A save from before version 5 has no course unlocks: a course whose round was already finished
    /// unlocks the course it names (Forest: the Glacier), shown as new on the next clubhouse visit.
    /// </summary>
    private static void UnlockFromBests(Data old)
    {
        foreach (CourseBest best in old.bests)
        {
            CourseDefinition course = best != null && best.hasRound ? Courses.Find(best.course) : null;
            if (course != null && !string.IsNullOrEmpty(course.unlocks) && !old.courses.Contains(course.unlocks))
            {
                old.courses.Add(course.unlocks);
                old.newCourses.Add(course.unlocks);
            }
        }
    }

    private static void Save()
    {
        string path = FilePath;
        string temp = path + ".tmp";
        try
        {
            // Write to a temp file first so a crash mid-write can't corrupt the save.
            File.WriteAllText(temp, JsonUtility.ToJson(Current, true));
            File.Copy(temp, path, true);
            File.Delete(temp);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SaveData: could not write {path} ({e.Message}).");
        }
    }
}
