#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dev check (PLAN.md Phase 14b): what a run's gold adds up to over generated holes, boss chests, the
/// Caddie Shack's relic, the element limit and the legendary blessings. Kept in Tools/Dev; copy into Assets/Scripts/Dev to run. Set the SessionState bool
/// "GrowthTest" and enter Play. It runs as a boss test, so nothing is saved. Writes Temp/PlaytestShots/growth_log.txt.
/// </summary>
public class GrowthTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Folder = "Temp/PlaytestShots/";
    private readonly StringBuilder log = new StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        if (!UnityEditor.SessionState.GetBool("GrowthTest", false)) return;
        UnityEditor.SessionState.SetBool("GrowthTest", false);
        Application.runInBackground = true;
        GameObject go = new GameObject("GrowthTest");
        DontDestroyOnLoad(go);
        go.AddComponent<GrowthTest>();
    }

    private void Log(string s) { log.AppendLine(s); System.IO.File.WriteAllText(Folder + "growth_log.txt", log.ToString()); }
    private void Check(string name, bool ok, string detail) => Log($"{(ok ? "ok  " : "FAIL")} {name}: {detail}");
    private static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);
    private IEnumerator Shot(string name) { yield return Wait(0.6f); ScreenCapture.CaptureScreenshot(Folder + "growth_" + name + ".png"); yield return Wait(0.4f); }

    /// <summary>Press SKIP until the hand is gone (it ignores clicks while the cards are dealt).</summary>
    private static IEnumerator Skip()
    {
        while (ChoiceScreen.AnyOpen)
        {
            GameObject skip = GameObject.Find("SKIP");
            if (skip != null) skip.GetComponent<Button>().onClick.Invoke();
            yield return Wait(0.1f);
        }
    }

    private IEnumerator Start()
    {
        Application.logMessageReceived += (m, st, t) => { if (t == LogType.Exception || t == LogType.Error) Log("ERROR " + m + " " + st); };
        yield return Wait(6f);
        yield return Skip(); // Head Start's hand
        Log("inRun=" + GameSession.InRun + " bossTest=" + BossTest.Active);
        yield return Chests();
        yield return Shack();
        WinterLock();
        yield return Elements();
        yield return Cards();
        yield return Legends();
        yield return Gold();
        Log("DONE");
    }

    private IEnumerator Chests()
    {
        RunRewards rewards = FindObjectOfType<RunRewards>();
        int before = RunState.Relics.Count;
        rewards.StartCoroutine(rewards.Grant(RewardKind.Chest, true));
        yield return Shot("chest3");
        ChoiceCard[] cards = FindObjectsOfType<ChoiceCard>();
        Check("Boss chest", cards.Length == 3, $"{cards.Length} cards");
        yield return Skip();
        yield return Wait(0.3f);
        Check("Boss chest skip", RunState.Relics.Count == before && !rewards.Busy, $"{RunState.Relics.Count} relics");
        rewards.StartCoroutine(rewards.Grant(RewardKind.Chest));
        yield return Wait(0.8f);
        Check("Elite chest", FindObjectsOfType<ChoiceCard>().Length == 1, $"{FindObjectsOfType<ChoiceCard>().Length} card");
        yield return Skip();
        yield return Wait(0.3f);
        List<Relic> two = Relics.Offer(99);
        Check("Offer", two.Distinct().Count() == two.Count, $"{two.Count} different relics when asked for 99");
    }

    private IEnumerator Shack()
    {
        RunRewards rewards = FindObjectOfType<RunRewards>();
        HealthController health = FindObjectOfType<Ball>().GetComponent<HealthController>();
        CaddieShackStock stock = new CaddieShackStock(rewards, health, 0, false);
        ShopItem relic = stock.Items(0)[0];
        RunState.AddStartingGold(1000);
        int had = RunState.Relics.Count, gold = RunState.Gold;
        ShopResult bought = stock.Act(relic, out _);
        Check("Shack relic", bought == ShopResult.Bought && RunState.Relics.Count == had + 1 && RunState.Gold == gold - relic.Prices[0]
              && stock.Items(0).Count == 5, $"{relic.Name} for {relic.Prices[0]}, {stock.Items(0).Count} items");
        Check("Shack relic once", stock.Act(relic, out _) == ShopResult.Refused, "sold");
        rewards.StartCoroutine(rewards.CaddieShack(false));
        yield return Shot("shack");
        Check("Shack opens", ShopScreen.IsOpen, string.Join(",", FindObjectsOfType<Button>().Select(b => b.name)));
        FindObjectsOfType<Button>().First(b => b.name == "Leave").onClick.Invoke();
        yield return Wait(1f);
        Check("Shack closes", !ShopScreen.IsOpen, "");
    }

    private static AbilityDefinition Blessing(string asset) => Resources.Load<AbilityDefinition>("Blessings/" + asset) ?? Resources.Load<AbilityDefinition>("Legendaries/" + asset);
    private static T Field<T>(object target, string field) => (T)target.GetType().GetField(field, Any).GetValue(target);

    private static BallAbilities Build(params string[] names)
    {
        BallAbilities build = FindObjectOfType<BallAbilities>();
        Field<List<AbilityDefinition>>(build, "owned").Clear();
        Field<List<AbilityDefinition>>(build, "active").Clear();
        Field<Dictionary<AbilityDefinition, int>>(build, "levels").Clear();
        RunState.Legendary = null;
        foreach (string n in names) if (!build.Upgrade(Blessing(n))) Debug.LogError("could not take " + n);
        return build;
    }

    /// <summary>No Winter blessing, Ice Pick or Absolute Zero until the Glacier is open (the save is only changed in memory, and put back).</summary>
    private void WinterLock()
    {
        object save = typeof(SaveData).GetProperty("Current", Any).GetValue(null);
        List<string> courses = Field<List<string>>(save, "courses");
        List<string> before = courses.ToList();
        BallAbilities build = Build();
        bool Offered() => build.OfferPool().Exists(b => b.Element == BlessingElement.Winter);
        bool Winter() => Offered() || Relics.Offer(99).Contains(Relic.IcePick) || build.LegendaryPool().Exists(b => b.Element == BlessingElement.Winter);

        courses.Remove("Glacier");
        bool locked = !Winter() && build.OfferPool().Count > 0;
        courses.Add("Glacier");
        bool open = Offered();
        Build("FrostOrbit", "IceNova");
        bool rest = Relics.Offer(99).Contains(Relic.IcePick) && build.LegendaryPool().Exists(b => b.name == "AbsoluteZero");
        courses.Clear();
        courses.AddRange(before);
        Check("Winter waits for the Glacier", locked && open && rest, $"hidden while locked {locked}, offered once open {open}, Ice Pick and Absolute Zero with Winter owned {rest}");
    }

    private IEnumerator Elements()
    {
        BallAbilities build = Build("Fireball");
        bool early = build.CanUpgrade(Blessing("EternalFlame"));
        build.Upgrade(Blessing("FireTrail"));
        Check("Legendary needs two", !early && build.LegendaryPool().Count == 1 && build.LegendaryPool()[0].name == "EternalFlame", $"offered {build.LegendaryPool().Count}");
        build.Upgrade(Blessing("HaloWard"));
        build.Upgrade(Blessing("Hex"));
        bool other = build.OfferPool().Exists(b => b.Element != BlessingElement.Fire && b.Element != BlessingElement.Holy && b.Element != BlessingElement.Void);
        Check("Element limit", build.ElementCount == 3 && !other && !build.CanUpgrade(Blessing("Shuriken")) && build.OfferPool().Count > 0,
              $"{build.ElementCount} elements, {build.OfferPool().Count} still offered");
        build.Upgrade(Blessing("EternalFlame"));
        Check("Legendary outside the slots", build.Owned.Count == 4 && RunState.Legendary != null && build.LegendaryPool().Count == 0
              && build.CountOf(BlessingElement.Fire) == 2, $"{build.Owned.Count} slots used");

        LevelUpUI ui = FindObjectOfType<LevelUpUI>();
        MethodInfo deal = typeof(LevelUpUI).GetMethod("Deal", Any);
        build = Build("Fireball", "FireTrail");
        int with = 0, sizes = 0, inHands = 0;
        for (int i = 0; i < 4000; i++)
        {
            List<LevelUpUI.LevelUpOption> hand = (List<LevelUpUI.LevelUpOption>)deal.Invoke(ui, new object[] { 3, null, true });
            with += hand.Exists(o => o.blessing != null && o.blessing.IsLegendary) ? 1 : 0;
            sizes = Mathf.Max(sizes, hand.Count);
            hand = (List<LevelUpUI.LevelUpOption>)deal.Invoke(ui, new object[] { 3, null, false });
            inHands += hand.Exists(o => o.blessing != null && o.blessing.IsLegendary) ? 1 : 0;
        }
        Check("Legendary chance", Mathf.Abs(with / 4000f - 0.15f) < 0.02f && sizes == 3 && inHands == 0, $"{with / 40f:0.0}% of level-ups, {inHands} in other hands, {sizes} cards at most");
        yield return null;
    }

    private IEnumerator Cards()
    {
        BallAbilities build = Build("Fireball", "FireTrail", "HaloWard");
        while (build.Upgrade(Blessing("Fireball"))) { }
        LevelUpUI ui = FindObjectOfType<LevelUpUI>();
        ChoiceScreen screen = ChoiceScreen.Shared;
        screen.StartCoroutine(screen.Choose("LEVEL 9", "A LEGENDARY BLESSING!", new[]
        {
            ui.EvolutionOption(Blessing("Fireball")).card, ui.BlessingOption(Blessing("Hex"), CardRarity.Epic).card, ui.LegendaryOption(Blessing("EternalFlame")).card,
        }, i => { }, new ChoiceScreen.HandActions()));
        yield return Shot("legend_cards");
        yield return Skip();
        yield return Wait(0.5f);
        screen.StartCoroutine(screen.Choose("LEVEL 9", "ALL SIX", new[] { "AbsoluteZero", "Thunderhead", "Grace", "FullBag", "BlackHoleInOne" }
            .Select(n => ui.LegendaryOption(Blessing(n)).card).ToArray(), i => { }, new ChoiceScreen.HandActions()));
        yield return Shot("legend_cards2");
        yield return Skip();
        yield return Wait(0.5f);
        ui.ShowLevelUp(3);
        yield return Shot("levelup");
        yield return Skip();
        build.Upgrade(Blessing("EternalFlame"));
        foreach (Relic r in Relics.All) RunState.AddRelic(r);
        yield return Wait(0.6f);
        Inventory inv = FindObjectOfType<Inventory>();
        inv.StartCoroutine(inv.Show());
        yield return Wait(0.8f);
        InventorySlot[] slots = FindObjectsOfType<InventorySlot>().OrderBy(s => s.transform.GetSiblingIndex()).ToArray();
        slots[5].Entered();
        yield return Shot("inventory");
        GameObject.Find("Button").GetComponent<Button>().onClick.Invoke();
        yield return Wait(0.6f);
        ((List<Relic>)typeof(RunState).GetField("relics", Any).GetValue(null)).Clear();
    }

    // ------------------------------------------------------------------ the legendaries, in a walled box

    private static readonly Vector2 Centre = new Vector2(400f, 400f);
    private Ball ball;
    private HealthController ballHealth;
    private readonly List<GameObject> props = new List<GameObject>();

    private static void Wall(Vector2 at, Vector2 size)
    {
        GameObject go = new GameObject("Wall") { tag = "Wall", layer = LayerMask.NameToLayer("Wall") };
        go.transform.position = at;
        go.AddComponent<BoxCollider2D>().size = size;
    }

    private HealthController Tee(Vector2 at)
    {
        GameObject go = Instantiate(Resources.Load<CourseDefinition>("Courses/Forest").Prefab(EnemyKind.Tee), at, Quaternion.identity);
        go.SetActive(true);
        HealthController h = go.GetComponent<HealthController>();
        h.SetMaximumHealth(100000f, true);
        h.DifficultyMultiplier = 1f;
        props.Add(go);
        return h;
    }

    private static float Lost(HealthController h) => h.MaximumHealth - h.CurrentHealth;
    private static float TotalOf(string asset) => RunState.BlessingDamage.TryGetValue(Blessing(asset), out float v) ? v : 0f;
    private static IEnumerator Steps(int count) { for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate(); }

    private IEnumerator Stage()
    {
        foreach (GameObject go in props) Destroy(go);
        props.Clear();
        ball.Body.velocity = Vector2.zero;
        ball.Body.position = Centre;
        ball.transform.position = Centre;
        ballHealth.IsInvincible = true;
        CameraRig.Instance.SnapToTarget();
        yield return Steps(5);
    }

    private IEnumerator Legends()
    {
        ball = FindObjectOfType<Ball>();
        ballHealth = ball.GetComponent<HealthController>();
        FindObjectOfType<ExperienceController>().ExperienceMultiplier = 0f;
        Wall(Centre + new Vector2(0f, 5.5f), new Vector2(16f, 1f)); Wall(Centre + new Vector2(0f, -5.5f), new Vector2(16f, 1f));
        Wall(Centre + new Vector2(7.5f, 0f), new Vector2(1f, 12f)); Wall(Centre + new Vector2(-7.5f, 0f), new Vector2(1f, 12f));

        Build("Fireball", "FireTrail", "EternalFlame");
        yield return Stage();
        ball.SetFrozen(true); // no blessing timers: only the hits dealt here
        HealthController foe = Tee(Centre + Vector2.right * 4f);
        yield return Steps(2);
        for (int i = 0; i < 7; i++) AbilityUtil.Damage(foe, 0.001f, source: Blessing("Fireball"));
        float before = Lost(foe);
        yield return Steps(202);
        float burnt = Lost(foe) - before;
        Check("Eternal Flame", burnt >= 175f && burnt <= 260f && EnemyStatus.Of(foe).IsBurning && Field<int>(EnemyStatus.Of(foe), "burnStacks") == 5, $"{burnt:0} burn damage in 4 s at 5 stacks");

        Build("IceShards", "FrostOrbit", "AbsoluteZero");
        yield return Stage();
        foe = Tee(Centre + Vector2.right * 4f);
        yield return Steps(2);
        AbilityUtil.Damage(foe, 1f, source: Blessing("IceShards"));
        yield return Steps(80);
        bool early = EnemyStatus.Of(foe).IsIced;
        yield return Steps(25);
        bool iced = EnemyStatus.Of(foe).IsIced;
        before = Lost(foe);
        foe.TakeDamage(10f, true);
        float dealt = Lost(foe) - before;
        yield return Steps(110);
        Check("Absolute Zero", !early && iced && Mathf.Abs(dealt - 20f) < 0.1f && !EnemyStatus.Of(foe).IsIced && foe.ColdMultiplier == 1f, $"chilled at 1.6 s, frozen at 2.1 s: {iced}, 10 damage dealt {dealt:0.0}");

        Build("ChainLightning", "BallLightning", "Thunderhead");
        yield return Stage();
        HealthController[] three = { Tee(Centre + Vector2.right * 4f), Tee(Centre + Vector2.left * 4f), Tee(Centre + Vector2.up * 3f) };
        yield return Steps(2);
        for (int i = 0; i < 19; i++) AbilityUtil.Damage(three[0], 0.001f, source: Blessing("ChainLightning"));
        yield return Steps(3);
        float before20 = TotalOf("Thunderhead");
        AbilityUtil.Damage(three[0], 0.001f, source: Blessing("ChainLightning"));
        yield return null; yield return null;
        ScreenCapture.CaptureScreenshot(Folder + "growth_thunderhead.png");
        yield return Steps(5);
        Check("Thunderhead", before20 == 0f && three.All(h => Lost(h) >= 39f && Lost(h) <= 85f), "took " + string.Join(", ", three.Select(h => Lost(h).ToString("0"))));

        Build("Sanctuary", "Smite", "Grace");
        yield return Stage();
        foreach (HaloWard ward in ball.GetComponents<HaloWard>()) Destroy(ward); // from the build before: it would block the hits
        ballHealth.SetMaximumHealth(100f, true);
        ballHealth.DifficultyMultiplier = ballHealth.DamageTakenMultiplier = 1f;
        ballHealth.AddHealth(25f); ballHealth.AddHealth(25f);
        float full = ballHealth.Shield;
        ball.SetFrozen(false);
        float boost = ball.GetComponent<BallAbilities>().BallHitMultiplier(three[0], out _);
        yield return Shot("grace");
        ballHealth.IsInvincible = false;
        ballHealth.TakeDamage(15f);
        float left = ballHealth.Shield; bool safe = ballHealth.IsInvincible && ballHealth.CurrentHealth == 100f;
        yield return Wait(1f);
        ballHealth.TakeDamage(35f);
        Check("Grace", full == 40f && boost == 1.5f && left == 25f && safe && ballHealth.CurrentHealth == 90f && ballHealth.Shield == 0f, $"shield {full}, then {left}; HP {ballHealth.CurrentHealth} after 50 damage");
        ball.GetComponent<GraceShield>().MaxShield = 0f;

        Build("FlyingSword", "Boomerang", "Shuriken", "FullBag");
        yield return Stage();
        Tee(Centre + Vector2.right * 5f);
        yield return Steps(2);
        ball.Shoot(Vector2.up, 0.3f);
        int swords = FindObjectsOfType<HomingProjectile>().Length, rangs = FindObjectsOfType<BoomerangProjectile>().Length, stars = FindObjectsOfType<StraightProjectile>().Length;
        Check("Full Bag", swords == 1 && rangs == 2 && stars == 2, $"{swords} sword, {rangs} boomerangs, {stars} shurikens");
        Build("WhirlingBlades", "Caltrops", "FullBag");
        yield return Stage();
        ball.Shoot(Vector2.up, 0.3f);
        yield return Steps(8);
        GameObject thorns = GameObject.Find("Caltrops");
        int down = thorns.GetComponentsInChildren<SpriteRenderer>().Length;
        Check("Full Bag 2", down >= 8, $"{down} caltrops down");
        yield return Shot("fullbag");

        Build("GravityWell", "BlackHole", "BlackHoleInOne");
        yield return Stage();
        ball.SetFrozen(false);
        HealthController first = Tee(Centre + Vector2.right * 4f);
        HealthController far = Tee(Centre + new Vector2(0f, 3.5f)), other = Tee(Centre + new Vector2(5f, -3.5f));
        yield return Steps(2);
        Vector2 stood = far.transform.position;
        ball.Shoot(Vector2.right, 1f);
        yield return Steps(45);
        yield return Shot("blackhole");
        yield return Steps(60);
        float drawn = Vector2.Distance(stood, far.transform.position);
        Check("Black Hole in One", drawn > 1f && Lost(first) > 200f && Lost(far) >= 199f && Lost(other) >= 199f, $"the far tee was dragged {drawn:0.0}, all took {Lost(first):0}, {Lost(far):0}, {Lost(other):0}");
        float once = TotalOf("BlackHoleInOne");
        yield return Stage();
        Tee(Centre + Vector2.right * 4f);
        ball.Shoot(Vector2.right, 1f);
        yield return Steps(120);
        Check("Once a room", TotalOf("BlackHoleInOne") == once, "no second black hole");
        foreach (GameObject go in props) Destroy(go);
        Build();
    }

    /// <summary>What holes 1-18 pay before tricks: with every route room, and with every side room on top.</summary>
    private IEnumerator Gold()
    {
        const int Seeds = 8;
        Time.timeScale = 0f;
        FindObjectOfType<Ball>().Teleport(new Vector2(-1000f, -1000f));
        CourseGenerator gen = FindObjectOfType<CourseGenerator>();
        HashSet<BossKind> dealt = (HashSet<BossKind>)typeof(RunState).GetField("bossesDealt", Any).GetValue(null);
        FieldInfo elites = typeof(RoomController).GetField("elites", Any);
        FieldInfo seedField = typeof(CourseGenerator).GetField("runSeed", Any);
        float route = 0, side = 0, sideGold = 0, sideChest = 0, routeElite = 0, sideElite = 0, boss = 0, bosses = 0, plainSide = 0;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            dealt.Clear();
            seedField.SetValue(gen, seed * 131);
            for (int hole = 1; hole <= 18; hole++)
            {
                gen.Generate(hole);
                yield return null;
                if (gen.BossArena != null) { bosses++; boss += gen.BossArena.Gold; }
                foreach (RoomController room in gen.Encounters)
                {
                    EliteTrait[][] waves = (EliteTrait[][])elites.GetValue(room);
                    int e = waves == null ? 0 : waves.Where(w => w != null).Sum(w => w.Count(t => t != EliteTrait.None));
                    if (room.OnRoute) { route++; routeElite += e; continue; }
                    side++; sideElite += e;
                    if (room.Reward == RewardKind.Gold) sideGold++;
                    if (room.Reward == RewardKind.Chest) sideChest++;
                    if (room.Reward == RewardKind.None) plainSide++;
                }
            }
        }

        Log($"per run: route rooms {route / Seeds:0.0} with {routeElite / Seeds:0.0} elites; side rooms {side / Seeds:0.0} with {sideElite / Seeds:0.0} elites, "
            + $"{sideGold / Seeds:0.0} gold, {sideChest / Seeds:0.0} chest, {plainSide / Seeds:0.0} plain; bosses {bosses / Seeds:0.0} paying {boss / Seeds:0}");
        Time.timeScale = 1f;
    }
}
#endif
