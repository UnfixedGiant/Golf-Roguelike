using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev to run, start a run with BossTest.Restart so nothing is
/// saved, AddComponent, Begin()): checks every relic in a walled box far from the course, with real shots at dummies.
/// Skip the opening level-up hand first: a blessing's hits would land before the ball's. Results go to Temp/RelicTest.txt, one PASS or FAIL line each.
/// </summary>
public class RelicTest : MonoBehaviour
{
    public string OutFile = "Temp/RelicTest.txt";
    public bool Done;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Vector2 Centre = new Vector2(400f, 400f);
    private const float HalfW = 7f, HalfH = 5f;

    private Ball ball;
    private RelicEffects relics;
    private HealthController ballHealth;
    private readonly StringBuilder log = new StringBuilder();
    private readonly List<GameObject> props = new List<GameObject>();

    private struct Hit { public float Damage, Speed; public float Ratio => Damage / Speed; }

    private class Dummy { public HealthController Health; public List<Hit> Hits = new List<Hit>(); }

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
        File.WriteAllText(OutFile, log.ToString());
    }

    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Hidden).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Hidden).GetValue(target);
    private static bool Near(float a, float b, float tolerance = 0.03f) => Mathf.Abs(a - b) <= tolerance * Mathf.Max(1f, b);

    // ------------------------------------------------------------------ staging

    private GameObject Wall(Vector2 at, Vector2 size)
    {
        GameObject go = new GameObject("Wall") { tag = "Wall", layer = LayerMask.NameToLayer("Wall") };
        go.transform.position = at;
        go.AddComponent<BoxCollider2D>().size = size;
        return go;
    }

    private Dummy MakeDummy(Vector2 at, float hp = 1000000f)
    {
        GameObject go = new GameObject("Dummy") { tag = "Enemy", layer = LayerMask.NameToLayer("Enemy") };
        go.transform.position = at;
        go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        go.AddComponent<CircleCollider2D>().radius = 0.35f;
        HealthController health = go.AddComponent<HealthController>();
        if (health.OnDeath == null) health.OnDeath = new UnityEngine.Events.UnityEvent();
        if (health.OnDamaged == null) health.OnDamaged = new UnityEngine.Events.UnityEvent();
        health.SetMaximumHealth(hp, true);
        Dummy dummy = new Dummy { Health = health };
        health.DamageFilters.Add(d => { dummy.Hits.Add(new Hit { Damage = d, Speed = ball.Body.velocity.magnitude }); return d; });
        props.Add(go);
        return dummy;
    }

    /// <summary>Own just these relics, with the ball at rest at <paramref name="at"/> and no props left.</summary>
    private IEnumerator Stage(Vector2 at, params Relic[] owned)
    {
        foreach (GameObject go in props) Destroy(go);
        props.Clear();
        foreach (BlessingProjectile p in FindObjectsOfType<BlessingProjectile>()) Destroy(p.gameObject);
        Get<List<Relic>>(typeof(RunState)).Clear();
        ball.IgnoresSand = false;
        ballHealth.SetMaximumHealth(100000f, true);
        foreach (Relic relic in owned) relics.Gain(relic);
        ball.Body.velocity = Vector2.zero;
        ball.Body.position = at;
        ball.transform.position = at;
        Set(relics, "readyAt", -100f); // ready for ages: no Quick Draw
        yield return Steps(5);
        Set(relics, "readyAt", -100f);
    }

    private static T Get<T>(System.Type type) => (T)type.GetField("relics", Hidden).GetValue(null);

    private static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    /// <summary>Wait for the shot's nth wall bounce to be dealt with (or two seconds).</summary>
    private IEnumerator WaitForBounce(int n)
    {
        for (int i = 0; i < 100 && Get<int>(relics, "bounces") < n; i++) yield return new WaitForFixedUpdate();
        yield return Steps(2);
    }

    /// <summary>Damage per unit of speed of the first hit, with a chance crit taken out.</summary>
    private float FirstRatio(Dummy dummy, float expected)
    {
        if (dummy.Hits.Count == 0) return -1f;
        float ratio = dummy.Hits[0].Ratio / baseline;
        return Near(ratio, expected * 2f) ? ratio / 2f : ratio;
    }

    private float baseline = 9f;

    // ------------------------------------------------------------------ the checks

    private static IEnumerator Shot(string name)
    {
        yield return null;
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/{name}.png");
        yield return null;
    }

    private static string[] Showing() => System.Array.ConvertAll(System.Array.FindAll(Relics.All,
        relic => System.Array.Exists(FindObjectsOfType<TMPro.TextMeshProUGUI>(), t => string.Equals(t.text, Relics.Name(relic), System.StringComparison.OrdinalIgnoreCase))), relic => relic.ToString());

    private static void Press(string button) => GameObject.Find(button).GetComponentInChildren<UnityEngine.UI.Button>().onClick.Invoke();

    /// <summary>A boss's chest: a reroll deals other relics for a charge, and the one picked is the one gained.</summary>
    private IEnumerator Reroll()
    {
        yield return Stage(Centre, Relic.SolidCore);
        RunState.AddRerolls(1 - RunState.Rerolls);
        RunRewards rewards = FindObjectOfType<RunRewards>();
        rewards.StartCoroutine(rewards.OpenChest(3));
        yield return new WaitForSecondsRealtime(1.2f);
        string[] first = Showing();
        yield return Shot("RelicChest");
        Press("REROLL");
        yield return new WaitForSecondsRealtime(1.2f);
        string[] second = Showing();
        yield return Shot("RelicChestRerolled");
        Press("Card 1");
        yield return new WaitForSecondsRealtime(1f);
        string gained = RunState.Relics.Count == 2 ? RunState.Relics[1].ToString() : "nothing";
        Check("Chest reroll", first.Length == 3 && second.Length == 3 && !System.Array.Exists(first, r => System.Array.IndexOf(second, r) >= 0)
              && RunState.Rerolls == 0 && System.Array.IndexOf(second, gained) >= 0, $"{string.Join(", ", first)} > {string.Join(", ", second)}; took {gained}, {RunState.Rerolls} rerolls left");

        ChoiceScreen.Card[][] looks = { new[] { Relics.Card(Relic.Thermos) },
            new[] { Relics.Card(Relic.RangeBucket), Relics.Card(Relic.CurlingStone), Relics.Card(Relic.ShotgunStart) } };
        for (int i = 0; i < looks.Length; i++)
        {
            rewards.StartCoroutine(ChoiceScreen.Shared.Choose("CHEST!", "+50 GOLD", looks[i], null, new ChoiceScreen.HandActions()));
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("RelicLook" + i);
            Press("SKIP");
            yield return new WaitForSecondsRealtime(1f);
        }

        // With only four left to find, a reroll shows the new one and fills up with the old ones.
        List<Relic> pool = Relics.Pool();
        foreach (Relic relic in pool.GetRange(4, pool.Count - 4)) RunState.AddRelic(relic);
        List<Relic> hand = Relics.Offer(3), next = Relics.Offer(3, hand);
        Check("Reroll near the end", next.Count == 3 && !hand.Contains(next[0]) && new HashSet<Relic>(next).Count == 3, $"{string.Join(", ", hand)} > {string.Join(", ", next)}");
    }

    private IEnumerator Run()
    {
        Application.runInBackground = true;
        ball = FindObjectOfType<Ball>();
        relics = RelicEffects.Active;
        ballHealth = ball.GetComponent<HealthController>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false; // no Magpies
        Get<TrickShots>(manager, "trickShots").Dispose(); // multi-kill gold would hide the relics' gold

        // The effects, at the tee where the camera is.
        Vector2 tee = ball.Body.position;
        relics.Gain(Relic.IceBucket);
        typeof(RelicEffects).GetMethod("HandleAbilityUsed", Hidden).Invoke(relics, new object[] { SpaceItem.Bump });
        yield return new WaitForSeconds(0.15f);
        yield return Shot("RelicIceBucket");
        yield return new WaitForSeconds(0.5f);
        SpriteFx.Spawn(HudArt.Default.Frames("Steam"), tee + Vector2.up * 0.6f, 8f, AbilityUtil.FxSortingLayer, 8);
        Dummy blown = MakeDummy(tee + Vector2.right * 3f);
        yield return new WaitForSeconds(0.1f);
        typeof(RelicEffects).GetMethod("Blast", Hidden).Invoke(relics, new object[] { blown.Health });
        yield return new WaitForSeconds(0.08f);
        yield return Shot("RelicShotgunStart");

        Wall(Centre + new Vector2(0f, HalfH + 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(0f, -HalfH - 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(HalfW + 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
        Wall(Centre + new Vector2(-HalfW - 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
        Vector2 right = Centre + new Vector2(5f, 0f);

        // ---- wall bounces
        float[] kept = new float[3];
        Relic[][] cores = { new Relic[0], new[] { Relic.SolidCore }, new[] { Relic.SpringLoadedCore } };
        for (int i = 0; i < 3; i++)
        {
            yield return Stage(right, cores[i]);
            ball.Shoot(Vector2.right, 0.7f);
            yield return WaitForBounce(1);
            kept[i] = ball.Body.velocity.magnitude / Get<float>(relics, "bounceSpeed");
        }

        Check("No core", kept[0] < 0.85f, $"keeps {kept[0]:0.00} of its speed");
        Check("Solid Core", Near(kept[1], 1f, 0.05f), $"keeps {kept[1]:0.00}");
        Check("Spring-Loaded Core", Near(kept[2], 1.15f, 0.05f), $"keeps {kept[2]:0.00}");

        float bounciness = ball.Bounciness;
        ball.Bounciness = Favors.MaxBounciness;
        GameObject corridor = Wall(Centre + new Vector2(0f, -2.5f), new Vector2(HalfW * 2f, 1f)); // leaves a 2-tile corridor below
        yield return Stage(Centre + new Vector2(0f, -4f), Relic.SolidCore, Relic.SpringLoadedCore, Relic.FollowThrough);
        ball.Shoot(new Vector2(0.2f, 1f), 1f);
        float launch = Get<float>(relics, "launchSpeed"), top = 0f, seconds = 0f;
        while (seconds < 60f && !(ball.IsStopped && seconds > 0.5f))
        {
            yield return new WaitForFixedUpdate();
            seconds += Time.fixedDeltaTime;
            top = Mathf.Max(top, ball.Body.velocity.magnitude);
        }

        Check("Corridor", ball.IsStopped && top <= launch * Relics.SpeedCap * 1.01f && Get<int>(relics, "bounces") > 5,
              $"rests after {seconds:0.0} s, {Get<int>(relics, "bounces")} bounces, top {top / launch:0.00}x launch, in the box: {Mathf.Abs(ball.Body.position.x - Centre.x) < HalfW}");
        Destroy(corridor);
        ball.Bounciness = bounciness;

        yield return Stage(right, Relic.HomingDimples);
        MakeDummy(Centre + new Vector2(3.5f, 2.5f));
        ball.Shoot(Vector2.right, 0.6f);
        yield return WaitForBounce(1);
        float angle = Vector2.SignedAngle(Vector2.left, ball.Body.velocity);
        Check("Homing Dimples", Near(Mathf.Abs(angle), Relics.HomingDegrees, 0.05f) && ball.Body.velocity.y > 0f, $"turned {angle:0.0} degrees");

        yield return Stage(right, Relic.RangeBucket);
        Dummy target = MakeDummy(Centre + new Vector2(4.5f, 0.95f));
        ball.Shoot(Vector2.right, 0.6f);
        yield return WaitForBounce(1);
        int thrown = FindObjectsOfType<StraightProjectile>().Length;
        yield return WaitForBounce(2);
        Check("Range Bucket", thrown == 2 && target.Hits.Exists(h => Near(h.Damage, 25f)), $"{thrown} balls, dummy hits: {string.Join(" ", target.Hits.ConvertAll(h => h.Damage.ToString("0")))}");

        // ---- ball damage
        yield return Stage(Centre);
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(40);
        baseline = target.Hits[0].Ratio;
        if (baseline > 13f) baseline /= 2f;
        Check("Plain hit", Near(baseline, 9f), $"{baseline:0.00} damage per unit of speed");

        yield return Stage(Centre, Relic.DownTheMiddle);
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(40);
        Check("Down the Middle", Near(FirstRatio(target, 1.4f), 1.4f), $"x{FirstRatio(target, 1.4f):0.00}");

        yield return Stage(right, Relic.DownTheMiddle, Relic.BankStatement, Relic.CrackedDriver);
        float max = ballHealth.MaximumHealth;
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.8f);
        yield return Steps(60);
        Check("Bank Statement + Cracked Driver", Near(FirstRatio(target, 1.55f), 1.55f), $"x{FirstRatio(target, 1.55f):0.00} after one bounce, max HP {max:0}");

        yield return Stage(Centre, Relic.QuickDraw);
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(40);
        float slow = FirstRatio(target, 1f);
        yield return Stage(Centre, Relic.QuickDraw);
        target = MakeDummy(Centre + Vector2.right * 3f);
        Set(relics, "readyAt", Time.time - 0.5f);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(40);
        Check("Quick Draw", Near(slow, 1f) && Near(FirstRatio(target, 1.25f), 1.25f), $"x{slow:0.00} slow, x{FirstRatio(target, 1.25f):0.00} quick");

        yield return Stage(Centre, Relic.SweetSpot);
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.95f);
        yield return Steps(40);
        float next = target.Hits.Count > 1 ? target.Hits[1].Ratio / baseline : 1f;
        Check("Sweet Spot", Near(FirstRatio(target, 1.7f), 1.7f) && (Near(next, 1f) || Near(next, 2f)), $"x{FirstRatio(target, 1.7f):0.00}, then x{next:0.00}");

        for (int i = 0; i < 2; i++)
        {
            yield return Stage(Centre, i == 0 ? new Relic[0] : new[] { Relic.BunkerBuster });
            GameObject sand = new GameObject("Sand");
            sand.transform.position = Centre;
            BoxCollider2D box = sand.AddComponent<BoxCollider2D>();
            box.isTrigger = true;
            box.size = Vector2.one * 2f;
            sand.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Sand, 4f, 0.7f, Vector2.zero);
            props.Add(sand);
            target = MakeDummy(Centre + Vector2.right * 3f);
            yield return Steps(3);
            float drag = ball.SurfaceDragMultiplier, power = ball.SurfacePowerMultiplier, wanted = i == 0 ? 1f : 1.3f;
            ball.Shoot(Vector2.right, 0.9f);
            yield return Steps(40);
            Check(i == 0 ? "Plain sand" : "Bunker Buster", Near(drag, i == 0 ? 4f : 1f) && Near(power, i == 0 ? 0.7f : 1f) && Near(FirstRatio(target, wanted), wanted),
                  $"drag x{drag:0.0}, power x{power:0.0}, damage x{FirstRatio(target, wanted):0.00}");
        }

        yield return Stage(Centre, Relic.FollowThrough);
        MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.7f);
        launch = Get<float>(relics, "launchSpeed");
        top = 0f;
        for (int i = 0; i < 40; i++)
        {
            yield return new WaitForFixedUpdate();
            if (Get<int>(relics, "followed") > 0) top = Mathf.Max(top, ball.Body.velocity.magnitude);
        }

        Check("Follow Through", top > launch && top <= launch * Relics.SpeedCap * 1.01f && Get<int>(relics, "followed") == 3, $"top {top / launch:0.00}x launch, {Get<int>(relics, "followed")} boosts");

        // ---- criticals
        yield return Stage(Centre, Relic.TrickShotManual);
        target = MakeDummy(Centre + Vector2.right * 3f);
        ball.Shoot(Vector2.right, 0.7f);
        Set(relics, "bounces", 3);
        yield return Steps(40);
        Check("Trick Shot Manual", Near(target.Hits[0].Ratio / baseline, 2f) && Get<bool>(relics, "manualUsed"), $"x{target.Hits[0].Ratio / baseline:0.00}, then x{target.Hits[1].Ratio / baseline:0.00}");

        int plain = 0, lucky = 0;
        yield return Stage(Centre);
        for (int i = 0; i < 20000; i++) if (RelicEffects.RollCrit()) plain++;
        yield return Stage(Centre, Relic.LuckyBallMarker);
        for (int i = 0; i < 20000; i++) if (RelicEffects.RollCrit()) lucky++;
        Check("Lucky Ball Marker", Near(plain / 20000f, 0.05f, 0.01f) && Near(lucky / 20000f, 0.2f, 0.015f), $"{plain / 200f:0.0}% crits, then {lucky / 200f:0.0}%");

        yield return Stage(Centre, Relic.DoubleEagle);
        target = MakeDummy(Centre + Vector2.up * 3f);
        target.Health.DamageTakenMultiplier = 0.5f;
        for (int i = 0; i < 300; i++)
        {
            float before = target.Health.CurrentHealth;
            target.Health.TakeDamage(100f);
            RelicEffects.CritLanded(target.Health, before, null);
        }

        yield return Steps(20);
        int echoes = target.Hits.Count - 300;
        Check("Double Eagle", echoes > 60 && echoes < 120 && target.Hits.TrueForAll(h => Near(h.Damage, 50f)), $"{echoes} of 300 struck again for the same damage");

        for (int i = 0; i < 2; i++)
        {
            yield return Stage(Centre, Relic.ClosingPutt);
            target = MakeDummy(Centre + Vector2.right * 3f, 1000f);
            bool first = true;
            float left = i == 0 ? 160f : 140f;
            target.Health.DamageFilters.Add(d => { if (!first) return i == 0 ? 0f : d; first = false; return 1000f - left; });
            ball.Shoot(Vector2.right, 0.7f);
            yield return Steps(40);
            Check($"Closing Putt at {left / 10f:0}%", target.Health.IsDead == (i == 1), target.Health.IsDead ? "finished off" : "still standing");
        }

        // ---- the rest
        yield return Stage(Centre, Relic.Headcover);
        List<float> taken = new List<float>();
        ballHealth.DamageTakenMultiplier = 1f;
        float difficulty = ballHealth.DifficultyMultiplier;
        ballHealth.DifficultyMultiplier = 1f;
        typeof(RelicEffects).GetMethod("Cover", Hidden).Invoke(relics, null);
        for (int i = 0; i < 2; i++)
        {
            float before = ballHealth.CurrentHealth;
            ballHealth.IsInvincible = false;
            ballHealth.TakeDamage(10f);
            taken.Add(before - ballHealth.CurrentHealth);
        }

        ballHealth.DifficultyMultiplier = difficulty;
        Check("Headcover", Near(taken[0], 5f) && Near(taken[1], 10f), $"took {taken[0]:0.0}, then {taken[1]:0.0}");

        yield return Stage(Centre, Relic.CoinOpBall);
        int gold = RunState.Gold;
        for (int i = 0; i < 12; i++)
        {
            Dummy victim = MakeDummy(Centre + Vector2.up * 4f, 10f);
            victim.Health.TakeDamage(20f);
            PlayerDamage.ReportBallKill(victim.Health);
        }

        Check("Coin-Op Ball", RunState.Gold - gold == 10, $"+{RunState.Gold - gold} gold for 12 kills");

        yield return Stage(Centre, Relic.SecondCaddie);
        ball.SpaceItem = SpaceItem.Bump;
        float bump = ball.SpaceCooldown;
        ball.SpaceItem = SpaceItem.Drop;
        Check("Second Caddie", Near(bump, 3f) && Near(ball.SpaceCooldown, 6f), $"Bump {bump:0.0} s, Drop {ball.SpaceCooldown:0.0} s");
        ball.SpaceItem = SpaceItem.Bump;

        yield return Stage(Centre, Relic.Fore);
        Dummy ahead = MakeDummy(Centre + new Vector2(3f, 0.8f)), behind = MakeDummy(Centre + Vector2.left * 2f);
        yield return Steps(1);
        ball.Shoot(Vector2.right, 0.2f);
        Check("Fore!", ahead.Hits.Count == 1 && Near(ahead.Hits[0].Damage, 15f) && EnemyStatus.IsFrozenNow(ahead.Health) && behind.Hits.Count == 0,
              $"ahead {ahead.Hits.Count} hit, stunned {EnemyStatus.IsFrozenNow(ahead.Health)}; behind {behind.Hits.Count}");

        yield return Stage(Centre, Relic.EagleEye);
        AimPreview line = ball.GetComponent<AimPreview>();
        Check("Eagle Eye", Relics.SinkGold(3, 10) == 9 && Relics.SinkGold(9, 10) == 3 && Relics.SinkGold(11, 10) == 0 && line.Bounces == 1,
              $"{Relics.SinkGold(3, 10)} / {Relics.SinkGold(9, 10)} / {Relics.SinkGold(11, 10)} gold, {line.Bounces} bounce at x{line.LengthMultiplier:0.0}");

        yield return Stage(Centre, Relic.ProvisionalBall);
        HoleManager holes = FindObjectOfType<HoleManager>();
        Set(holes, "mulliganLeft", true);
        List<float> revived = new List<float>();
        for (int i = 0; i < 2; i++)
        {
            ballHealth.IsInvincible = false;
            ballHealth.TakeDamage(1000000f);
            revived.Add(ballHealth.RemainingHealthPercentage);
        }

        float third = (float)typeof(HoleManager).GetMethod("Revive", Hidden).Invoke(holes, null);
        Check("Provisional Ball", Near(revived[0], 0.5f) && Near(revived[1], 0.5f) && third == 0f && !Get<bool>(holes, "mulliganLeft"),
              $"back at {revived[0]:0.00} (Mulligan), {revived[1]:0.00} (relic), then {third:0}");

        // ---- the ones courses open (whether this save has them open or not)
        yield return Stage(Centre, Relic.Thermos);
        ballHealth.DifficultyMultiplier = 1f;
        List<float> hp = new List<float>();
        foreach (int hole in new[] { 0, 0, -1 })
        {
            if (hole < 0) Set(relics, "thermosHole", -1); // the next hole
            foreach (float damage in new[] { 60000f, 20000f })
            {
                if (damage == 60000f) Set(ballHealth, "currentHealth", 100000f);
                ballHealth.IsInvincible = false;
                ballHealth.TakeDamage(damage);
                hp.Add(ballHealth.CurrentHealth);
            }
        }

        ballHealth.DifficultyMultiplier = difficulty;
        Check("Thermos", string.Join(" ", hp) == "40000 20015 40000 20000 40000 20015", string.Join(" ", hp));

        yield return Stage(Centre, Relic.IceBucket);
        Dummy close = MakeDummy(Centre + Vector2.up * 2.5f), distant = MakeDummy(Centre + Vector2.up * 4f);
        yield return Steps(2);
        typeof(Ball).GetField("nextSpaceTime", Hidden).SetValue(ball, 0f);
        bool bumped = ball.Bump(Vector2.down);
        float chilled = EnemyStatus.SpeedOf(close.Health), untouched = EnemyStatus.SpeedOf(distant.Health);
        Check("Ice Bucket", bumped && Near(chilled, 0.6f) && untouched == 1f, $"speed x{chilled:0.00} at 2.5 tiles, x{untouched:0.00} at 4");

        yield return Stage(Centre + Vector2.left * 4f, Relic.SnowballEffect);
        target = MakeDummy(Centre + Vector2.right * 2f);
        ball.Shoot(Vector2.right, 0.9f);
        yield return Steps(60);
        float grown = FirstRatio(target, 1.21f);
        Set(relics, "rolled", 100f);
        float most = relics.BallDamageMultiplier(target.Health);
        ball.Shoot(Vector2.left, 0.1f);
        float again = relics.BallDamageMultiplier(target.Health);
        Check("Snowball Effect", grown > 1.18f && grown < 1.25f && Near(most, 1.4f) && Near(again, 1f), $"x{grown:0.00} after about 5.4 tiles, x{most:0.00} at most, x{again:0.00} on a new shot");

        yield return Stage(Centre, Relic.CurlingStone);
        Dummy puck = MakeDummy(Centre + Vector2.right * 2f), pin = MakeDummy(Centre + Vector2.right * 3.6f);
        puck.Health.gameObject.AddComponent<AngryGoose>().enabled = false; // EnemyShove only moves kinds that walk
        ball.Shoot(Vector2.right, 0.5f);
        for (int i = 0; i < 60 && puck.Hits.Count == 0; i++) yield return new WaitForFixedUpdate();
        ball.Teleport(Centre + Vector2.left * 5f); // or it hits them again
        yield return Steps(30);
        float moved = puck.Health.transform.position.x - Centre.x - 2f;
        Check("Curling Stone", moved > 0.8f && pin.Hits.Count == 1 && Near(pin.Hits[0].Damage, 40f) && puck.Hits.Count == 2 && Near(puck.Hits[1].Damage, 40f),
              $"slid {moved:0.0} tiles; it took {puck.Hits.Count} hits, what it slammed into {pin.Hits.Count}");

        yield return Stage(Centre, Relic.FrozenRope);
        target = MakeDummy(Centre + Vector2.up * 3f);
        yield return Steps(2);
        RelicEffects.CritLanded(target.Health, target.Health.CurrentHealth, null);
        bool iced = EnemyStatus.Of(target.Health).IsIced;
        yield return Steps(55);
        Check("Frozen Rope", iced && !EnemyStatus.Of(target.Health).IsIced, $"frozen {iced}, and thawed after 1.1 s {!EnemyStatus.Of(target.Health).IsIced}");

        yield return Stage(Centre, Relic.ShotgunStart);
        Dummy shot = MakeDummy(Centre + Vector2.right * 3f, 10f), beside = MakeDummy(Centre + new Vector2(3f, 1.6f)), weak = MakeDummy(Centre + new Vector2(3f, -1.6f), 5f);
        Dummy beyond = MakeDummy(Centre + new Vector2(3f, 3.5f)), nextTo = MakeDummy(Centre + new Vector2(3f, -3.3f));
        ball.Shoot(Vector2.right, 0.7f);
        for (int i = 0; i < 60 && !shot.Health.IsDead; i++) yield return new WaitForFixedUpdate();
        Check("Shotgun Start", beside.Hits.Count == 1 && Near(beside.Hits[0].Damage, shot.Hits[0].Damage * 0.4f) && weak.Health.IsDead && beyond.Hits.Count == 0 && nextTo.Hits.Count == 0,
              $"a kill for {shot.Hits[0].Damage:0} dealt {(beside.Hits.Count > 0 ? beside.Hits[0].Damage : 0f):0} beside it; {beyond.Hits.Count} hits out of range, {nextTo.Hits.Count} from a kill it made");

        // ---- relics that need blessings
        BallAbilities build = ball.GetComponent<BallAbilities>();
        AbilityDefinition Blessing(string asset) => Resources.Load<AbilityDefinition>("Blessings/" + asset);
        yield return Stage(Centre);
        int without = Relics.Offer(99).Count, open = System.Array.FindAll(Relics.All, Relics.IsUnlocked).Length; // some wait for a course
        AbilityDefinition bolt = Blessing("ChainLightning"), fire = Blessing("FireTrail"), blade = Blessing("Shuriken");

        yield return Stage(Centre, Relic.IcePick);
        Dummy cold = MakeDummy(right);
        EnemyStatus.Of(cold.Health).Chill(0.3f, 10f);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(60);
        Check("Ice Pick", Near(FirstRatio(cold, 1.6f), 1.6f), $"x{FirstRatio(cold, 1.6f):0.00} on a chilled enemy");

        yield return Stage(Centre, Relic.LooseGravity);
        Dummy marked = MakeDummy(right);
        EnemyStatus.Of(marked.Health).Mark(0.25f, 10f, null, null);
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(60);
        Check("Loose Gravity", Near(FirstRatio(marked, 1.75f), 1.75f), $"x{FirstRatio(marked, 1.75f):0.00} on an enemy with a +25% mark");

        yield return Stage(Centre, Relic.JumperCables);
        Dummy wired = MakeDummy(right);
        for (int i = 0; i < 4; i++) AbilityUtil.Damage(wired.Health, 1f, source: bolt);
        AbilityUtil.Damage(wired.Health, 1f, source: fire);
        wired.Hits.Clear();
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(60);
        Check("Jumper Cables", Near(FirstRatio(wired, 1.2f), 1.2f) && Get<int>(relics, "cableHits") == 0, $"x{FirstRatio(wired, 1.2f):0.00} after 4 lightning hits");

        yield return Stage(Centre, Relic.Matchbook);
        Dummy lit = MakeDummy(right);
        EnemyStatus.Of(lit.Health).Burn(10f, 3f, fire);
        ball.Shoot(Vector2.right, 0.9f);
        yield return Steps(40);
        int at = lit.Hits.FindIndex(h => h.Damage > 60f); // the ball's hit
        float rest = at >= 0 && at + 1 < lit.Hits.Count ? lit.Hits[at + 1].Damage : 0f;
        Check("Matchbook", rest >= 20f && !EnemyStatus.Of(lit.Health).IsBurning, $"{at} ticks, then {rest:0} at once; still burning: {EnemyStatus.Of(lit.Health).IsBurning}");

        yield return Stage(Centre, Relic.PrayerBeads);
        Dummy judged = MakeDummy(right);
        yield return Steps(2);
        ballHealth.IsInvincible = false;
        ballHealth.TakeDamage(1000f);
        ballHealth.AddHealth(25f);
        yield return Steps(100);
        Check("Prayer Beads", judged.Hits.Count == 2 && judged.Hits.TrueForAll(h => Near(h.Damage, 30f)), $"{judged.Hits.Count} bolts for 25 HP");

        yield return Stage(Centre, Relic.Whetstone);
        int honed = 0, others = 0;
        for (int i = 0; i < 20000; i++) { honed += RelicEffects.RollCrit(blade) ? 1 : 0; others += RelicEffects.RollCrit(fire) ? 1 : 0; }
        Check("Whetstone", Near(honed / 20000f, 0.25f, 0.02f) && Near(others / 20000f, 0.05f, 0.02f), $"{honed / 200f:0.0}% for weapons, {others / 200f:0.0}% for fire");

        yield return Stage(Centre, Relic.MatchingSet, Relic.PracticeSwing);
        AbilityDefinition ward = Blessing("HaloWard"), smite = Blessing("Smite");
        build.Upgrade(smite);
        float one = RelicEffects.BlessingDamageMultiplier(smite);
        int some = Relics.Offer(99).Count;
        build.Upgrade(ward);
        float two = RelicEffects.BlessingDamageMultiplier(smite), other = RelicEffects.BlessingDamageMultiplier(fire);
        Check("Matching Set", one == 1f && Near(two, 1.25f) && other == 1f, $"x{one:0.00} with one holy, x{two:0.00} with two, x{other:0.00} for fire");
        Check("Offered when useful", without == open - 8 && some == open - 2 - 5, $"{without} without blessings, {some} with one holy and two relics owned");

        Dictionary<AbilityDefinition, float> timers = Get<Dictionary<AbilityDefinition, float>>(build, "tickTimers");
        Dummy mark = MakeDummy(Centre + Vector2.right * 2f);
        yield return Steps(1);
        timers[smite] = 0f;
        ball.Shoot(Vector2.right, 0.7f);
        float ticked = 0f;
        for (int i = 0; i < 60 && mark.Hits.Count == 0; i++) { ticked = timers[smite]; yield return new WaitForFixedUpdate(); }
        Check("Practice Swing", timers[smite] - ticked >= 1f && timers[smite] - ticked < 1.1f, $"the timer went from {ticked:0.00} to {timers[smite]:0.00}");
        foreach (string list in new[] { "owned", "active" }) Get<List<AbilityDefinition>>(build, list).Clear();
        Get<Dictionary<AbilityDefinition, int>>(build, "levels").Clear();

        // ---- chests
        yield return Stage(Centre, Relic.SolidCore);
        int[] tiers = new int[3];
        bool repeat = false;
        for (int i = 0; i < 5000; i++)
        {
            Relic offered = Relics.Offer(1)[0];
            repeat |= offered == Relic.SolidCore;
            tiers[(int)Relics.RarityOf(offered)]++;
        }

        yield return Reroll();
        yield return Stage(Centre, Relics.All);
        bool missing = false;
        foreach (Relic relic in Relics.All) missing |= Relics.Icon(relic) == null;
        Check("Offers", !repeat && Relics.Offer(3).Count == 0 && !missing,
              $"{tiers[0] / 50f:0}% Common, {tiers[1] / 50f:0}% Rare, {tiers[2] / 50f:0}% Epic; none with all {Relics.All.Length} owned; icons missing: {missing}");

        yield return Stage(Centre);
        log.AppendLine("# done");
        File.WriteAllText(OutFile, log.ToString());
        Done = true;
    }
}
