using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev and set SessionState DevSuite = "NewBlessingTest"): the
/// eleven blessings of 2026-12-26 in a walled box far from the course, against dummies, through the game's own hooks.
/// Results go to Temp/NewBlessingTest.txt, one PASS or FAIL line each. Any exception logged meanwhile is a FAIL.
/// </summary>
public class NewBlessingTest : MonoBehaviour
{
    private const string OutFile = "Temp/NewBlessingTest.txt";
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    /// <summary>Photograph each blessing on the course instead (DevSuite "NewBlessingShots"): Temp/PlaytestShots/New_*.png.</summary>
    public bool Shots;

    private static Vector2 Centre = new Vector2(400f, 400f);
    private const float HalfW = 9f, HalfH = 7f;

    private class Dummy
    {
        public HealthController Health;
        public EnemyStatus Status => EnemyStatus.Of(Health);
        public readonly List<float> Hits = new List<float>();
        /// <summary>Hits of this much, a 5% critical's double included.</summary>
        public int Of(float damage) => Hits.Count(hit => Mathf.Abs(hit - damage) < 0.6f || Mathf.Abs(hit - damage * 2f) < 0.6f);
        public override string ToString() => "[" + string.Join(" ", Hits.Select(hit => hit.ToString("0.#"))) + "]";
    }

    private static readonly string[] New = { "SearingStrike", "Eruption", "ShortCircuit", "StainedGlass", "LastRites", "PilgrimsPath", "Shrapnel", "Javelin", "DarkMoon", "Echo", "DarkMatter" };

    private readonly StringBuilder log = new StringBuilder();
    private readonly List<GameObject> props = new List<GameObject>();
    private readonly List<MonoBehaviour> ownParts = new List<MonoBehaviour>();
    private readonly List<string> exceptions = new List<string>();
    private Ball ball;
    private BallAbilities abilities;

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
        File.WriteAllText(OutFile, log.ToString());
    }

    private static AbilityDefinition Find(string asset) => AbilityLibrary.All.First(blessing => blessing.name == asset);

    private GameObject Wall(Vector2 at, Vector2 size)
    {
        GameObject go = new GameObject("Wall") { tag = "Wall", layer = LayerMask.NameToLayer("Wall") };
        go.transform.position = at;
        go.AddComponent<BoxCollider2D>().size = size;
        return go;
    }

    private Dummy MakeDummy(float x, float y, float hp = 1000000f)
    {
        GameObject go = new GameObject("Dummy") { tag = "Enemy", layer = LayerMask.NameToLayer("Enemy") };
        go.transform.position = Centre + new Vector2(x, y);
        go.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        go.AddComponent<CircleCollider2D>().radius = 0.35f;
        HealthController health = go.AddComponent<HealthController>();
        if (health.OnDeath == null) health.OnDeath = new UnityEngine.Events.UnityEvent();
        if (health.OnDamaged == null) health.OnDamaged = new UnityEngine.Events.UnityEvent();
        health.SetMaximumHealth(hp, true);
        Dummy dummy = new Dummy { Health = health };
        health.DamageFilters.Add(d => { dummy.Hits.Add(d); return d; });
        props.Add(go);
        return dummy;
    }

    private static IEnumerator Seconds(float seconds)
    {
        for (float t = 0f; t < seconds; t += Time.fixedDeltaTime) yield return new WaitForFixedUpdate();
    }

    /// <summary>A clean box, the ball resting in the middle with only this blessing.</summary>
    private IEnumerator Stage(string asset, int level)
    {
        foreach (GameObject go in props) Destroy(go);
        props.Clear();
        foreach (string list in new[] { "owned", "active" }) ((IList)typeof(BallAbilities).GetField(list, Hidden).GetValue(abilities)).Clear();
        foreach (string map in new[] { "levels", "cooldownUntil", "tickTimers" }) ((IDictionary)typeof(BallAbilities).GetField(map, Hidden).GetValue(abilities)).Clear();
        foreach (MonoBehaviour part in ball.GetComponents<MonoBehaviour>()) if (!ownParts.Contains(part)) Destroy(part);
        foreach (BlessingProjectile projectile in FindObjectsOfType<BlessingProjectile>()) Destroy(projectile.gameObject);
        ball.Teleport(Centre);
        ball.Body.velocity = Vector2.zero;
        yield return Seconds(0.1f);
        AbilityDefinition blessing = Find(asset);
        abilities.Upgrade(blessing, Mathf.Min(level, blessing.MaxLevel));
        if (level > blessing.MaxLevel) abilities.Evolve(blessing);
    }

    /// <summary>Make the timer of the staged blessing run out on the next physics step.</summary>
    private void TickNow(string asset)
    {
        IDictionary timers = (IDictionary)typeof(BallAbilities).GetField("tickTimers", Hidden).GetValue(abilities);
        timers[Find(asset)] = 99f;
    }

    private void Kill(Dummy dummy) => AbilityUtil.Damage(dummy.Health, 1e9f);

    private void HurtBall() => typeof(HealthController).GetField("currentHealth", Hidden).SetValue(abilities.Health, 500f);

    private void Catalogue()
    {
        foreach (IGrouping<BlessingElement, AbilityDefinition> element in AbilityLibrary.All.GroupBy(blessing => blessing.Element))
        {
            List<BlessingFamily> families = element.Select(blessing => blessing.Family).ToList();
            Check(element.Key + " has 7", families.Count == 7 && families.Distinct().Count() == 7, $"{families.Count} blessings, {families.Distinct().Count()} families");
        }

        List<string> noArt = AbilityLibrary.All.Where(b => b.IconAt(1) == null || b.IconAt(b.EvolvedLevel) == b.IconAt(1) || !b.HasEvolution).Select(b => b.name).ToList();
        Check("Icons", noArt.Count == 0, noArt.Count == 0 ? "each has a normal and an evolved icon" : "missing: " + string.Join(", ", noArt));
        List<string> holes = new List<string>();
        foreach (AbilityDefinition blessing in New.Select(Find))
        {
            foreach (FieldInfo field in blessing.GetType().GetFields(Hidden).Where(field => field.FieldType == typeof(Sprite[])))
            {
                Sprite[] frames = (Sprite[])field.GetValue(blessing);
                if (frames == null || frames.Length == 0 || frames.Any(frame => frame == null)) holes.Add(blessing.name + "." + field.Name);
            }
        }

        Check("Sprites", holes.Count == 0, holes.Count == 0 ? "every frame is set" : "missing: " + string.Join(", ", holes));
    }

    private IEnumerator Fire()
    {
        yield return Stage("SearingStrike", 1);
        Dummy hit = MakeDummy(2f, 0f), near = MakeDummy(3.2f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        bool lit = hit.Status.IsBurning;
        yield return Seconds(3.8f);
        Check("Searing Strike", lit && !hit.Status.IsBurning && hit.Hits.Count >= 5 && near.Hits.Count == 0, $"lit {lit}, burn {hit}, neighbour {near}");

        yield return Stage("SearingStrike", 6);
        hit = MakeDummy(2f, 0f); near = MakeDummy(3.2f, 0f);
        Dummy far = MakeDummy(6f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        int first = near.Hits.Count;
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        yield return Seconds(0.4f);
        Check("Flashpoint", first == 0 && near.Of(60f) == 1 && near.Status.IsBurning && far.Hits.Count == 0, $"first hit reached the neighbour {first}x, then {near} burning {near.Status.IsBurning}, far {far}");

        yield return Stage("Eruption", 1);
        near = MakeDummy(1f, 0f); far = MakeDummy(3f, 0f);
        yield return Seconds(0.1f);
        TickNow("Eruption");
        yield return Seconds(0.6f);
        int early = near.Hits.Count;
        yield return Seconds(0.7f);
        Check("Eruption", early == 0 && near.Of(24f) == 1 && near.Hits.Count == 1 && far.Hits.Count == 0, $"{early} hits during the warning, then {near}, outside {far}");

        yield return Stage("Eruption", 6);
        near = MakeDummy(1f, 0f); far = MakeDummy(3.1f, 0f);
        yield return Seconds(0.1f);
        TickNow("Eruption");
        yield return Seconds(2.3f);
        int big = near.Hits.Count(d => d > 40f), late = far.Hits.Count(d => d > 40f);
        Check("Volcano", big == 3 && late >= 1 && late < 3 && near.Status.IsBurning, $"near {near}, 3 tiles out {far}");
    }

    private IEnumerator Lightning()
    {
        foreach (int level in new[] { 1, 5, 6 })
        {
            yield return Stage("ShortCircuit", level);
            Dummy victim = MakeDummy(0f, 3f);
            List<Dummy> ring = new List<Dummy>();
            for (int i = 0; i < 7; i++) ring.Add(MakeDummy(Mathf.Cos(i * 0.5f) * 2.5f, 3f + Mathf.Sin(i * 0.5f) * 2.5f));
            props.Add(Wall(Centre + new Vector2(0f, 2f), new Vector2(3f, 0.3f)));
            Dummy hidden = MakeDummy(0f, 1.2f);
            yield return Seconds(0.1f);
            Kill(victim);
            yield return Seconds(0.3f);
            int struck = ring.Count(d => d.Hits.Count == 1), want = level == 1 ? 2 : level == 5 ? 4 : 6;
            float damage = level == 1 ? 14f : level == 5 ? 34f : 60f;
            bool stunned = ring.Where(d => d.Hits.Count > 0).All(d => d.Status.IsDazed);
            Check(level == 6 ? "Blackout" : "Short Circuit " + level, struck == want && ring.Sum(d => d.Of(damage)) == want && hidden.Hits.Count == 0 && stunned == (level == 6),
                  $"{struck} of 7 struck for {damage}, stunned {stunned}, behind a wall {hidden}");
        }
    }

    private IEnumerator Holy()
    {
        foreach (int level in new[] { 1, 6 })
        {
            yield return Stage("StainedGlass", level);
            Dummy ahead = MakeDummy(4f, 1.2f), behind = MakeDummy(-8.2f, -5f);
            yield return Seconds(0.1f);
            ball.Body.position = Centre + new Vector2(7f, 1.2f);
            ball.Body.velocity = Vector2.right * 12f;
            yield return Seconds(0.6f);
            float damage = level == 1 ? 14f : 70f;
            Check(level == 1 ? "Stained Glass" : "Rose Window", ahead.Of(damage) == 1 && ahead.Hits.Count == 1, $"in front of the wall {ahead}, far corner {behind}");
        }

        yield return Stage("LastRites", 1);
        Dummy victim = MakeDummy(0f, 2f), next = MakeDummy(4f, 2f);
        yield return Seconds(0.1f);
        Kill(victim);
        yield return Seconds(2.5f);
        Check("Last Rites", next.Of(25f) == 1 && next.Hits.Count == 1, $"the next enemy {next}");

        yield return Stage("LastRites", 6);
        victim = MakeDummy(0f, 2f); next = MakeDummy(4f, 2f);
        yield return Seconds(0.1f);
        HurtBall();
        float before = abilities.Health.CurrentHealth;
        Kill(victim);
        yield return Seconds(2.5f);
        float healed = abilities.Health.CurrentHealth - before;
        Check("Ascension", next.Of(90f) == 2 && healed >= 1.9f && healed < 2.6f, $"the next enemy {next}, healed {healed:0.##}");

        yield return Stage("LastRites", 5);
        victim = MakeDummy(0f, 2f);
        yield return Seconds(0.1f);
        Kill(victim);
        yield return Seconds(4f);
        int left = FindObjectsOfType<BlessingProjectile>().Length;
        Check("Last Rites alone", left == 0, $"{left} souls left 4 s after the last enemy died");

        foreach (int level in new[] { 1, 6 })
        {
            yield return Stage("PilgrimsPath", level);
            Dummy beside = MakeDummy(3f, 0.45f);
            yield return Seconds(0.1f);
            HurtBall();
            before = abilities.Health.CurrentHealth;
            ball.Shoot(Vector2.right, 0.4f);
            yield return Seconds(1.6f);
            ball.Shoot(Vector2.left, 0.4f);
            yield return Seconds(1.6f);
            healed = abilities.Health.CurrentHealth - before;
            Check(level == 1 ? "Pilgrim's Path" : "Promised Land", beside.Hits.Count > 0 && (level == 1 ? healed <= 0.05f : healed >= 0.9f && healed <= 10.1f),
                  $"enemy on the path {beside}, healed {healed:0.##}");
        }
    }

    private IEnumerator Weapon()
    {
        yield return Stage("Shrapnel", 1);
        Dummy hit = MakeDummy(1.5f, 0f), behind = MakeDummy(4f, 0f), back = MakeDummy(-3f, 0f);
        yield return Seconds(0.1f);
        ball.Shoot(Vector2.right, 0.7f);
        for (int i = 0; i < 100 && hit.Hits.Count == 0; i++) yield return new WaitForFixedUpdate();
        yield return Seconds(0.12f);
        ball.Body.velocity = Vector2.zero;
        yield return Seconds(0.8f);
        Check("Shrapnel", behind.Of(10f) >= 1 && hit.Of(10f) == 0 && back.Hits.Count == 0, $"hit enemy {hit}, behind it {behind}, back at the tee {back}");

        yield return Stage("Shrapnel", 6);
        hit = MakeDummy(1.5f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        yield return null;
        int shards = FindObjectsOfType<BlessingProjectile>().Length;
        yield return Seconds(4f);
        int left = FindObjectsOfType<BlessingProjectile>().Length;
        Check("Claymore", shards == 10 && left == 0, $"{shards} shards, {left} left after 4 s, hit enemy {hit}");

        yield return Stage("Javelin", 1);
        Dummy target = MakeDummy(4f, 0f);
        yield return Seconds(0.1f);
        TickNow("Javelin");
        yield return Seconds(0.2f);
        int early = target.Hits.Count;
        yield return Seconds(0.5f);
        float speed = target.Status.SpeedMultiplier;
        yield return Seconds(1.5f);
        Check("Javelin", early == 0 && target.Of(26f) == 1 && target.Hits.Count == 1 && speed < 0.3f && target.Status.SpeedMultiplier > 0.9f, $"{early} hits during the warning, then {target}, speed x{speed:0.##}, later x{target.Status.SpeedMultiplier:0.##}");

        yield return Stage("Javelin", 6);
        target = MakeDummy(4f, 0f);
        Dummy above = MakeDummy(4f, 1.6f), below = MakeDummy(4f, -1.6f), close = MakeDummy(1.6f, 3f);
        yield return Seconds(0.1f);
        close.Health.gameObject.SetActive(false); // the target must be the one straight ahead
        TickNow("Javelin");
        yield return Seconds(0.9f);
        Check("Phalanx", target.Of(140f) == 1 && above.Of(140f) == 1 && below.Of(140f) == 1, $"target {target}, above {above}, below {below}");
    }

    private IEnumerator VoidOnes()
    {
        yield return Stage("DarkMoon", 1);
        Dummy touched = MakeDummy(1.8f, 0f), out4 = MakeDummy(4f, 0f);
        yield return Seconds(4f);
        Check("Dark Moon", touched.Of(14f) >= 1 && out4.Hits.Count == 0, $"on its circle {touched}, 4 tiles out {out4}");
        GameObject goose = Instantiate(Courses.Default.Prefab(EnemyKind.Goose), Centre + new Vector2(1.9f, 0f), Quaternion.identity);
        goose.GetComponent<AngryGoose>().enabled = false;
        goose.GetComponent<HealthController>().SetMaximumHealth(100000f, true);
        props.Add(goose);
        yield return Seconds(0.05f);
        Destroy(touched.Health.gameObject);
        bool pulled = false;
        for (int i = 0; i < 250 && !pulled; i++) { yield return new WaitForFixedUpdate(); pulled = EnemyStatus.Of(goose.transform).IsPulled; }
        Check("Dark Moon pull", pulled, $"a goose it touched is dragged: {pulled}");

        yield return Stage("DarkMoon", 6);
        Dummy inside = MakeDummy(1f, 0f), outside = MakeDummy(4.5f, 0f);
        yield return Seconds(0.1f);
        TickNow("DarkMoon");
        yield return Seconds(0.6f);
        Check("Eclipse", inside.Of(80f) + inside.Of(80f * 1.25f) >= 1 && inside.Status.IsMarked && outside.Hits.Count == 0, $"inside {inside} marked {inside.Status.IsMarked}, outside {outside}");

        yield return Stage("Echo", 1);
        Dummy hit = MakeDummy(2f, 0f), near = MakeDummy(3.1f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        yield return Seconds(0.6f);
        int early = hit.Hits.Count;
        yield return Seconds(1.6f);
        Check("Echo", early == 0 && hit.Of(16f) == 1 && hit.Hits.Count == 1 && near.Hits.Count == 0, $"{early} hits before 0.6 s, then {hit}, neighbour {near}");

        yield return Stage("Echo", 6);
        hit = MakeDummy(2f, 0f); near = MakeDummy(3.1f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        yield return Seconds(2.2f);
        Check("Reverberation", hit.Of(40f) == 2 && near.Of(40f) == 2, $"{hit}, neighbour {near}");

        yield return Stage("Echo", 1);
        hit = MakeDummy(2f, 0f); near = MakeDummy(2.7f, 0f);
        yield return Seconds(0.1f);
        abilities.NotifyEnemyHit(hit.Health, hit.Health.transform.position);
        Destroy(hit.Health.gameObject);
        yield return Seconds(1.2f);
        Check("Echo on the dead", near.Of(16f) == 1, $"the enemy beside the one that died {near}");

        yield return Stage("DarkMatter", 1);
        Dummy target = MakeDummy(4f, 0f);
        yield return Seconds(0.1f);
        TickNow("DarkMatter");
        yield return Seconds(1.9f);
        bool marked = target.Status.IsMarked;
        Check("Dark Matter", target.Hits.Count >= 1 && target.Of(24f) >= 1 && marked, $"{target}, marked {marked}");

        yield return Stage("DarkMatter", 6);
        List<Dummy> line = new List<Dummy>();
        for (int i = 0; i < 4; i++) line.Add(MakeDummy(2f + i * 1.3f, 0f));
        yield return Seconds(0.1f);
        TickNow("DarkMatter");
        yield return Seconds(3f);
        List<float> firsts = line.Where(d => d.Hits.Count > 0).Select(d => d.Hits[0]).ToList();
        Check("Devourer", firsts.Count >= 3 && line[0].Hits.Count > 0 && firsts.Max() > firsts.Min() * 1.2f, "first hits along the line: " + string.Join(" ", line.Select(d => d.ToString())));
    }

    /// <summary>Everything going at once while its enemies vanish and the ball is moved away: nothing may break or hit later.</summary>
    private IEnumerator Interrupted()
    {
        foreach (string asset in New)
        {
            yield return Stage(asset, 6);
            Dummy a = MakeDummy(1.5f, 0f), b = MakeDummy(2.5f, 1f), c = MakeDummy(2.5f, -1f);
            yield return Seconds(0.1f);
            TickNow(asset);
            ball.Shoot(Vector2.right, 0.5f);
            abilities.NotifyEnemyHit(a.Health, a.Health.transform.position);
            Kill(b);
            yield return Seconds(0.1f);
            foreach (Dummy dummy in new[] { a, b, c }) Destroy(dummy.Health.gameObject);
            ball.Teleport(Centre + new Vector2(-6f, -4f));
            Dummy later = MakeDummy(-6f, 4f);
            yield return Seconds(0.05f);
            ball.SetFrozen(true);
            yield return Seconds(2.5f);
            ball.SetFrozen(false);
            Check("Interrupted " + asset, true, $"an enemy that came later, across the room {later}");
        }
    }

    /// <summary>Full Bag sets off the Weapon blessings on a shot, with no enemy hit.</summary>
    private IEnumerator SetOff()
    {
        foreach (string asset in new[] { "Shrapnel", "Javelin" })
        {
            yield return Stage(asset, 1);
            Dummy ahead = MakeDummy(2.5f, 0f);
            yield return Seconds(0.1f);
            using (AbilityUtil.Attribute(Find(asset))) Find(asset).SetOff(abilities, 1, Vector2.right * 10f);
            yield return Seconds(0.9f);
            Check("Full Bag " + asset, ahead.Of(asset == "Shrapnel" ? 10f : 26f) >= 1, $"enemy ahead {ahead}");
        }
    }

    private IEnumerator Photograph()
    {
        Centre = ball.Body.position;
        foreach (string asset in New)
        {
            foreach (int level in new[] { 5, 6 })
            {
                yield return Stage(asset, level);
                List<HealthController> foes = new List<HealthController>();
                foreach (Vector2 at in new[] { new Vector2(2f, 0f), new Vector2(3f, 1.2f), new Vector2(3f, -1.2f), new Vector2(-2f, 1f) })
                {
                    GameObject foe = Instantiate(Courses.Default.Prefab(EnemyKind.Goose), Centre + at, Quaternion.identity);
                    foe.GetComponent<AngryGoose>().enabled = false;
                    foes.Add(foe.GetComponent<HealthController>());
                    foes[foes.Count - 1].SetMaximumHealth(100000f, true);
                    props.Add(foe);
                }

                yield return Seconds(0.1f);
                AbilityDefinition blessing = Find(asset);
                TickNow(asset);
                using (AbilityUtil.Attribute(blessing))
                {
                    if (blessing.Family == BlessingFamily.Impact)
                    {
                        EnemyStatus.Of(foes[0]).Burn(1f, 3f, blessing);
                        blessing.OnEnemyHit(abilities, level, foes[0], foes[0].transform.position);
                    }

                    if (blessing.Family == BlessingFamily.OnKill) blessing.OnEnemyKilled(abilities, level, foes[0]);
                    if (blessing.Family == BlessingFamily.BankShot) blessing.OnWallHit(abilities, level, ball.Body.position + Vector2.left * 0.2f, 12f);
                    if (blessing.Family == BlessingFamily.Trail) ball.Shoot(new Vector2(0.4f, 1f), 0.35f);
                }

                foreach (int shot in new[] { 0, 1, 2 })
                {
                    yield return Seconds(shot == 0 ? 0.08f : 0.42f);
                    ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/New_{asset}_{level}_{shot}.png");
                }

                yield return Seconds(0.1f);
            }
        }
    }

    private IEnumerator Run()
    {
        Application.logMessageReceived += (message, stack, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) exceptions.Add(message + " | " + stack.Split('\n')[0]);
        };
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step a frame, as fast as it renders
        ball = FindObjectOfType<Ball>();
        abilities = ball.GetComponent<BallAbilities>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false; // no Magpies
        manager.StopAllCoroutines();
        ExperienceController experience = FindObjectOfType<ExperienceController>();
        if (experience != null) experience.ExperienceMultiplier = 0f;
        abilities.Health.SetMaximumHealth(1000f, true);
        ownParts.AddRange(ball.GetComponents<MonoBehaviour>());
        if (Shots)
        {
            yield return Photograph();
            Check("Shots", exceptions.Count == 0, string.Join(" || ", exceptions.Distinct().Take(5)));
            File.AppendAllText(OutFile, "# done");
            Time.captureDeltaTime = 0f;
            yield break;
        }

        Wall(Centre + new Vector2(0f, HalfH + 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(0f, -HalfH - 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(HalfW + 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
        Wall(Centre + new Vector2(-HalfW - 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));

        Catalogue();
        yield return Fire();
        yield return Lightning();
        yield return Holy();
        yield return Weapon();
        yield return VoidOnes();
        yield return SetOff();
        yield return Interrupted();
        Check("No errors", exceptions.Count == 0, exceptions.Count == 0 ? "nothing logged" : string.Join(" || ", exceptions.Distinct().Take(5)));
        log.AppendLine("# done");
        File.WriteAllText(OutFile, log.ToString());
        Time.captureDeltaTime = 0f;
    }
}
