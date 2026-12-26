using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev check (PLAN.md Phase 10): how long locked rooms take to clear, in shots and seconds. A bot fights
/// real generated rooms with Fireball, Thunder Strike and Ball Lightning at level 1 (the 8b loadout) and
/// no level-ups; every room is fought once per mix: "old" (before Phase 10: mostly tees, bigger waves)
/// and "new" (what CourseGenerator.RollWave deals now). "plain" is new without Phase 10's five enemies,
/// "team" is new with an enemy team in every wave one fits (PLAN.md 15g), "few" is new with one enemy fewer per wave, and "new@0.8" scales enemy HP. No elites. The bot aims about 5 degrees off and
/// doesn't dodge; it can't be knocked out.
/// Kept in Tools/Dev; copy into Assets/Scripts/Dev to run. Start a run first, then AddComponent, set
/// the fields and call Begin(). Writes Temp/RoomBench_{Label}.txt, a line per fight.
/// </summary>
public class RoomBench : MonoBehaviour
{
    public string Holes = "1,4,10,17"; // not 5 or 16: par 3s have no fight on the route
    public string Mixes = "old,new";
    public int FromSeed = 1;
    public int Rooms = 10;          // per hole and mix
    public float Power = 0.7f;
    public float Think = 0.5f;      // seconds a player takes to aim once the ball is ready
    public float Timeout = 120f;
    public string Label = "a";
    public bool Done;

    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private Ball ball;
    private HealthController ballHealth;
    private CourseGenerator gen;
    private int shots;

    public void Begin() => StartCoroutine(Run());

    private IEnumerator Run()
    {
        Application.runInBackground = true;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        Time.captureDeltaTime = 0.02f; // one physics step per frame, as fast as the editor can go
        ball = FindObjectOfType<Ball>();
        ballHealth = ball.GetComponent<HealthController>();
        gen = FindObjectOfType<CourseGenerator>();
        FindObjectOfType<ExperienceController>().ExperienceMultiplier = 0f;
        BallAbilities abilities = ball.GetComponent<BallAbilities>();
        foreach (AbilityDefinition blessing in AbilityLibrary.All)
        {
            if (blessing.name == "Fireball" || blessing.name == "ThunderStrike" || blessing.name == "BallLightning")
            {
                abilities.Upgrade(blessing, 1);
            }
        }

        string file = $"Temp/RoomBench_{Label}.txt";
        File.WriteAllText(file, "hole\tseed\tmix\twaves\tenemies\tseconds\tshots\thpLost\tslowPlay\tkinds\n");
        foreach (string h in Holes.Split(','))
        {
            int hole = int.Parse(h);
            int fought = 0;
            for (int seed = FromSeed; fought < Rooms; seed++)
            {
                bool any = false;
                foreach (string mix in Mixes.Split(','))
                {
                    typeof(CourseGenerator).GetField("runSeed", Any).SetValue(gen, seed * 131);
                    gen.Generate(hole);
                    yield return null;
                    RoomController room = null;
                    foreach (RoomController candidate in gen.Encounters)
                    {
                        if (candidate.OnRoute && room == null) room = candidate;
                    }

                    if (room == null) break;
                    any = true;
                    yield return Fight(room, hole, seed, mix, file);
                }

                if (any) fought++;
            }
        }

        Time.captureDeltaTime = 0f;
        File.AppendAllText(file, "done\n");
        Done = true;
    }

    private IEnumerator Fight(RoomController room, int hole, int seed, string mix, string file)
    {
        FieldInfo wavesField = typeof(RoomController).GetField("waves", Any);
        int waveCount = ((GameObject[][])wavesField.GetValue(room)).Length;
        System.Random rng = new System.Random(seed * 7919 + hole);
        GameObject[][] waves = new GameObject[waveCount][];
        EnemyTeam[] teams = new EnemyTeam[waveCount];
        SortedDictionary<string, int> kinds = new SortedDictionary<string, int>();
        int total = 0;
        for (int w = 0; w < waveCount; w++)
        {
            waves[w] = mix == "old" ? OldWave(hole, rng) : NewWave(hole, rng, mix, out teams[w]);
            total += waves[w].Length;
            foreach (GameObject enemy in waves[w])
            {
                kinds.TryGetValue(enemy.name, out int n);
                kinds[enemy.name] = n + 1;
            }
        }

        wavesField.SetValue(room, waves);
        typeof(RoomController).GetField("teams", Any).SetValue(room, teams);
        typeof(RoomController).GetField("elites", Any).SetValue(room, null);
        if (mix.Contains("@"))
        {
            FieldInfo hpField = typeof(RoomController).GetField("healthMultiplier", Any);
            float scale = float.Parse(mix.Split('@')[1], System.Globalization.CultureInfo.InvariantCulture);
            hpField.SetValue(room, (float)hpField.GetValue(room) * scale);
        }

        Random.InitState(seed);
        ballHealth.SetMaximumHealth(100000f, true);
        ball.SetFrozen(false);
        ball.Teleport(room.NearestFreeCell(new Vector2(room.Rect.xMin + 1.5f, room.Rect.center.y)));
        while (room.State == RoomController.RoomState.Waiting) yield return new WaitForFixedUpdate();

        List<HealthController> alive = (List<HealthController>)typeof(RoomController).GetField("alive", Any).GetValue(room);
        float start = Time.time;
        float lost = 0f, hp = ballHealth.CurrentHealth, readyFor = 0f;
        shots = 0;
        while (room.State == RoomController.RoomState.Fighting && Time.time - start < Timeout)
        {
            yield return new WaitForFixedUpdate();
            lost += Mathf.Max(0f, hp - ballHealth.CurrentHealth);
            hp = ballHealth.CurrentHealth;
            if (ball.IsFrozen) continue;
            if (!room.Rect.Contains(Vector2Int.FloorToInt(ball.Body.position)))
            {
                ball.Teleport(room.NearestFreeCell(ball.Body.position)); // tunnelled out through a wall
            }

            readyFor = ball.IsReady ? readyFor + Time.fixedDeltaTime : 0f;
            if (readyFor >= Think && TryAim(alive, out Vector2 aim))
            {
                ball.Shoot(Quaternion.Euler(0f, 0f, Random.Range(-5f, 5f)) * aim, Power);
                shots++;
                readyFor = 0f;
            }
        }

        StringBuilder names = new StringBuilder();
        foreach (KeyValuePair<string, int> kind in kinds) names.Append(kind.Key).Append(':').Append(kind.Value).Append(' ');
        string timedOut = room.State == RoomController.RoomState.Cleared ? "" : " TIMEOUT";
        File.AppendAllText(file, $"{hole}\t{seed}\t{mix}\t{waveCount}\t{total}\t{Time.time - start:0.0}\t{shots}\t{lost:0}\t{room.SlowPlays}\t{names}{timedOut}\n");
    }

    /// <summary>The nearest enemy the ball can hurt with a clear way to it; failing that, round a guard or along the way to one.</summary>
    private bool TryAim(List<HealthController> alive, out Vector2 aim)
    {
        Vector2 from = ball.Body.position;
        float best = float.MaxValue;
        aim = Vector2.zero;
        foreach (HealthController enemy in alive)
        {
            if (enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy) continue;
            Vector2 to = (Vector2)enemy.transform.position - from;
            float cost = to.magnitude;
            Vector2 way = to;
            if (enemy.TryGetComponent(out Magpie magpie) && magpie.IsHigh) cost += 60f;
            if (enemy.TryGetComponent(out FrontGuard guard) && guard.enabled && guard.Covers(from))
            {
                cost += 40f;
                Vector2 side = new Vector2(-to.y, to.x).normalized;
                way = to * 1.4f + side * (Random.value < 0.5f ? 1.1f : -1.1f); // roll past, to get behind it
            }

            if (!EnemyNav.IsClear(from, from + way, 0.24f))
            {
                cost += 20f;
                if (EnemyNav.TryGetDirection(from, enemy.transform.position, out Vector2 route))
                {
                    way = route;
                }
            }

            if (cost < best)
            {
                best = cost;
                aim = way;
            }
        }

        return best < float.MaxValue && aim.sqrMagnitude > 0.0001f;
    }

    private GameObject[] NewWave(int hole, System.Random rng, string mix, out EnemyTeam team)
    {
        LevelSettings band = JsonUtility.FromJson<LevelSettings>(JsonUtility.ToJson(gen.SettingsFor(hole))); // a copy: it's the asset's own
        if (mix == "plain")
        {
            band.enemies &= ~(EnemyKind.Goose | EnemyKind.RakeKnight | EnemyKind.Magpie | EnemyKind.RoboMower | EnemyKind.Marshal);
        }

        int count = rng.Next(band.minEnemiesPerRoom, band.maxEnemiesPerRoom + 1) - (mix == "few" ? 1 : 0);
        EnemyKind bias = hole == 1 ? EnemyKind.Goose : EnemyKind.None; // Opening Drive's card
        GameObject[] wave = (GameObject[])typeof(CourseGenerator).GetMethod("RollWave", Any).Invoke(gen, new object[] { count, band, rng, true, bias, null });
        team = null;
        if (mix == "team")
        {
            typeof(CourseGenerator).GetField("teamChance", Any).SetValue(gen, 1f);
            object[] args = { wave, null, band, rng, true, bias };
            typeof(CourseGenerator).GetMethod("AddTeam", Any).Invoke(gen, args);
            wave = (GameObject[])args[0];
            team = (EnemyTeam)args[1];
        }

        return wave;
    }

    /// <summary>A wave as commit 0b04444 rolled it: tees, with a few specials.</summary>
    private GameObject[] OldWave(int hole, System.Random rng)
    {
        int b = hole >= 16 ? 3 : hole >= 10 ? 2 : hole >= 4 ? 1 : 0;
        int count = rng.Next(new[] { 4, 5, 6, 7 }[b], new[] { 7, 8, 8, 10 }[b] + 1);
        float chance = new[] { 0.25f, 0.35f, 0.4f, 0.45f }[b];
        int most = new[] { 1, 2, 2, 2 }[b];
        CourseDefinition course = Courses.Default;
        List<GameObject> specials = new List<GameObject> { course.Prefab(EnemyKind.WindFlag), course.Prefab(EnemyKind.Gopher) };
        GameObject caddie = course.Prefab(EnemyKind.UmbrellaCaddie);
        if (b > 0)
        {
            specials.AddRange(new[] { course.Prefab(EnemyKind.LaserFlag), course.Prefab(EnemyKind.BallMachine), caddie });
        }

        GameObject[] wave = new GameObject[count];
        int have = 0;
        bool hasCaddie = false;
        for (int i = 0; i < count; i++)
        {
            GameObject pick = null;
            if (have < most && rng.NextDouble() < chance)
            {
                do pick = specials[rng.Next(specials.Count)]; while (pick == caddie && hasCaddie);
                hasCaddie |= pick == caddie;
                have++;
            }

            wave[i] = pick != null ? pick : course.Prefab(EnemyKind.Tee);
        }

        return wave;
    }
}
