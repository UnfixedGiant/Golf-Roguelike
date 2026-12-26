using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev check of PLAN.md 15f's unlock moments and pro shop tabs: converting the player's own save, what's locked on a new
/// one, what each moment opens, buying abilities and Locker relics, and a real run that starts with one and sinks holes 9
/// and 18. It writes to save.json and puts it back at the end, but back it up first. Kept in Tools/Dev; copy into
/// Assets/Scripts/Dev and enter Play mode in the clubhouse (DevBoot suite "Unlock", no BossTest). Writes
/// Temp/UnlockTest.txt and screenshots in Temp/PlaytestShots.
/// </summary>
public class UnlockTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly FieldInfo Saved = typeof(SaveData).GetField("data", Any);
    private readonly StringBuilder log = new StringBuilder();
    private readonly ProShopStock shop = new ProShopStock();

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")} {name}: {detail}");
        File.WriteAllText("Temp/UnlockTest.txt", log.ToString());
    }

    private static object NewSave() => Activator.CreateInstance(typeof(SaveData).GetNestedType("Data", Any));
    private static void Set(string field, object value) => Saved.FieldType.GetField(field).SetValue(Saved.GetValue(null), value);
    private static T Get<T>(string field) => (T)Saved.FieldType.GetField(field).GetValue(Saved.GetValue(null));
    private static ShopItem Item(string id) => ShopCatalog.Find(id);
    private static bool Open(string id) => ShopCatalog.LockHint(Item(id)) == null;
    private static string Locked() => string.Join(", ", ShopCatalog.All.Where(i => ShopCatalog.LockHint(i) != null).Select(i => i.Id));

    private IEnumerator Run()
    {
        Application.logMessageReceived += (message, stack, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) Check("No errors", false, message + " " + stack);
        };
        string path = Path.Combine(Application.persistentDataPath, "save.json");
        byte[] original = File.ReadAllBytes(path);

        // ---- The player's own save, converted from version 5.
        Saved.SetValue(null, null);
        int gold = SaveData.Gold;
        Dictionary<string, string> earned = new Dictionary<string, string>
        {
            { "full_house", "ability.block" }, { "scratch_golfer", "ability.deepbreath" }, { "eagle_eyed", "ability.drop" },
        };
        bool kept = earned.All(pair => !SaveData.HasAchievement(pair.Key) || ShopCatalog.IsOwned(Item(pair.Value)));
        Check("Earned abilities are kept", kept, $"owns {string.Join(", ", SpaceItems.Owned)}; equipped {SpaceItems.Equipped}; still locked: {Locked()}");
        bool headStart = SaveData.HasAchievement("evolution");
        int back = ShopCatalog.RefundAll();
        Check("A refund doesn't lock Head Start", !headStart || Open(MetaUpgrades.HeadStart), $"evolution earned {headStart}, refunded {back}, on sale {Open(MetaUpgrades.HeadStart)}");
        Check("Gold", SaveData.Gold == gold + back, $"{gold} + {back} = {SaveData.Gold}");
        Saved.SetValue(null, null); // read back what the refund saved
        Check("Survives saving", kept == earned.All(pair => !SaveData.HasAchievement(pair.Key) || ShopCatalog.IsOwned(Item(pair.Value))) && Get<int>("version") == 6,
              $"version {Get<int>("version")}, ability {Get<string>("spaceItem")}, owns {string.Join(", ", SpaceItems.Owned)}");

        // Screenshots of every tab with the player's things.
        File.WriteAllBytes(path, original);
        Saved.SetValue(null, null);
        yield return Shots("Mine");

        // ---- A new save.
        Saved.SetValue(null, NewSave());
        string[] early = { "ability.block", "ability.drop", "ability.deepbreath", "ability.slide", "club.hockeystick", MetaUpgrades.FrequentShopper,
                           MetaUpgrades.ScoutingReport, MetaUpgrades.WarmUp, MetaUpgrades.HeadStart };
        Check("New save", early.All(id => !Open(id)) && Open(MetaUpgrades.Luck) && SpaceItems.Owned.SequenceEqual(new[] { SpaceItem.Bump, SpaceItem.Stop })
              && SpaceItems.Equipped == SpaceItem.Bump && Clubs.Equipped == Club.Putter && !Relics.Locker.HasValue, $"locked: {Locked()}");
        List<Relic> chests = Relics.Pool();
        Relic[] later = { Relic.Thermos, Relic.SnowballEffect, Relic.CurlingStone, Relic.FrozenRope, Relic.IceBucket, Relic.ShotgunStart };
        Check("The six newest relics wait", !later.Any(chests.Contains) && chests.Count == Relics.All.Length - 6 - 8 && shop.DetailBody(Item("relic.thermos")).Contains("BOSS"),
              $"{chests.Count} of {Relics.All.Length} in chests; {shop.DetailBody(Item("relic.thermos")).Replace("\n", " | ")}");
        List<FavorType> favors = Favors.Pool();
        Check("Favors", favors.Contains(FavorType.SponsorDeal) && favors.Contains(FavorType.LuckyTee), string.Join(", ", favors));
        string looks = string.Join(", ", Achievements.All.SelectMany(a => a.Unlocks).Select(u => $"{u.Name} ({u.KindLabel}{(u.Icon != null ? "" : ", NO ICON")})"));
        Check("Achievements open looks only", !looks.Contains("NO ICON") && Achievements.All.SelectMany(a => a.Unlocks).All(u => ShopCatalog.Shelves[4].Holds.Contains(u.Item.Category)), looks);
        Check("Every item is on one tab", Enumerable.Range(0, 5).Sum(i => ShopCatalog.OnShelf(i).Count) == ShopCatalog.All.Length,
              string.Join(", ", ShopCatalog.Shelves.Select((s, i) => $"{s.Label} {ShopCatalog.OnShelf(i).Count}")));
        yield return Shots("New");

        Set("gold", 5000);
        ShopItem block = Item("ability.block");
        ShopResult refused = shop.Act(block, out _);
        Check("Can't buy what's locked", refused == ShopResult.Refused && SaveData.Gold == 5000 && !ShopCatalog.IsOwned(block), shop.DetailBody(block).Replace("\n", " | "));
        shop.Act(Item("ability.stop"), out _);
        Check("Stop is free", SpaceItems.Equipped == SpaceItem.Stop && SaveData.Gold == 5000, $"{SpaceItems.Equipped}, {SaveData.Gold} gold");

        ShopItem caddie = Item("relic.secondcaddie");
        bool lockedFirst = shop.Act(caddie, out _) == ShopResult.Refused;
        SaveData.RecordFoundRelic("SecondCaddie");
        bool bought = shop.Act(caddie, out _) == ShopResult.Bought;
        Check("Locker", lockedFirst && bought && Relics.Locker == Relic.SecondCaddie && SaveData.Gold == 4400, $"locked first {lockedFirst}, bought {bought}, starts with {Relics.Locker}, {SaveData.Gold} gold");

        // ---- A real run (it banks into the test save).
        GameSession.StartCourse(Courses.Default);
        GameSession.ReloadScene();
        yield return new WaitForSecondsRealtime(5f);
        while (ChoiceScreen.AnyOpen) { yield return Skip(); }
        Ball ball = FindObjectOfType<Ball>();
        Check("The run starts with it", RunState.Relics.SequenceEqual(new[] { Relic.SecondCaddie }) && Mathf.Approximately(ball.SpaceCooldownMultiplier, Relics.CaddieCooldown) && ball.SpaceItem == SpaceItem.Stop,
              $"relics {string.Join(", ", RunState.Relics)}, cooldown x{ball.SpaceCooldownMultiplier}, ability {ball.SpaceItem}");
        RelicEffects.Active.Gain(Relic.CoinOpBall);
        Check("Finding a relic is remembered", Open("relic.coinopball") && !Open("relic.eagleeye"), string.Join(", ", Get<List<string>>("foundRelics")));

        yield return Sink(9);
        Check("Forest hole 9", Open(MetaUpgrades.FrequentShopper) && !Open("club.hockeystick") && Open("ability.block") && Open("ability.drop") && !Open("ability.deepbreath") && !Courses.IsUnlocked(Courses.Find("Glacier")) && Relics.Pool().Contains(Relic.Thermos) && !Relics.Pool().Contains(Relic.FrozenRope)
              && !Open("relic.thermos"), $"locked: {Locked()}");
        yield return Sink(18);
        Check("Forest finished", Open("club.hockeystick") && Open(MetaUpgrades.ScoutingReport) && !Open("ability.slide") && !Open(MetaUpgrades.WarmUp) && Open("ability.deepbreath") && !Open(MetaUpgrades.HeadStart) && Courses.IsUnlocked(Courses.Find("Glacier")), $"locked: {Locked()}");
        Saved.SetValue(null, null);
        Check("Saved at once", Open("ability.deepbreath") && Open("ability.block") && Courses.IsUnlocked(Courses.Find("Glacier")), "read back from the file without finishing the run");
        Check("Only once", UnlockStages.HoleSunk(9) == null && UnlockStages.HoleSunk(18) == null, "a second time says nothing");
        RunState.Course = Courses.Find("Glacier");
        UnlockStage nine = UnlockStages.HoleSunk(9);
        Check("Glacier hole 9", Open("ability.slide") && Open(MetaUpgrades.WarmUp) && nine != null && Relics.IsUnlocked(Relic.IceBucket) && !Relics.IsUnlocked(Relic.ShotgunStart), nine != null ? nine.Title + " " + nine.Line : "no stage");
        UnlockStage last = UnlockStages.HoleSunk(18);
        Check("Glacier finished", last != null && Open(MetaUpgrades.HeadStart) && later.All(Relics.IsUnlocked), last != null ? last.Title + " " + last.Line : "no stage");
        shop.Act(block, out _);
        Check("Block can be bought", SpaceItems.Equipped == SpaceItem.Block && SaveData.Gold == 4000, $"{SpaceItems.Equipped}, {SaveData.Gold} gold");

        yield return NewItems();

        // An old save that quit on hole 9 hasn't beaten its boss; one that reached hole 10 has.
        foreach (int hole in new[] { 9, 10 })
        {
            Saved.SetValue(null, NewSave());
            Set("bests", new List<SaveData.CourseBest> { new SaveData.CourseBest { course = "Forest", furthestHole = hole } });
            Check($"Old save that reached hole {hole}", Open("ability.block") == (hole == 10) && !Open("ability.deepbreath"), $"Block on sale: {Open("ability.block")}");
        }

        File.WriteAllBytes(path, original);
        Saved.SetValue(null, null);
        log.AppendLine("# done");
        File.WriteAllText("Temp/UnlockTest.txt", log.ToString());
    }

    /// <summary>The five items of 2026-12-26, bought in the shop and used in a real run.</summary>
    private IEnumerator NewItems()
    {
        Set("gold", 7100);
        string[] ids = { "club.hockeystick", "ability.slide", MetaUpgrades.WarmUp, MetaUpgrades.ScoutingReport, MetaUpgrades.FrequentShopper, MetaUpgrades.FrequentShopper };
        bool bought = ids.All(id => shop.Act(Item(id), out _) == ShopResult.Bought);
        Check("The five new items", bought && SaveData.Gold == 800 && Clubs.Equipped == Club.HockeyStick && SpaceItems.Equipped == SpaceItem.Slide,
              $"bought {bought}, {Clubs.Equipped}, {SpaceItems.Equipped}, {SaveData.Gold} gold left");

        GameSession.StartCourse(Courses.Default);
        GameSession.ReloadScene();
        yield return new WaitForSecondsRealtime(5f);
        Ball ball = FindObjectOfType<Ball>();
        bool asked = ChoiceScreen.AnyOpen && GameObject.Find("Clipboard") != null, held = ball.IsFrozen;
        yield return Shot("WarmUp");
        GameObject.Find("Card 1").GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(2f);
        int favors = ((FavorType[])Enum.GetValues(typeof(FavorType))).Sum(f => RunState.FavorStacks(f));
        Check("Warm-Up", asked && held && !ball.IsFrozen && !ChoiceScreen.AnyOpen && RunState.CurrentHole == 1 && favors <= 1,
              $"asked {asked} with the ball held {held}, then free {!ball.IsFrozen}, {favors} favor stacks, hole {RunState.CurrentHole}");
        yield return Shot("HockeyRun");

        RunRewards rewards = FindObjectOfType<RunRewards>();
        foreach (bool boss in new[] { false, true })
        {
            rewards.StartCoroutine(rewards.Grant(RewardKind.Chest, boss));
            yield return new WaitForSecondsRealtime(1.2f);
            int relics = 0;
            while (GameObject.Find("Card " + (relics + 1)) != null) relics++;
            Check(boss ? "A boss's chest" : "Scouting Report", relics == (boss ? 3 : 2), $"{relics} relics");
            if (!boss) yield return Shot("ScoutingReport");
            yield return Skip();
            yield return new WaitForSecondsRealtime(1f);
        }

        Dictionary<string, int> prices = new Dictionary<string, int> { { "First Aid", 12 }, { "Full Rest", 28 }, { "Reroll", 10 }, { "Banish", 14 }, { "Blessing", 36 }, { "Favor", 24 } };
        List<ShopItem> stock = new CaddieShackStock(rewards, ball.GetComponent<HealthController>(), 0, false).Items(0);
        Check("Frequent Shopper", stock.All(i => prices.TryGetValue(i.Name, out int p) ? i.Prices[0] == p : new[] { 48, 72, 104 }.Contains(i.Prices[0])),
              string.Join(", ", stock.Select(i => $"{i.Name} {i.Prices[0]}")));

        rewards.StartCoroutine(rewards.ClubFitting());
        yield return new WaitForSecondsRealtime(1.5f);
        yield return Shot("HockeyFitting");
        GameObject.Find("Card 3").GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(1f);
        Check("Club fitting", RunState.ClubUpgrade == ClubUpgrade.HatTrick, $"{RunState.ClubUpgrade}");

        ball.Shoot(Vector2.right, 0.8f);
        yield return new WaitForSecondsRealtime(0.15f);
        bool slid = ball.Slide();
        yield return new WaitForSecondsRealtime(0.25f);
        Check("Slide in a run", slid && ball.IsSliding, $"slid {slid}, going {ball.IsSliding}");
        yield return Shot("Slide");
    }

    /// <summary>Jump the run to a hole, sink it through HoleManager and photograph the callout.</summary>
    private IEnumerator Sink(int hole)
    {
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.StopAllCoroutines();
        FieldInfo number = typeof(HoleManager).GetField("holeNumber", Any), moving = typeof(HoleManager).GetField("transitioning", Any);
        RunState.CurrentHole = hole - 1;
        number.SetValue(manager, hole - 1);
        manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("BeginNextHole", Any).Invoke(manager, null));
        yield return new WaitForSecondsRealtime(1f);
        while ((bool)moving.GetValue(manager)) yield return null;
        UnlockStage stage = UnlockStages.All.First(s => s.Course == "Forest" && s.Hole == hole);
        FindObjectOfType<Ball>().Teleport(new Vector2(-1000f, -1000f));
        manager.StartCoroutine((IEnumerator)typeof(HoleManager).GetMethod("FinishHole", Any).Invoke(manager, null));
        float start = Time.realtimeSinceStartup;
        TMPro.TextMeshProUGUI title = null;
        while (title == null && Time.realtimeSinceStartup - start < 25f)
        {
            title = FindObjectsOfType<TMPro.TextMeshProUGUI>().FirstOrDefault(t => t.text == stage.Title);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.6f);
        yield return Shot("UnlockHole" + hole);
        Check($"Hole {hole}'s callout", title != null, $"{stage.Title} {stage.Line}");
        manager.StopAllCoroutines();
    }

    private IEnumerator Shots(string name)
    {
        StartCoroutine(ShopScreen.Run(null));
        yield return new WaitForSecondsRealtime(0.4f);
        ShopScreen screen = FindObjectOfType<ShopScreen>();
        for (int i = 0; i < ShopCatalog.Shelves.Length; i++)
        {
            typeof(ShopScreen).GetMethod("SelectCategory", Any).Invoke(screen, new object[] { i });
            if (name == "New" && i > 0) typeof(ShopScreen).GetMethod("Select", Any).Invoke(screen, new object[] { 2 });
            yield return new WaitForSecondsRealtime(1.4f);
            yield return Shot($"Shop{name}{i + 1}");
        }

        typeof(ShopScreen).GetField("leaving", Any).SetValue(screen, true);
        yield return new WaitForSecondsRealtime(0.5f);
    }

    private static IEnumerator Skip()
    {
        GameObject skip = GameObject.Find("SKIP");
        if (skip != null) skip.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return new WaitForSecondsRealtime(0.2f);
    }

    private static IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/{name}.png");
        yield return new WaitForSecondsRealtime(0.4f);
    }
}
