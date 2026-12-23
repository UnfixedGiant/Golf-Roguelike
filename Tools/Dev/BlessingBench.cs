using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev to run, start a run, AddComponent, Begin()): benchmarks each blessing at level 1, level 5
/// and evolved in a walled test box far from the course. A bot shoots the ball at the nearest of
/// six tees (fixed HP, respawned when killed); it records each blessing's damage per second, the
/// ball's own damage, kills, healing and damage taken. Results go to Temp/BlessingBench.txt.
/// </summary>
public class BlessingBench : MonoBehaviour
{
    public float Seconds = 25f;
    public float EnemyHealth = 250f;
    public int Enemies = 6;
    public float Power = 0.55f;
    public string Only;              // comma-separated asset names, empty = all
    public string Levels = "1,5,6";  // 6 = evolved
    /// <summary>Bench the legendaries instead: a level 3 pair of each element, without and with its legendary.</summary>
    public bool Legends;
    public string OutFile = "Temp/BlessingBench.txt";
    public bool Done;

    private static readonly Vector2 Centre = new Vector2(400f, 400f);
    private const float HalfW = 7f, HalfH = 5f;

    private Ball ball;
    private BallAbilities abilities;
    private HealthController ballHealth;
    private GameObject teePrefab;
    private readonly List<HealthController> enemies = new List<HealthController>();
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<MonoBehaviour> ownParts = new List<MonoBehaviour>(); // the ball's before any blessing
    private int kills;
    private float healed, taken, lastHp;
    private GameObject arena;
    private string[] pair;
    private bool withLegend;

    public void Begin()
    {
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Time.captureDeltaTime = 0.02f; // one physics step per frame, as fast as the editor can go
        ball = FindObjectOfType<Ball>();
        abilities = ball.GetComponent<BallAbilities>();
        ballHealth = ball.GetComponent<HealthController>();
        teePrefab = Resources.Load<CourseDefinition>("Courses/Forest").Prefab(EnemyKind.Tee);
        ExperienceController xp = FindObjectOfType<ExperienceController>();
        if (xp != null) xp.ExperienceMultiplier = 0f;
        ownParts.AddRange(ball.GetComponents<MonoBehaviour>());
        BuildArena();
        AbilityUtil.EnemyKilled += h => kills++;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"# {System.DateTime.Now}  {Seconds}s per run, {Enemies} tees at {EnemyHealth} HP, power {Power}");
        sb.AppendLine("name\tlevel\tbless_dps\tball_dps\tkills\theal_ps\ttaken_ps");
        File.WriteAllText(OutFile, sb.ToString());

        if (Legends)
        {
            foreach (string trio in Only.Contains("+") ? new[] { Only.Replace('+', ',') } : new[] { "Fireball,InfernalSpinner,EternalFlame", "IceShards,FrostOrbit,AbsoluteZero", "ChainLightning,BallLightning,Thunderhead",
                                            "Sanctuary,Smite,Grace", "FlyingSword,Boomerang,FullBag", "GravityWell,BlackHole,BlackHoleInOne" })
            {
                foreach (bool legend in new[] { false, true })
                {
                    pair = trio.Split(',');
                    withLegend = legend;
                    yield return Trial(null, 1, sb);
                    File.WriteAllText(OutFile, sb.ToString());
                }
            }

            Time.captureDeltaTime = 0f;
            sb.AppendLine("# done");
            File.WriteAllText(OutFile, sb.ToString());
            Done = true;
            yield break;
        }

        List<string> names = new List<string>();
        names.Add("(none)");
        foreach (AbilityDefinition b in AbilityLibrary.All)
        {
            if (string.IsNullOrEmpty(Only) || ("," + Only + ",").Contains("," + b.name + ","))
                names.Add(b.name);
        }

        foreach (string n in names)
        {
            AbilityDefinition blessing = null;
            foreach (AbilityDefinition b in AbilityLibrary.All) if (b.name == n) blessing = b;
            foreach (string ls in Levels.Split(','))
            {
                int level = int.Parse(ls);
                if (blessing == null && level != 1) continue;
                yield return Trial(blessing, level, sb);
                File.WriteAllText(OutFile, sb.ToString());
            }
        }

        Time.captureDeltaTime = 0f;
        sb.AppendLine("# done");
        File.WriteAllText(OutFile, sb.ToString());
        Done = true;
    }

    private void BuildArena()
    {
        arena = new GameObject("Bench Arena");
        int wall = LayerMask.NameToLayer("Wall");
        void Side(Vector2 at, Vector2 size)
        {
            GameObject go = new GameObject("Wall");
            go.transform.SetParent(arena.transform);
            go.transform.position = at;
            go.tag = "Wall";
            go.layer = wall;
            go.AddComponent<BoxCollider2D>().size = size;
        }
        Side(Centre + new Vector2(0f, HalfH + 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Side(Centre + new Vector2(0f, -HalfH - 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Side(Centre + new Vector2(HalfW + 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
        Side(Centre + new Vector2(-HalfW - 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
    }

    private IEnumerator Trial(AbilityDefinition blessing, int level, StringBuilder sb)
    {
        ClearBlessings();
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
        enemies.Clear();
        ball.Body.velocity = Vector2.zero;
        ball.Body.position = Centre;
        ball.transform.position = Centre;
        ballHealth.SetMaximumHealth(100000f, true);
        typeof(HealthController).GetField("currentHealth", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(ballHealth, 50000f);
        yield return null;
        yield return new WaitForFixedUpdate();

        Random.InitState(12345);
        if (blessing != null)
        {
            abilities.Upgrade(blessing, Mathf.Min(level, blessing.MaxLevel));
            if (level > blessing.MaxLevel) abilities.Evolve(blessing);
        }

        if (pair != null)
        {
            for (int i = 0; i < 2; i++) abilities.Upgrade(Resources.Load<AbilityDefinition>("Blessings/" + pair[i]), 3);
            if (withLegend && !abilities.Upgrade(Resources.Load<AbilityDefinition>("Legendaries/" + pair[2]))) sb.AppendLine("# FAIL: could not take " + pair[2]);
        }

        for (int i = 0; i < Enemies; i++) SpawnTee(i);

        float startBless = Dmg(blessing), startBall = RunState.BallDamage;
        kills = 0; healed = 0f; taken = 0f; lastHp = ballHealth.CurrentHealth;
        float t = 0f, restFor = 0f;
        float[] respawnAt = new float[Enemies];
        while (t < Seconds)
        {
            yield return new WaitForFixedUpdate();
            float dt = Time.fixedDeltaTime;
            t += dt;

            float hp = ballHealth.CurrentHealth;
            if (hp > lastHp) healed += hp - lastHp; else taken += lastHp - hp;
            lastHp = hp;

            for (int i = 0; i < Enemies; i++)
            {
                if (enemies[i] == null || enemies[i].IsDead)
                {
                    if (respawnAt[i] <= 0f) respawnAt[i] = t + 0.6f;
                    else if (t >= respawnAt[i]) { respawnAt[i] = 0f; SpawnTee(i); }
                }
            }

            // Keep the ball in the box (a fast ball can tunnel or get knocked out).
            Vector2 p = ball.Body.position;
            if (Mathf.Abs(p.x - Centre.x) > HalfW || Mathf.Abs(p.y - Centre.y) > HalfH)
            {
                ball.Body.position = Centre;
                ball.Body.velocity = Vector2.zero;
            }

            restFor = ball.Body.velocity.magnitude < 0.5f ? restFor + dt : 0f;
            if (restFor > 0.3f && ball.IsReady)
            {
                HealthController target = AbilityUtil.NearestEnemy(ball.Body.position, 30f);
                if (target != null)
                {
                    Vector2 dir = (Vector2)target.transform.position - ball.Body.position;
                    dir = Quaternion.Euler(0f, 0f, Random.Range(-8f, 8f)) * dir;
                    ball.Shoot(dir, Power);
                    restFor = 0f;
                }
            }
        }

        float bless = Dmg(blessing) - startBless;
        float bd = RunState.BallDamage - startBall;
        string name = pair != null ? pair[0] + "+" + pair[1] + (withLegend ? "+" + pair[2] : "") : blessing == null ? "(none)" : blessing.name;
        sb.AppendLine($"{name}\t{(level > 5 ? "EVO" : level.ToString())}\t{bless / Seconds:0.0}\t{bd / Seconds:0.0}\t{kills}\t{healed / Seconds:0.00}\t{taken / Seconds:0.00}");
    }

    private float Dmg(AbilityDefinition b)
    {
        if (pair == null) return b != null && RunState.BlessingDamage.TryGetValue(b, out float v) ? v : 0f;
        float total = 0f;
        foreach (float d in RunState.BlessingDamage.Values) total += d;
        return total;
    }

    private void SpawnTee(int i)
    {
        float a = i * Mathf.PI * 2f / Enemies + 0.3f;
        Vector2 at = Centre + new Vector2(Mathf.Cos(a) * 4.5f, Mathf.Sin(a) * 3.3f);
        GameObject go = Instantiate(teePrefab, at, Quaternion.identity);
        go.SetActive(true);
        HealthController h = go.GetComponent<HealthController>();
        h.SetMaximumHealth(EnemyHealth, true);
        spawned.Add(go);
        if (enemies.Count <= i) enemies.Add(h); else enemies[i] = h;
    }

    private void ClearBlessings()
    {
        BindingFlags f = BindingFlags.NonPublic | BindingFlags.Instance;
        System.Type t = typeof(BallAbilities);
        ((IList)t.GetField("owned", f).GetValue(abilities)).Clear();
        ((IList)t.GetField("active", f).GetValue(abilities)).Clear();
        RunState.Legendary = null;
        ((IDictionary)t.GetField("levels", f).GetValue(abilities)).Clear();
        ((IDictionary)t.GetField("cooldownUntil", f).GetValue(abilities)).Clear();
        ((IDictionary)t.GetField("tickTimers", f).GetValue(abilities)).Clear();
        foreach (MonoBehaviour mb in ball.GetComponents<MonoBehaviour>()) if (!ownParts.Contains(mb)) Destroy(mb); // whatever blessings added
        foreach (BlessingProjectile p in FindObjectsOfType<BlessingProjectile>()) Destroy(p.gameObject);
    }
}
