using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Dev tool: start a run straight on a boss hole with a chosen boss (the editor's Golf > Test Boss
/// menu, BossTestMenu). The run plays on as normal from there, but nothing it does is saved: no
/// gold, run history, lifetime totals or achievements (GameSession.FinishRun and Achievements check
/// <see cref="Active"/>). Quitting from the pause menu goes back to the clubhouse.
/// </summary>
public static class BossTest
{
    /// <summary>A boss test run is going on (cleared when the run finishes).</summary>
    public static bool Active { get; private set; }

    public static int FirstHole { get; private set; }

    /// <summary>The bosses forced onto <see cref="FirstHole"/> (empty: the hole's own pick).</summary>
    private static readonly List<BossKind> bosses = new List<BossKind>();

#if UNITY_EDITOR
    /// <summary>Where the menu leaves a request made outside Play mode (statics don't survive entering it).</summary>
    public const string PendingKey = "GolfRoguelike.BossTest";
#endif

#if UNITY_EDITOR
    /// <summary>A request made before Play mode: "hole:Kind,Kind". Armed before the scene loads, so HoleManager sees it.</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ArmPending()
    {
        string request = UnityEditor.SessionState.GetString(PendingKey, "");
        UnityEditor.SessionState.EraseString(PendingKey);
        if (string.IsNullOrEmpty(request))
        {
            return;
        }

        string[] parts = request.Split(':');
        if (!int.TryParse(parts[0], out int hole))
        {
            return;
        }

        List<BossKind> kinds = new List<BossKind>();
        if (parts.Length > 1)
        {
            foreach (string name in parts[1].Split(','))
            {
                if (System.Enum.TryParse(name, out BossKind kind))
                {
                    kinds.Add(kind);
                }
            }
        }

        Arm(hole, kinds);
    }
#endif

    /// <summary>Set up a fresh test run (the scene must load after this: see <see cref="Restart"/>).</summary>
    public static void Arm(int hole, IEnumerable<BossKind> kinds)
    {
        bosses.Clear();
        if (kinds != null)
        {
            bosses.AddRange(kinds);
        }

        // The default course, unless only another one has them (the Snowplow needs the Glacier's ice).
        GameSession.StartCourse(Courses.All.Where(course => bosses.TrueForAll(kind => course.bossHoles.Any(boss => boss.pool.Contains(kind))))
                                       .OrderByDescending(course => course == Courses.Default).FirstOrDefault() ?? Courses.Default);
        Active = true;
        FirstHole = Mathf.Max(1, hole);
    }

    /// <summary>In Play mode: start a test run now, from wherever the game is.</summary>
    public static void Restart(int hole, IEnumerable<BossKind> kinds)
    {
        Arm(hole, kinds);
        GameSession.ReloadScene();
    }

    /// <summary>The bosses to use on <paramref name="hole"/>, if this test forces them and the hole holds that many.</summary>
    public static bool TryForce(int hole, int count, List<BossKind> into)
    {
        if (!Active || hole != FirstHole || bosses.Count != count)
        {
            return false;
        }

        into.AddRange(bosses);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void End()
    {
        Active = false;
        FirstHole = 0;
        bosses.Clear();
    }
}
