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
    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(6f);
        while (ChoiceScreen.AnyOpen)
        {
            GameObject skip = GameObject.Find("SKIP");
            if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.1f);
        }
        yield return new WaitForSecondsRealtime(0.5f);
        if (suite == "RelicTest") gameObject.AddComponent<RelicTest>().Begin();
        if (suite == "ClubTest") gameObject.AddComponent<ClubTest>().Begin();
        if (suite == "Legends") { BlessingBench b = gameObject.AddComponent<BlessingBench>(); b.Legends = true; b.Only = UnityEditor.SessionState.GetString("BenchOnly", ""); b.Seconds = 15f; b.Power = 0.7f; b.OutFile = "Temp/LegendBench.txt"; b.Begin(); }
    }
}
#endif
