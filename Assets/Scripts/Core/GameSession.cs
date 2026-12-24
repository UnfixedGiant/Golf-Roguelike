using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Which course the player teed off on in the clubhouse. Static, so it survives the scene reload
/// that starts a run. No active course = the game is in the clubhouse (the main menu level).
/// Flow: clubhouse -> StartCourse + reload -> holes -> FinishRun (banks the gold) + reload -> clubhouse.
/// </summary>
public static class GameSession
{
    public static CourseDefinition ActiveCourse { get; private set; }
    public static bool InRun => ActiveCourse != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveCourse = null;
    }

    /// <summary>Begin a fresh run on <paramref name="course"/> (call ReloadScene afterwards).</summary>
    public static void StartCourse(CourseDefinition course)
    {
        RunState.Reset();
        RunState.Course = course;
        Achievements.BeginRun();
        ActiveCourse = course;
    }

    /// <summary>
    /// The run is over (finished, knocked out or abandoned): bank its gold, add it to the run history
    /// and leave the course. RunState is left alone so the results screen can still read it. Its totals
    /// go into the lifetime ones and achievements are checked (Achievements.EarnedThisRun). Safe to
    /// call twice. Returns true if the run set a new best score for its course. Finishing the main round
    /// unlocks the course this one names (CourseDefinition.unlocks); the clubhouse shows it on the next visit.
    /// </summary>
    public static bool FinishRun(RunState.Ending ending, int level = 0)
    {
        if (!InRun)
        {
            return false;
        }

        Debug.Log($"Run gold: {RunState.GoldEarned} earned, {RunState.GoldSpent} spent. {RunState.GoldBreakdown()}");
        if (BossTest.Active)
        {
            // A dev test run (Golf > Test Boss): nothing is banked or saved.
            BossTest.End();
            ActiveCourse = null;
            return false;
        }

        SaveData.RunRecord record = new SaveData.RunRecord
        {
            course = ActiveCourse.id,
            holes = RunState.HolesPlayed,
            endHole = Mathf.Max(RunState.CurrentHole, RunState.HolesPlayed),
            strokes = RunState.TotalStrokes,
            par = RunState.TotalPar,
            gold = RunState.Gold,
            ending = (int)ending,
            level = level,
            kills = RunState.Kills,
            tricks = RunState.TrickShots,
            roundComplete = RunState.RoundComplete,
            roundToPar = RunState.RoundToPar,
            roundSeconds = RunState.RoundSeconds,
        };

        if (RunState.RoundComplete && !string.IsNullOrEmpty(ActiveCourse.unlocks))
        {
            SaveData.UnlockCourse(ActiveCourse.unlocks); // saved by BankRun
        }

        bool newBest = SaveData.BankRun(RunState.Gold, record);
        Achievements.CompleteRun(ending); // earned ones are added to EarnedThisRun while still in the run
        ActiveCourse = null;
        return newBest;
    }

    /// <summary>Abandon the run from the pause menu: bank the gold, fade out, back to the clubhouse.</summary>
    public static IEnumerator QuitToClubhouse(float fadeDuration)
    {
        ExperienceController experience = Object.FindAnyObjectByType<ExperienceController>();
        FinishRun(RunState.Ending.Quit, experience != null ? experience.CurrentLevel : 0);
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        ReloadScene();
    }

    /// <summary>Reload the game scene; HoleManager then starts the active course, or the clubhouse.</summary>
    public static void ReloadScene()
    {
        GameFeel.ResetTime(); // menus and results screens leave time paused
        if (!InRun)
        {
            RunState.Reset();
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
