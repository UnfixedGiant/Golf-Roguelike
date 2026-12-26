using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Dev check (PLAN.md 15g) of the enemy teams: the course assets' lists, how often waves bring one, that they don't
/// change a hole's layout or par, and how each one arrives in a real room (together, in formation, with its Umbrella
/// Caddie covering the one it guards). Kept in Tools/Dev; copy into Assets/Scripts/Dev to run (DevBoot suite "Teams",
/// BossTest "2:"). Writes Temp/TeamTest.txt, and Temp/PlaytestShots/Team_*.png. About a minute.
/// </summary>
public class TeamTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Log = "Temp/TeamTest.txt";
    private const int Seeds = 5;

    private CourseGenerator gen;
    private Ball ball;
    private int failed;

    public void Begin()
    {
        File.WriteAllText(Log, "");
        Directory.CreateDirectory("Temp/PlaytestShots");
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        FindObjectOfType<ExperienceController>().ExperienceMultiplier = 0f;
        StartCoroutine(Run());
    }

    private void Check(bool ok, string what)
    {
        failed += ok ? 0 : 1;
        File.AppendAllText(Log, (ok ? "ok    " : "FAIL  ") + what + "\n");
    }

    private static void Note(string what) => File.AppendAllText(Log, "      " + what + "\n");
    private static T Get<T>(object of, string field) => (T)of.GetType().GetField(field, Any).GetValue(of);
    private static void Set(object of, string field, object value) => of.GetType().GetField(field, Any).SetValue(of, value);

    private IEnumerator Run()
    {
        foreach (CourseDefinition course in Courses.All.Where(c => c.teams.Length > 0))
        {
            Set(gen, "course", course);
            typeof(CourseGenerator).GetMethod("LoadCourse", Any)?.Invoke(gen, typeof(CourseGenerator).GetMethod("LoadCourse", Any).GetParameters().Length == 0 ? null : new object[] { course });
            Check(gen.Course == course, $"{course.id}: loaded");
            foreach (EnemyTeam team in course.teams)
            {
                LevelSettings band = course.SettingsFor(team.fromHole);
                bool known = team.enemies.All(kind => course.Prefab(kind) != null && (band.enemies & kind) != 0);
                bool counts = team.enemies.GroupBy(kind => kind).All(g => g.Count() <= 2);
                Check(known && counts && team.enemies.Length <= band.minEnemiesPerRoom && team.routeOnly == team.enemies.Contains(EnemyKind.Marshal),
                      $"{course.id}, {team.name}: its enemies are in hole {team.fromHole}'s band, and it fits the smallest wave");
            }

            yield return Generation(course);
            foreach (EnemyTeam team in course.teams)
            {
                yield return Arrival(course, team);
            }

            Time.captureDeltaTime = 0f;
        }

        File.AppendAllText(Log, $"DONE {failed} failed\n");
    }

    private IEnumerator Generation(CourseDefinition course)
    {
        Time.timeScale = 0f;
        ball.Teleport(new Vector2(-1000f, -1000f));
        int differ = 0, waves = 0, withTeam = 0, broken = 0;
        Dictionary<string, int> seen = course.teams.ToDictionary(t => t.name, t => 0);
        int[] early = new int[2];
        for (int seed = 1; seed <= Seeds; seed++)
        {
            Set(gen, "runSeed", seed * 131);
            for (int hole = 1; hole <= 23; hole++)
            {
                if (course.BossFor(hole) != null && hole > 3) continue; // slow, and it deals bosses
                Set(gen, "teamChance", 0f);
                gen.Generate(hole);
                string before = Describe();
                yield return null;
                Set(gen, "teamChance", 0.5f);
                gen.Generate(hole);
                if (Describe() != before && course.BossFor(hole) == null) differ++;
                foreach (RoomController room in gen.Encounters)
                {
                    GameObject[][] all = Get<GameObject[][]>(room, "waves");
                    EnemyTeam[] teams = Get<EnemyTeam[]>(room, "teams");
                    for (int w = 0; w < all.Length; w++)
                    {
                        waves++;
                        if (hole <= 3) early[0]++;
                        if (teams[w] == null) continue;
                        withTeam++;
                        if (hole <= 3) early[1]++;
                        seen[teams[w].name]++;
                        bool good = all[w].Take(teams[w].enemies.Length).SequenceEqual(teams[w].enemies.Select(course.Prefab))
                            && hole >= teams[w].fromHole && (room.OnRoute || !teams[w].routeOnly)
                            && all[w].GroupBy(e => e).All(g => g.Count() <= (Single(course, g.Key) ? 1 : 2))
                            && all[w].Count(e => e == course.Prefab(EnemyKind.Goose)) != 1;
                        if (!good) broken++;
                    }
                }

                yield return null;
            }
        }

        Check(differ == 0, $"{course.id}: rooms, obstacles, par and enemy counts are the same with and without teams ({differ} differ)");
        Check(broken == 0, $"{course.id}: every team opens its wave whole, within the limits per kind ({broken} broken)");
        float share = withTeam / (float)waves;
        Check(share > 0.4f && share < 0.55f, $"{course.id}: {share:P0} of {waves} waves bring a team (holes 1-3: {early[1]} of {early[0]})");
        Check(seen.Values.All(n => n > 0), $"{course.id}: every team turns up: " + string.Join(", ", seen.Select(s => s.Key + " " + s.Value)));
        Time.timeScale = 1f;
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step per frame, as fast as the editor can go
    }

    private static bool Single(CourseDefinition course, GameObject prefab) => new[] { EnemyKind.UmbrellaCaddie, EnemyKind.CurlingSweeper,
        EnemyKind.RakeKnight, EnemyKind.Magpie, EnemyKind.RoboMower, EnemyKind.Yeti, EnemyKind.Marshal }.Any(kind => course.Prefab(kind) == prefab);

    private string Describe() => gen.Layout.Par + "|" + string.Join(";", gen.Layout.Rooms) + "|"
        + string.Join(";", gen.Obstacles.Obstacles.Select(o => $"{o.Kind}{o.Room}{o.Area}{o.Variant}{o.Cells.Count}")) + "|"
        + string.Join(";", gen.Encounters.Select(r => $"{r.Index}{r.OnRoute}{r.TotalEnemies}{r.SidePar}{r.Reward}"));

    private IEnumerator Arrival(CourseDefinition course, EnemyTeam team)
    {
        int hole = team.fromHole == 1 ? 2 : team.fromHole == 10 ? 13 : team.fromHole; // no par 3 or boss among these
        const int tries = 5;
        int together = 0, planted = 0, plantedOk = 0, knightOk = 0, knights = 0, ambushOk = 0;
        float covered = 0f, watched = 0f, plantedDistance = 0f;
        HealthController ballHealth = ball.GetComponent<HealthController>();
        for (int t = 0; t < tries; t++)
        {
            RoomController room = null;
            for (int seed = 1 + t * 40; room == null; seed++)
            {
                ball.Teleport(new Vector2(-50f, -50f));
                Set(gen, "runSeed", seed * 977);
                gen.Generate(hole);
                yield return null;
                room = gen.Encounters.FirstOrDefault(r => r.OnRoute);
            }

            Set(room, "waves", new[] { team.enemies.Select(course.Prefab).ToArray() });
            Set(room, "teams", new[] { team });
            Set(room, "elites", null);
            ballHealth.SetMaximumHealth(100000f, true);
            ball.SetFrozen(false);
            ball.Teleport(room.NearestFreeCell(new Vector2(room.Rect.xMin + 1.5f, room.Rect.center.y)));
            float wait = 0f;
            while (room.State == RoomController.RoomState.Waiting && (wait += Time.deltaTime) < 3f) yield return new WaitForFixedUpdate();
            List<HealthController> alive = Get<List<HealthController>>(room, "alive");
            float start = Time.time;
            while (Get<bool>(room, "spawning") && Time.time - start < 5f) yield return new WaitForFixedUpdate();
            Vector2 at = ball.Body.position;
            if (alive.Count == team.enemies.Length && Time.time - start < 1.6f) together++;
            foreach (HealthController enemy in alive) enemy.SetMaximumHealth(99999f, true);

            List<PlantedEnemy> flags = alive.Select(e => e.GetComponent<PlantedEnemy>()).Where(e => e != null).ToList();
            foreach (PlantedEnemy flag in flags)
            {
                planted++;
                float d = Vector2.Distance(flag.transform.position, at);
                plantedDistance += d;
                if (d >= 2.9f && d <= flag.Reach + 1.5f && flags.All(o => Vector2.Distance(o.transform.position, flag.transform.position) < 2.3f)) plantedOk++;
            }

            RakeKnight knight = alive.Select(e => e.GetComponent<RakeKnight>()).FirstOrDefault(k => k != null);
            if (knight != null && flags.Count > 0)
            {
                knights++;
                if (Vector2.Distance(knight.transform.position, at) < Vector2.Distance(flags[0].transform.position, at) + 0.1f) knightOk++;
            }

            bool ambush = EnemyDifficulty.Ambushes && !flags.Any(f => Vector2.Distance(f.transform.position, at) < 2.9f);
            if (!EnemyDifficulty.Ambushes || ambush) ambushOk++;
            if (t == 0)
            {
                ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/Team_{team.name.Replace(' ', '_')}.png");
                yield return null;
            }

            UmbrellaCaddie caddie = alive.Select(e => e.GetComponent<UmbrellaCaddie>()).FirstOrDefault(c => c != null);
            if (caddie != null)
            {
                // The ball moves about, so the key enemy does too.
                List<HealthController> keys = alive.Where(e => e.name.StartsWith(course.Prefab(team.enemies[0]).name)).ToList();
                float shot = 0f;
                for (float s = 0f; s < 12f; s += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    if ((shot -= Time.fixedDeltaTime) <= 0f && ball.IsReady)
                    {
                        shot = 2.5f;
                        ball.Shoot(UnityEngine.Random.insideUnitCircle.normalized, 0.35f);
                    }

                    if (caddie == null || !caddie.IsOpen || caddie.GetComponent<HealthController>().IsDead) continue;
                    watched += keys.Count;
                    covered += keys.Count(k => k != null && Vector2.Distance(k.transform.position, caddie.transform.position) <= 2f);
                }
            }
        }

        Check(together == tries, $"{team.name}: arrives together ({together} of {tries})");
        if (planted > 0) Check(plantedOk == planted, $"{team.name}: planted at the back, in reach and side by side ({plantedOk} of {planted}, {plantedDistance / planted:0.0} tiles from the ball)");
        if (knights > 0) Check(knightOk == knights, $"{team.name}: the knight stands in front ({knightOk} of {knights})");
        Check(ambushOk == tries, $"{team.name}: no planted enemy ambushes");
        if (watched > 0f) Check(covered / watched > 0.75f, $"{team.name}: the umbrella covers its key enemy {covered / watched:P0} of the time");
    }
}
