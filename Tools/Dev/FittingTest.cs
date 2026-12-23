#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev check (PLAN.md Phase 14b): the legendaries on a boss, the rings of Block and Grace, then the real end of hole 9:
/// club fitting, inventory and results screen. Kept in Tools/Dev; copy into Assets/Scripts/Dev, set the SessionState bool
/// "FittingTest" and GolfRoguelike.BossTest "9:TeeRex" and enter Play. Writes Temp/PlaytestShots/fitting_log.txt.
/// </summary>
public class FittingTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Folder = "Temp/PlaytestShots/";
    private string log = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!UnityEditor.SessionState.GetBool("FittingTest", false)) return;
        UnityEditor.SessionState.SetBool("FittingTest", false);
        Application.runInBackground = true;
        GameObject go = new GameObject("FittingTest");
        DontDestroyOnLoad(go);
        go.AddComponent<FittingTest>();
    }

    private void Log(string s) { log += s + "\n"; System.IO.File.WriteAllText(Folder + "fitting_log.txt", log); }
    private void Check(string name, bool ok, string detail) => Log($"{(ok ? "ok  " : "FAIL")} {name}: {detail}");
    private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
    private static IEnumerator Snap(string name) { ScreenCapture.CaptureScreenshot(Folder + "fitting_" + name + ".png"); yield return null; yield return null; }
    private static AbilityDefinition Blessing(string n) => Resources.Load<AbilityDefinition>("Blessings/" + n) ?? Resources.Load<AbilityDefinition>("Legendaries/" + n);
    private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, Any).GetValue(target);
    private static float TotalOf(string asset) => RunState.BlessingDamage.TryGetValue(Blessing(asset), out float v) ? v : 0f;

    private static IEnumerator Skip()
    {
        while (ChoiceScreen.AnyOpen)
        {
            GameObject skip = GameObject.Find("SKIP");
            if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
            yield return Wait(0.1f);
        }
    }

    private static void Build(params string[] names)
    {
        BallAbilities build = FindObjectOfType<BallAbilities>();
        Field<List<AbilityDefinition>>(build, "owned").Clear();
        Field<List<AbilityDefinition>>(build, "active").Clear();
        Field<Dictionary<AbilityDefinition, int>>(build, "levels").Clear();
        RunState.Legendary = null;
        foreach (string n in names) if (!build.Upgrade(Blessing(n))) Debug.LogError("could not take " + n);
    }

    private IEnumerator Start()
    {
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) Log("ERROR " + m + " " + st); };
        yield return Wait(5f);
        yield return Skip();
        Ball ball = FindObjectOfType<Ball>();
        HealthController hp = ball.GetComponent<HealthController>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        hp.SetMaximumHealth(100000f, true);
        FindObjectOfType<ExperienceController>().ExperienceMultiplier = 0f;

        // ---- rings, on the tee
        Build("Sanctuary", "Smite", "Grace");
        hp.AddHealth(40f);
        yield return Wait(0.3f);
        yield return Snap("grace");
        ball.SpaceItem = SpaceItem.Block;
        ball.Block();
        yield return Wait(0.2f);
        yield return Snap("block");

        // ---- the boss
        BossRoom arena = FindObjectOfType<BossRoom>();
        ball.Teleport(new Vector2(arena.Rect.xMin + 3f, arena.Rect.center.y));
        for (float t = 0f; t < 6f && arena.State != BossRoom.BossState.Fighting; t += 0.1f) yield return Wait(0.1f);
        yield return Wait(1f);
        BossBase boss = arena.Boss;
        HealthController foe = boss.GetComponent<HealthController>();
        foe.SetMaximumHealth(100000f, true);
        Build("IceShards", "FrostOrbit", "AbsoluteZero");
        for (int i = 0; i < 12; i++) { AbilityUtil.Damage(foe, 1f, source: Blessing("IceShards")); yield return new WaitForSeconds(0.2f); }
        Check("Absolute Zero on a boss", foe.ColdMultiplier == 1.5f && !EnemyStatus.Of(foe).IsIced, $"x{foe.ColdMultiplier}, frozen {EnemyStatus.Of(foe).IsIced}");
        Build("Fireball", "FireTrail", "EternalFlame");
        for (int i = 0; i < 6; i++) AbilityUtil.Damage(foe, 1f, source: Blessing("Fireball"));
        float before = foe.CurrentHealth;
        yield return new WaitForSeconds(2f);
        Check("Eternal Flame on a boss", EnemyStatus.Of(foe).IsBurning && foe.CurrentHealth < before - 40f, $"{before - foe.CurrentHealth:0} in 2 s");
        Build("ChainLightning", "BallLightning", "Thunderhead");
        for (int i = 0; i < 20; i++) AbilityUtil.Damage(foe, 1f, source: Blessing("ChainLightning"));
        yield return null; yield return null;
        yield return Snap("thunderhead");
        yield return Wait(0.2f);
        Check("Thunderhead on a boss", TotalOf("Thunderhead") > 0f, $"{TotalOf("Thunderhead"):0}");
        Build("GravityWell", "BlackHole", "BlackHoleInOne");
        Vector2 stood = foe.transform.position;
        typeof(Ball).GetProperty("LastShotPower01").SetValue(ball, 1f);
        Blessing("BlackHoleInOne").OnEnemyHit(ball.GetComponent<BallAbilities>(), 1, foe, stood);
        yield return new WaitForSeconds(0.8f);
        yield return Snap("blackhole");
        yield return new WaitForSeconds(1f);
        Check("Black Hole in One on a boss", TotalOf("BlackHoleInOne") >= 190f, $"{TotalOf("BlackHoleInOne"):0}, after it moved {Vector2.Distance(stood, foe.transform.position):0.0} by itself");
        foreach (EnemyStatus s in FindObjectsOfType<EnemyStatus>()) s.enabled = false;
        while (!foe.IsDead && arena.State != BossRoom.BossState.Defeated) { foe.TakeDamage(1000000f, true); yield return Wait(0.2f); }
        yield return Wait(3f);
        yield return Skip();

        // ---- the end of hole 9, as the game does it
        Build("Fireball", "FireTrail", "HaloWard", "EternalFlame");
        ball.Club = Club.Wedge;
        ball.SetFrozen(true);
        Time.timeScale = 1f;
        manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("FinishHole", Any).Invoke(manager, null));
        for (float t = 0f; t < 15f && !Showing("CLUB FITTING"); t += 0.2f)
        {
            GameObject skip = GameObject.Find("SKIP"); // the boss chest first
            if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
            yield return Wait(0.2f);
        }

        yield return Wait(1f);
        yield return Snap("cards");
        Check("Club fitting", Showing("CLUB FITTING") && GameObject.Find("SKIP") == null && FindObjectsOfType<ChoiceCard>().Length == 3, $"{FindObjectsOfType<ChoiceCard>().Length} cards, no skip");
        GameObject.Find("Card 2").GetComponent<Button>().onClick.Invoke();
        yield return Wait(2f);
        Check("Fitted", RunState.ClubUpgrade == ClubUpgrade.SkipShot && Showing("CHOOSE A FAVOR"), $"{RunState.ClubUpgrade}, then the favors: {Showing("CHOOSE A FAVOR")}");
        yield return Skip();
        yield return Wait(4f);
        yield return Skip();
        ball.SpaceItem = SpaceItem.DeepBreath;
        yield return Wait(0.3f);
        yield return Snap("hud");
        Inventory inv = FindObjectOfType<Inventory>();
        inv.StartCoroutine(inv.Show());
        yield return Wait(0.8f);
        InventorySlot[] slots = FindObjectsOfType<InventorySlot>().OrderBy(s => s.transform.GetSiblingIndex()).ToArray();
        slots[0].Entered();
        yield return Wait(0.3f);
        yield return Snap("inventory");
        slots[2].Entered();
        yield return Wait(0.3f);
        yield return Snap("inventory2");
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.6f);

        // The fullest a real run gets: five blessings, the legendary and the ball have dealt damage.
        Build("Fireball", "FireTrail", "HaloWard", "Sanctuary", "Smite", "EternalFlame");
        foreach (string n in new[] { "ChainLightning", "BallLightning", "Thunderhead", "IceShards", "FrostOrbit", "AbsoluteZero", "GravityWell", "BlackHole", "BlackHoleInOne" })
            ((Dictionary<AbilityDefinition, float>)RunState.BlessingDamage).Remove(Blessing(n));
        foreach (string n in new[] { "FireTrail", "HaloWard", "Sanctuary", "Smite" }) RunState.RecordDamage(Blessing(n), 50f);
        RunState.RecordDamage(null, 200f);
        foreach (Relic r in Relics.All) RunState.AddRelic(r);
        manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("EndRun", Any).Invoke(manager, new object[] { "ROUND COMPLETE", "EVEN PAR", RunState.Ending.Finished }));
        yield return Wait(3f);
        yield return Snap("results");
        yield return Wait(0.3f);
        Log("DONE");
    }

    private static bool Showing(string title) => FindObjectsOfType<TMPro.TextMeshProUGUI>().Any(t => t.text == title);
}
#endif
