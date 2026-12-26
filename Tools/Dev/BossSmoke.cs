#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev check: fights each boss to the death (all three phases, blessing damage only) and opens the screens
/// built in code, looking for exceptions and fights that never end. Set SessionState "BossSmoke" to a label
/// and "GolfRoguelike.BossTest" to "6:", then enter Play: nothing is saved. A label starting
/// with "Glacier" fights them there. Writes Temp/BossSmoke_{label}.txt
/// ("# done" at the end) and screenshots Temp/PlaytestShots/{label}_*.png.
/// </summary>
public class BossSmoke : MonoBehaviour
{
    private string label;
    private int errors;
    private readonly System.Text.StringBuilder log = new System.Text.StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string wanted = UnityEditor.SessionState.GetString("BossSmoke", "");
        UnityEditor.SessionState.EraseString("BossSmoke");
        if (wanted == "") return;
        Application.runInBackground = true;
        GameObject go = new GameObject("BossSmoke");
        DontDestroyOnLoad(go);
        go.AddComponent<BossSmoke>().label = wanted;
    }

    private void Log(string line)
    {
        log.AppendLine(line);
        File.WriteAllText($"Temp/BossSmoke_{label}.txt", log.ToString());
    }

    private IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/{label}_{name}.png");
        yield return null;
        yield return null;
        yield return null;
    }

    // Level-up hands pause the game: skip them whenever one opens.
    private void Update()
    {
        GameObject skip = GameObject.Find("SKIP");
        if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
    }

    private IEnumerator Start()
    {
        Directory.CreateDirectory("Temp/PlaytestShots");
        int vsync = QualitySettings.vSyncCount;
        QualitySettings.vSyncCount = 0; // as many frames a second as the machine can do
        Application.logMessageReceived += (m, st, t) =>
        {
            if (t == LogType.Exception || t == LogType.Error) { errors++; Log("ERROR " + m + "\n" + st); }
        };
        foreach (BossKind kind in System.Enum.GetValues(typeof(BossKind)))
        {
            if (!BossCatalog.IsBuilt(kind)) continue;
            BossTest.Arm(6, new[] { kind });
            if (label.StartsWith("Glacier")) GameSession.StartCourse(Courses.Find("Glacier"));
            GameSession.ReloadScene();
            yield return new WaitForSecondsRealtime(3f);
            Time.captureDeltaTime = Time.fixedDeltaTime;
            Ball ball = FindObjectOfType<Ball>();
            ball.GetComponent<HealthController>().SetMaximumHealth(1000000f, true);
            BossRoom room = FindObjectOfType<BossRoom>();
            ball.Teleport(new Vector2(room.Rect.xMin + 3f, room.Rect.center.y));
            float started = Time.time;
            while (room.State != BossRoom.BossState.Fighting && Time.time - started < 15f) yield return null;
            BossBase boss = room.Bosses[0];
            int phase = 1, shots = 0;
            bool tees = false, streaks = false;
            float next = Time.time + 6f, end = Time.time + 180f;
            while (!boss.IsDefeated && Time.time < end)
            {
                tees |= FindObjectOfType<FrostTee>() != null;
                streaks |= FindObjectOfType<FrostStreak>() != null;
                if (boss.Phase > phase) { phase = boss.Phase; next = Time.time + 8f; } // see each phase's attacks
                if (Time.time >= next && !boss.IsDying)
                {
                    if (shots < boss.Phase) { shots = boss.Phase; yield return Shot($"{kind}_{shots}"); }
                    AbilityUtil.Damage(boss.Health, boss.Health.MaximumHealth * 0.06f);
                    next = Time.time + 0.4f;
                }
                yield return null;
            }
            bool won = boss.IsDefeated;
            yield return new WaitForSecondsRealtime(1.5f);
            Log($"{(won && phase == 3 ? "PASS" : "FAIL")}  {kind}: phase {phase}, defeated {won}, frost tees {tees}, streaks {streaks}");
            yield return Shot($"{kind}_dead");
            Time.captureDeltaTime = 0f;
        }

        BossTest.Restart(2, null);
        yield return new WaitForSecondsRealtime(3f);
        yield return Shot("hud");
        PauseMenu pause = FindObjectOfType<PauseMenu>();
        pause.Pause();
        yield return new WaitForSecondsRealtime(0.3f);
        yield return Shot("pause");
        GameObject.Find("SETTINGS").GetComponent<Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.3f);
        yield return Shot("settings");
        pause.Resume();
        yield return new WaitForSecondsRealtime(0.3f);
        StartCoroutine(ShopScreen.Run(null, new ProShopStock()));
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("shop");
        Destroy(FindObjectOfType<ShopScreen>().gameObject);
        yield return null;
        Coroutine open = StartCoroutine(TrophyCase.ShowScreen());
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("trophies");
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(1f);
        StartCoroutine(Scoreboard.ShowScreen(Courses.All));
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("scoreboard");
        Log($"{(errors == 0 ? "PASS" : "FAIL")}  Errors: {errors}");
        QualitySettings.vSyncCount = vsync;
        Log("# done");
    }
}
#endif
