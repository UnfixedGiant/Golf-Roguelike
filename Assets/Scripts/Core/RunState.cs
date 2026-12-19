using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// State for the current run (gold, scoring, favors). Reset when a new run starts.
/// The clubhouse shop will bank gold between runs.
/// </summary>
public static class RunState
{
    public static int Gold { get; private set; }
    public static int HolesPlayed { get; private set; }
    public static int TotalStrokes { get; private set; }
    public static int TotalPar { get; private set; }
    public static int RoomsCleared { get; private set; }
    public static int FavorCount { get; private set; }
    /// <summary>Scales all gold earned (Sponsor Deal favor).</summary>
    public static float GoldMultiplier { get; set; } = 1f;

    private static readonly Dictionary<FavorType, int> favorStacks = new Dictionary<FavorType, int>();
    private static readonly HashSet<BossKind> bossesDealt = new HashSet<BossKind>();

    /// <summary>Strokes relative to par over the whole run (negative is good).</summary>
    public static int ScoreToPar => TotalStrokes - TotalPar;

    public static event Action<int> OnGoldChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        Gold = 0;
        HolesPlayed = 0;
        TotalStrokes = 0;
        TotalPar = 0;
        RoomsCleared = 0;
        FavorCount = 0;
        GoldMultiplier = 1f;
        favorStacks.Clear();
        bossesDealt.Clear();
        OnGoldChanged = null;
    }

    /// <summary>Has a boss hole already dealt <paramref name="kind"/> this run? (No boss repeats before the finale.)</summary>
    public static bool BossDealt(BossKind kind) => bossesDealt.Contains(kind);

    public static void RecordBossDealt(BossKind kind)
    {
        bossesDealt.Add(kind);
    }

    /// <summary>Earn gold (after GoldMultiplier). Returns the amount actually added, for banners.</summary>
    public static int AddGold(int amount)
    {
        int earned = Mathf.RoundToInt(amount * GoldMultiplier);
        Gold += earned;
        OnGoldChanged?.Invoke(Gold);
        return earned;
    }

    public static void RecordRoomCleared()
    {
        RoomsCleared++;
    }

    public static int FavorStacks(FavorType type)
    {
        return favorStacks.TryGetValue(type, out int stacks) ? stacks : 0;
    }

    public static void AddFavor(FavorType type)
    {
        favorStacks[type] = FavorStacks(type) + 1;
        FavorCount++;
    }

    public static void RecordHole(int strokes, int par)
    {
        HolesPlayed++;
        TotalStrokes += strokes;
        TotalPar += par;
    }
}
