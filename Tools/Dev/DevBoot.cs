#if UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
// Temporary: starts a dev suite in play mode. SessionState "DevSuite" = "RelicTest" etc.
public class DevBoot : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        string suite = UnityEditor.SessionState.GetString("DevSuite", "");
        UnityEditor.SessionState.EraseString("DevSuite");
        if (suite == "") return;
        Application.runInBackground = true;
        GameObject go = new GameObject("DevBoot");
        DontDestroyOnLoad(go);
        go.AddComponent<DevBoot>().suite = suite;
    }
    private string suite;
    private static IEnumerator Settle(float seconds = 6f)
    {
        yield return new WaitForSecondsRealtime(seconds);
        while (ChoiceScreen.AnyOpen)
        {
            GameObject skip = GameObject.Find("SKIP");
            if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.1f);
        }
        yield return new WaitForSecondsRealtime(0.5f);
    }
    private IEnumerator Start()
    {
        yield return Settle(suite.StartsWith("Glacier") || suite == "Plow" || suite == "Baron" || suite == "Emperor" ? 2.5f : 6f);
        if (suite.StartsWith("Glacier"))
        {
            GameSession.StartCourse(Courses.Find("Glacier"));
            GameSession.ReloadScene();
            yield return Settle(4f);
            GlacierTest g = gameObject.AddComponent<GlacierTest>();
            g.Only = suite.Substring("Glacier".Length);
            g.Begin();
        }
        if (suite == "Plow")
        {
            BossTest.Restart(9, new[] { BossKind.Snowplow });
            yield return Settle(4f);
            gameObject.AddComponent<PlowTest>().Begin();
        }
        if (suite == "Baron")
        {
            BossTest.Restart(3, new[] { BossKind.SnowBaron });
            yield return Settle(4f);
            gameObject.AddComponent<BaronTest>().Begin();
        }
        if (suite == "Emperor")
        {
            BossTest.Restart(3, new[] { BossKind.Emperor });
            yield return Settle(4f);
            gameObject.AddComponent<EmperorTest>().Begin();
        }
        if (suite.StartsWith("Hash:")) { GenHashCheck h = gameObject.AddComponent<GenHashCheck>(); h.Label = suite.Substring(5); h.To = 20; h.Begin(); }
        if (suite == "RelicTest") gameObject.AddComponent<RelicTest>().Begin();
        if (suite == "FavorTest") gameObject.AddComponent<FavorTest>().Begin();
        if (suite == "Endless") gameObject.AddComponent<EndlessTest>().Begin();
        if (suite == "Unlock") gameObject.AddComponent<UnlockTest>().Begin();
        if (suite == "ClubTest") gameObject.AddComponent<ClubTest>().Begin();
        if (suite.StartsWith("NewBlessing")) { NewBlessingTest t = gameObject.AddComponent<NewBlessingTest>(); t.Shots = suite == "NewBlessingShots"; t.Begin(); }
        if (suite == "Bench") { BlessingBench b = gameObject.AddComponent<BlessingBench>(); b.Only = UnityEditor.SessionState.GetString("BenchOnly", ""); b.Seconds = UnityEditor.SessionState.GetFloat("BenchSeconds", 15f); b.Power = 0.65f; b.Begin(); }
        if (suite == "Teams") gameObject.AddComponent<TeamTest>().Begin();
        if (suite.StartsWith("RoomBench:")) { RoomBench b = gameObject.AddComponent<RoomBench>(); b.Mixes = suite.Substring(10); b.Holes = "4,10,17"; b.Rooms = 7; b.Label = "teams"; b.Begin(); }
        if (suite == "Par3") gameObject.AddComponent<Par3Test>().Begin();
        if (suite == "Legends") { BlessingBench b = gameObject.AddComponent<BlessingBench>(); b.Legends = true; b.Only = UnityEditor.SessionState.GetString("BenchOnly", ""); b.Seconds = 15f; b.Power = 0.7f; b.OutFile = "Temp/LegendBench.txt"; b.Begin(); }
    }
}
#endif
