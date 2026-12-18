using System;
using UnityEngine;

/// <summary>
/// State for the current run (gold, scoring). Reset when the game starts.
/// Phase 5 will bank gold between runs for the clubhouse shop.
/// </summary>
public static class RunState
{
    public static int Gold { get; private set; }
    public static int HolesPlayed { get; private set; }
    public static int TotalStrokes { get; private set; }
    public static int TotalPar { get; private set; }
    public static int RoomsCleared { get; private set; }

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
        OnGoldChanged = null;
    }

    public static void AddGold(int amount)
    {
        Gold += amount;
        OnGoldChanged?.Invoke(Gold);
    }

    public static void RecordRoomCleared()
    {
        RoomsCleared++;
    }

    public static void RecordHole(int strokes, int par)
    {
        HolesPlayed++;
        TotalStrokes += strokes;
        TotalPar += par;
    }
}
