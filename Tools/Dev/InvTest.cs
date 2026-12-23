#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

public class InvTest : MonoBehaviour
{
    private readonly StringBuilder log = new StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!UnityEditor.SessionState.GetBool("InvTest", false)) return;
        UnityEditor.SessionState.SetBool("InvTest", false);
        Application.runInBackground = true;
        GameObject go = new GameObject("InvTest");
        DontDestroyOnLoad(go);
        go.AddComponent<InvTest>();
    }

    private bool autoSkip = true;

    private void Update()
    {
        if (!autoSkip) return;
        GameObject skip = GameObject.Find("SKIP");
        if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
    }

    private void Log(string s) { log.AppendLine(s); System.IO.File.WriteAllText("Temp/PlaytestShots/inv_log.txt", log.ToString()); }
    private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
    private static InventorySlot[] Slots() => FindObjectsOfType<InventorySlot>().OrderBy(s => s.transform.GetSiblingIndex()).ToArray();
    private IEnumerator Shot(string name) { yield return null; yield return null; ScreenCapture.CaptureScreenshot("Temp/PlaytestShots/inv_" + name + ".png"); yield return Wait(0.5f); }

    private IEnumerator Start()
    {
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) Log("ERROR " + m + " " + st); };
        yield return Wait(5f);
        Log("inRun=" + GameSession.InRun + " canOpen=" + PauseMenu.CanOpenMenu);
        yield return Shot("0_clubhouse");
        Ball ball = FindObjectOfType<Ball>();
        Inventory inv = FindObjectOfType<Inventory>();
        inv.StartCoroutine(inv.Show());
        yield return Wait(0.8f);
        Log("open=" + ChoiceScreen.AnyOpen + " scale=" + Time.timeScale + " canOpenWhileOpen=" + PauseMenu.CanOpenMenu + " slots=" + Slots().Length);
        Club start = ball.Club; SpaceItem item = ball.SpaceItem;
        int owned = Clubs.All.Count(c => ShopCatalog.IsOwned(Clubs.Item(c)));
        for (int i = 0; i < owned; i++) { Slots()[0].Clicked(); Log("club -> " + ball.Club + " saved " + Clubs.Equipped); }
        Log("club back to start: " + (ball.Club == start) + " owned=" + owned);
        yield return Shot("1_clubhouse_club");
        Slots()[1].Clicked(); Log("item -> " + ball.SpaceItem + " saved " + SpaceItems.Equipped);
        Slots()[0].Exited(); Slots()[1].Entered();
        yield return Shot("2_clubhouse_item");
        for (int i = 1; i < SpaceItems.Unlocked.Length; i++) { Slots()[1].Clicked(); Log("item -> " + ball.SpaceItem); }
        Log("item back: " + (ball.SpaceItem == item && SpaceItems.Equipped == item));
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.6f);
        Log("closed=" + !ChoiceScreen.AnyOpen + " scale=" + Time.timeScale);

        GameSession.StartCourse(Courses.Default); GameSession.ReloadScene();
        yield return Wait(8f);
        ball = FindObjectOfType<Ball>(); inv = FindObjectOfType<Inventory>();
        BallAbilities ab = ball.GetComponent<BallAbilities>();
        Log("inRun=" + GameSession.InRun + " canOpen=" + PauseMenu.CanOpenMenu);
        inv.StartCoroutine(inv.Show());
        yield return Wait(0.8f);
        yield return Shot("3_run_empty");
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.6f);
        foreach (AbilityDefinition b in AbilityLibrary.All) ab.Upgrade(b, 1 + ab.Owned.Count);
        AbilityDefinition first = ab.Owned[0];
        while (ab.Upgrade(first)) { }
        ab.Evolve(first);
        RunState.AddBlessingBonus(ab.Owned[3], CardRarity.Epic);
        foreach (Relic r in Relics.All) RunState.AddRelic(r);
        yield return Wait(0.5f);
        inv.StartCoroutine(inv.Show());
        yield return Wait(0.8f);
        InventorySlot[] s = Slots();
        Log("run slots=" + s.Length + " club clickable=" + (s[0].Clicked != null));
        yield return Shot("4_run_full");
        s[2].Entered(); yield return Shot("5_blessing_evolved"); s[2].Exited();
        s[5].Entered(); yield return Shot("6_blessing_bonus"); s[5].Exited();
        s[7].Entered(); yield return Shot("7_relic_first"); s[7].Exited();
        s[s.Length - 1].Entered(); yield return Shot("8_relic_last");
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.6f);
        FindObjectOfType<Minimap>().FullMapOpen = true;
        yield return Wait(0.5f);
        yield return Shot("9_map");
        Log("DONE");
    }
}
#endif
