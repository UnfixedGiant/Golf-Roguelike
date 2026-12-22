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

    private IEnumerator Run()
    {
        Application.runInBackground = true;
        ball = FindObjectOfType<Ball>();
        relics = RelicEffects.Active;
        ballHealth = ball.GetComponent<HealthController>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false; // no Magpies
        Get<TrickShots>(manager, "trickShots").Dispose(); // multi-kill gold would hide the relics' gold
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
        Check("Second Caddie", Near(ball.SpaceCooldown, 3f), $"{ball.SpaceCooldown:0.0} s");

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

        // ---- chests
        yield return Stage(Centre, Relic.SolidCore);
        int[] tiers = new int[3];
        bool repeat = false;
        for (int i = 0; i < 5000; i++)
        {
            Relic offered = Relics.Offer().Value;
            repeat |= offered == Relic.SolidCore;
            tiers[(int)Relics.RarityOf(offered)]++;
        }

        yield return Stage(Centre, Relics.All);
        bool missing = false;
        foreach (Relic relic in Relics.All) missing |= Relics.Icon(relic) == null;
        Check("Offers", !repeat && Relics.Offer() == null && !missing,
              $"{tiers[0] / 50f:0}% Common, {tiers[1] / 50f:0}% Rare, {tiers[2] / 50f:0}% Epic; none with all {Relics.All.Length} owned; icons missing: {missing}");

        yield return Stage(Centre);
        log.AppendLine("# done");
        File.WriteAllText(OutFile, log.ToString());
        Done = true;
    }
}
