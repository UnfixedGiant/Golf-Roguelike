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
    public static CourseInfo ActiveCourse { get; private set; }
    public static bool InRun => ActiveCourse != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ActiveCourse = null;
    }

    /// <summary>Begin a fresh run on <paramref name="course"/> (call ReloadScene afterwards).</summary>
    public static void StartCourse(CourseInfo course)
    {
        RunState.Reset();
        ActiveCourse = course;
    }

    /// <summary>
    /// The run is over (finished, knocked out or abandoned): bank its gold and leave the course.
    /// RunState is left alone so the results screen can still read it. Safe to call twice.
    /// </summary>
    public static void FinishRun()
    {
        if (!InRun)
        {
            return;
        }

        SaveData.BankRun(RunState.Gold);
        ActiveCourse = null;
    }

    /// <summary>Abandon the run from the pause menu: bank the gold, fade out, back to the clubhouse.</summary>
    public static IEnumerator QuitToClubhouse(float fadeDuration)
    {
        FinishRun();
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        ReloadScene();
    }

    /// <summary>Reload the game scene; HoleManager then starts the active course, or the clubhouse.</summary>
    public static void ReloadScene()
    {
        Time.timeScale = 1f; // menus and results screens leave time paused
        if (!InRun)
        {
            RunState.Reset();
        }

        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
