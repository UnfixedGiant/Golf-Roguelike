using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What paid gold (the breakdown logged at the end of a run).</summary>
public enum GoldSource { Holes, Rooms, SideRooms, Bosses, Chests, Tricks, Other }

/// <summary>
/// State for the current run (gold, scoring, favors, stats). Reset when a new run starts.
/// The clubhouse shop banks gold between runs (SaveData).
///
/// Run stats feed the results screen's scorecard (Holes), its damage chart (BlessingDamage,
/// BallDamage) and the run history (SaveData.RecordRun): kills, trick shots, and gold earned
/// and spent.
/// </summary>
public static class RunState
{
    /// <summary>One sunk hole, for the scorecard.</summary>
    public struct HoleScore
    {
        public int Hole;
        public int Strokes;
        public int Par;
        public bool Boss;
    }

    /// <summary>How the run ended (stored in the run history).</summary>
    public enum Ending
    {
        Finished,      // stopped after hole 18
        BonusFinished, // played the bonus holes to the end
        KnockedOut,
        Quit,          // left from the pause menu
    }

    /// <summary>Reroll charges a run starts with (more come from the upgrade board and the Caddie Shack).</summary>
    public const int StartingRerolls = 1;
    public const int StartingBanishes = 0;

    public static int Gold { get; private set; }
    /// <summary>The course this run is on (GameSession.StartCourse). Kept after the run ends, for the results screen.</summary>
    public static CourseDefinition Course { get; set; }
    /// <summary>Scales all experience gained: the course's multiplier (ExperienceController applies it).</summary>
    public static float CourseExperience => Course != null ? Course.experience : 1f;
    /// <summary>The hole being played (set by HoleManager as each hole starts).</summary>
    public static int CurrentHole { get; set; }
    public static int HolesPlayed => holes.Count;
    public static int TotalStrokes { get; private set; }
    public static int TotalPar { get; private set; }
    public static int RoomsCleared { get; private set; }
    public static int FavorCount { get; private set; }
    /// <summary>Scales all gold earned (Sponsor Deal favor).</summary>
    public static float GoldMultiplier { get; set; } = 1f;
    /// <summary>Luck from outside the favors (the upgrade board).</summary>
    public static float BonusLuck { get; set; }
    /// <summary>Moves card rarity odds (Rarity.Odds): the Lucky Tee favor plus BonusLuck.</summary>
    public static float Luck => FavorPower(FavorType.LuckyTee) + BonusLuck;

    public static int Kills { get; private set; }
    /// <summary>Enemies the ball itself killed on a full-power shot (Ball.FullPower), for the Pure Strike achievement.</summary>
    public static int FullPowerKills { get; private set; }
    public static int GeeseKilled { get; private set; }
    /// <summary>Marshals beaten before their first whistle.</summary>
    public static int MarshalsInTime { get; private set; }
    public static int GoldEarned { get; private set; }
    public static int GoldSpent { get; private set; }
    /// <summary>Damage the ball's own hits dealt (not blessings).</summary>
    public static float BallDamage { get; private set; }
    public static int TrickShots { get; private set; }
    /// <summary>The main round (holes 1-18) was finished: the run counts for the course's best score.</summary>
    public static bool RoundComplete { get; private set; }
    /// <summary>Score to par over the main round, once RoundComplete.</summary>
    public static int RoundToPar { get; private set; }
    /// <summary>Seconds of play so far (HoleManager adds scaled time while a hole is live; menus and choices don't count).</summary>
    public static float PlaySeconds { get; private set; }
    /// <summary>Seconds the main round took, once RoundComplete (the course's fastest round).</summary>
    public static float RoundSeconds { get; private set; }

    // Choice-screen charges (ChoiceScreen: Reroll, Banish).
    public static int Rerolls { get; private set; }
    public static int Banishes { get; private set; }

    /// <summary>The run's legendary blessing, or null (BallAbilities sets it).</summary>
    public static AbilityDefinition Legendary { get; set; }

    /// <summary>What the club fitting did to the club, or null (RunRewards.ClubFitting sets it).</summary>
    public static ClubUpgrade? ClubUpgrade { get; set; }

    /// <summary>Caddie Shack visits; its prices rise with each one.</summary>
    public static int ShackVisits { get; private set; }
    public static int ElitesKilled { get; private set; }
    public static int ChestsOpened { get; private set; }
    public static int Evolutions { get; private set; }
    /// <summary>The most blessings owned at once (blessings are never lost, so it's the count owned now).</summary>
    public static int MostBlessings { get; private set; }
    /// <summary>The most Void and Weapon blessings owned at once.</summary>
    public static int MostVoid { get; private set; }
    public static int MostWeapons { get; private set; }
    /// <summary>Enemies frozen solid by winter effects.</summary>
    public static int Freezes { get; private set; }
    /// <summary>Holes finished without taking damage.</summary>
    public static int CleanHoles { get; private set; }

    private static readonly int[] goldBySource = new int[Enum.GetValues(typeof(GoldSource)).Length];
    private static readonly List<HoleScore> holes = new List<HoleScore>();
    private static readonly Dictionary<FavorType, int> favorStacks = new Dictionary<FavorType, int>();
    private static readonly Dictionary<FavorType, float> favorPower = new Dictionary<FavorType, float>();
    private static readonly HashSet<BossKind> bossesDealt = new HashSet<BossKind>();
    private static readonly List<BossKind> bossesBeaten = new List<BossKind>();
    private static readonly Dictionary<AbilityDefinition, float> blessingDamage = new Dictionary<AbilityDefinition, float>();
    private static readonly Dictionary<AbilityDefinition, float> blessingBonus = new Dictionary<AbilityDefinition, float>();
    private static readonly Dictionary<TrickType, int> tricks = new Dictionary<TrickType, int>();
    private static readonly HashSet<AbilityDefinition> banishedBlessings = new HashSet<AbilityDefinition>();
    private static readonly HashSet<FavorType> banishedFavors = new HashSet<FavorType>();
    private static readonly List<Relic> relics = new List<Relic>();

    /// <summary>Strokes relative to par over the whole run (negative is good).</summary>
    public static int ScoreToPar => TotalStrokes - TotalPar;

    public static IReadOnlyList<HoleScore> Holes => holes;
    public static IReadOnlyDictionary<AbilityDefinition, float> BlessingDamage => blessingDamage;

    public static event Action<int> OnGoldChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Gold = 0;
        Course = null;
        CurrentHole = 0;
        TotalStrokes = 0;
        TotalPar = 0;
        RoomsCleared = 0;
        FavorCount = 0;
        GoldMultiplier = 1f;
        BonusLuck = 0f;
        Kills = 0;
        FullPowerKills = 0;
        GeeseKilled = 0;
        MarshalsInTime = 0;
        GoldEarned = 0;
        GoldSpent = 0;
        BallDamage = 0f;
        TrickShots = 0;
        RoundComplete = false;
        RoundToPar = 0;
        PlaySeconds = 0f;
        RoundSeconds = 0f;
        Rerolls = StartingRerolls;
        Banishes = StartingBanishes;
        Legendary = null;
        ClubUpgrade = null;
        ShackVisits = 0;
        ElitesKilled = 0;
        ChestsOpened = 0;
        Evolutions = 0;
        MostBlessings = 0;
        MostVoid = 0;
        MostWeapons = 0;
        Freezes = 0;
        CleanHoles = 0;
        Array.Clear(goldBySource, 0, goldBySource.Length);
        holes.Clear();
        favorStacks.Clear();
        favorPower.Clear();
        bossesDealt.Clear();
        bossesBeaten.Clear();
        blessingDamage.Clear();
        blessingBonus.Clear();
        tricks.Clear();
        banishedBlessings.Clear();
        banishedFavors.Clear();
        relics.Clear();
        OnGoldChanged = null;
    }

    /// <summary>Has a boss hole already dealt <paramref name="kind"/> this run? (No boss repeats before the finale.)</summary>
    public static bool BossDealt(BossKind kind) => bossesDealt.Contains(kind);

    public static void RecordBossDealt(BossKind kind)
    {
        bossesDealt.Add(kind);
    }

    /// <summary>Bosses beaten this run, in order (the finale adds two). For achievements.</summary>
    public static IReadOnlyList<BossKind> BossesBeaten => bossesBeaten;

    public static void RecordBossBeaten(BossKind kind)
    {
        bossesBeaten.Add(kind);
    }

    // ------------------------------------------------------------------ gold

    /// <summary>Earn gold (after GoldMultiplier and the course's gold multiplier). Returns the amount actually added, for banners.</summary>
    public static int AddGold(int amount, GoldSource source)
    {
        int earned = Mathf.RoundToInt(amount * GoldMultiplier * (Course != null ? Course.gold : 1f));
        Gold += earned;
        GoldEarned += earned;
        goldBySource[(int)source] += earned;
        OnGoldChanged?.Invoke(Gold);
        return earned;
    }

    /// <summary>"Holes 90, Rooms 120...": what the run's gold came from, for tuning.</summary>
    public static string GoldBreakdown()
    {
        return string.Join(", ", Array.ConvertAll((GoldSource[])Enum.GetValues(typeof(GoldSource)), s => $"{s} {goldBySource[(int)s]}"));
    }

    /// <summary>
    /// Gold the run starts with (the Starting Gold upgrade): no multiplier, and it isn't counted
    /// as earned in the run stats.
    /// </summary>
    public static void AddStartingGold(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        Gold += amount;
        OnGoldChanged?.Invoke(Gold);
    }

    /// <summary>Spend this run's gold (the Caddie Shack). False, and nothing spent, if there isn't enough.</summary>
    public static bool SpendGold(int amount)
    {
        if (amount < 0 || Gold < amount)
        {
            return false;
        }

        Gold -= amount;
        GoldSpent += amount;
        OnGoldChanged?.Invoke(Gold);
        return true;
    }

    // ------------------------------------------------------------------ scoring and stats

    public static void RecordRoomCleared()
    {
        RoomsCleared++;
    }

    public static void RecordHole(int hole, int strokes, int par, bool boss)
    {
        holes.Add(new HoleScore { Hole = hole, Strokes = strokes, Par = par, Boss = boss });
        TotalStrokes += strokes;
        TotalPar += par;
    }

    /// <summary>The last hole of the main round was sunk: the score so far is the round's score.</summary>
    public static void RecordRoundComplete()
    {
        RoundComplete = true;
        RoundToPar = ScoreToPar;
        RoundSeconds = PlaySeconds;
    }

    public static void AddPlayTime(float seconds)
    {
        PlaySeconds += Mathf.Max(0f, seconds);
    }

    public static void RecordKill()
    {
        Kills++;
    }

    public static void RecordFullPowerKill()
    {
        FullPowerKills++;
    }

    /// <summary>
    /// A Rare or Epic blessing card was taken: its extra damage (Rarity.BlessingBonus, +25% or +50%)
    /// is added to that blessing's bonus for the rest of the run. Bonuses from several cards add up.
    /// </summary>
    public static void AddBlessingBonus(AbilityDefinition blessing, CardRarity rarity)
    {
        float bonus = Rarity.BlessingBonus(rarity);
        if (blessing == null || bonus <= 0f)
        {
            return;
        }

        blessingBonus.TryGetValue(blessing, out float current);
        blessingBonus[blessing] = current + bonus;
    }

    /// <summary>The extra damage a blessing has from Rare and Epic cards (0.75 = +75%).</summary>
    public static float BlessingBonus(AbilityDefinition blessing)
    {
        return blessing != null && blessingBonus.TryGetValue(blessing, out float bonus) ? bonus : 0f;
    }

    /// <summary>What a blessing's damage is multiplied by: 1 plus its Rare and Epic bonus.</summary>
    public static float BlessingDamageMultiplier(AbilityDefinition blessing) => 1f + BlessingBonus(blessing);

    /// <summary>Damage the player dealt: <paramref name="source"/> is the blessing, or null for the ball's own hit.</summary>
    public static void RecordDamage(AbilityDefinition source, float amount)
    {
        if (amount <= 0f)
        {
            return;
        }

        if (source == null)
        {
            BallDamage += amount;
            return;
        }

        blessingDamage.TryGetValue(source, out float total);
        blessingDamage[source] = total + amount;
    }

    public static void RecordTrick(TrickType type)
    {
        tricks.TryGetValue(type, out int count);
        tricks[type] = count + 1;
        TrickShots++;
    }

    /// <summary>A multi-kill grew a tier (Double to Triple): it's still one trick shot.</summary>
    public static void UpgradeTrick(TrickType from, TrickType to)
    {
        if (tricks.TryGetValue(from, out int count) && count > 0)
        {
            tricks[from] = count - 1;
            TrickShots--;
        }

        RecordTrick(to);
    }

    public static int TrickCount(TrickType type) => tricks.TryGetValue(type, out int count) ? count : 0;

    // ------------------------------------------------------------------ favors

    public static int FavorStacks(FavorType type)
    {
        return favorStacks.TryGetValue(type, out int stacks) ? stacks : 0;
    }

    /// <summary>
    /// The favor's stacks weighted by rarity: a Common stack adds 1, a Rare 1.5 and an Epic 2
    /// (Rarity.FavorMultiplier). Favors whose effect is worked out from a total use this.
    /// </summary>
    public static float FavorPower(FavorType type)
    {
        return favorPower.TryGetValue(type, out float power) ? power : 0f;
    }

    public static void AddFavor(FavorType type, float power = 1f)
    {
        favorStacks[type] = FavorStacks(type) + 1;
        favorPower[type] = FavorPower(type) + power;
        FavorCount++;
    }

    // ------------------------------------------------------------------ relics

    /// <summary>The relics found this run, in order.</summary>
    public static IReadOnlyList<Relic> Relics => relics;
    public static bool HasRelic(Relic relic) => relics.Contains(relic);

    /// <summary>Own a relic (RelicEffects.Gain also applies it). False if it's owned already.</summary>
    public static bool AddRelic(Relic relic)
    {
        if (HasRelic(relic))
        {
            return false;
        }

        relics.Add(relic);
        return true;
    }

    // ------------------------------------------------------------------ reroll / banish

    public static void AddRerolls(int count) => Rerolls = Mathf.Max(0, Rerolls + count);
    public static void AddBanishes(int count) => Banishes = Mathf.Max(0, Banishes + count);

    public static bool UseReroll()
    {
        if (Rerolls <= 0)
        {
            return false;
        }

        Rerolls--;
        return true;
    }

    public static bool UseBanish()
    {
        if (Banishes <= 0)
        {
            return false;
        }

        Banishes--;
        return true;
    }

    // ------------------------------------------------------------------ shack, elites

    public static void RecordShackVisit() => ShackVisits++;
    public static void RecordEliteKilled() => ElitesKilled++;
    public static void RecordGooseKilled() => GeeseKilled++;
    public static void RecordMarshalInTime() => MarshalsInTime++;
    public static void RecordChestOpened() => ChestsOpened++;
    public static void RecordEvolution() => Evolutions++;
    public static void RecordFreeze() => Freezes++;
    public static void RecordCleanHole() => CleanHoles++;

    public static void RecordBlessingsOwned(List<AbilityDefinition> owned)
    {
        MostBlessings = Mathf.Max(MostBlessings, owned.Count);
        MostVoid = Mathf.Max(MostVoid, owned.FindAll(b => b.Element == BlessingElement.Void).Count);
        MostWeapons = Mathf.Max(MostWeapons, owned.FindAll(b => b.Element == BlessingElement.Weapon).Count);
    }

    public static bool IsBanished(AbilityDefinition blessing) => blessing != null && banishedBlessings.Contains(blessing);
    public static bool IsBanished(FavorType favor) => banishedFavors.Contains(favor);
    public static void Banish(AbilityDefinition blessing) => banishedBlessings.Add(blessing);
    public static void Banish(FavorType favor) => banishedFavors.Add(favor);
}
