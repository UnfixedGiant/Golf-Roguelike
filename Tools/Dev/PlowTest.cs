using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Dev check (PLAN.md 15c) of the Snowplow on the Glacier's holes 9 and 18: the rink, the blade, polished ice, drifts,
/// slush, snowballs, charges, stalls and icicles, all with the real ball, then the defeat, the hard version and both
/// courses' boss holes. Kept in Tools/Dev; copy into Assets/Scripts/Dev to run (DevBoot suite "Plow", BossTest "2:").
/// Writes Temp/PlowTest.txt, and Temp/PlaytestShots/Plow_*.png. About a minute.
/// </summary>
public class PlowTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Log = "Temp/PlowTest.txt";

    private CourseGenerator gen;
    private Ball ball;
    private HealthController ballHealth;
    private BossRoom room;
    private Snowplow plow;
    private Rigidbody2D plowBody;
    private int failed;
    private float lost; // HP the last shot took off the plow

    public void Begin()
    {
        File.WriteAllText(Log, "");
        Directory.CreateDirectory("Temp/PlaytestShots");
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        ballHealth = ball.GetComponent<HealthController>();
        FindObjectOfType<ExperienceController>().ExperienceMultiplier = 0f;
        Application.logMessageReceived += (message, stack, type) =>
        {
            if (type == LogType.Exception || type == LogType.Error) Check(false, message + "\n" + stack);
        };
        StartCoroutine(Run());
    }

    private void Check(bool ok, string what)
    {
        failed += ok ? 0 : 1;
        File.AppendAllText(Log, (ok ? "ok    " : "FAIL  ") + what + "\n");
    }

    private static FieldInfo Field(Type type, string field)
    {
        for (; type != null; type = type.BaseType)
        {
            FieldInfo info = type.GetField(field, Any | BindingFlags.DeclaredOnly);
            if (info != null) return info;
        }

        throw new ArgumentException("no field " + field);
    }

    private static T Get<T>(object of, string field) => (T)Field(of.GetType(), field).GetValue(of);
    private static void Set(object of, string field, object value) => Field(of.GetType(), field).SetValue(of, value);

    private string Mode => Field(typeof(Snowplow), "mode").GetValue(plow).ToString();
    private Vector2 Centre => room.Rect.center;
    private float Hurt => ballHealth.DifficultyMultiplier * ballHealth.DamageTakenMultiplier;
    private List<KeyValuePair<Vector2Int, GroundPatch>> Patches(bool slush) =>
        Get<Dictionary<Vector2Int, GroundPatch>>(plow, "patches").Where(p => p.Value != null && (p.Value.GetComponent<SurfaceZone>().Kind == SurfaceZone.SurfaceKind.Sand) == slush).ToList();

    private static IEnumerator Steps(int n)
    {
        for (int i = 0; i < n; i++) yield return new WaitForFixedUpdate();
    }

    private IEnumerator Until(Func<bool> done, float seconds, string what)
    {
        float end = Time.time + seconds;
        while (!done() && Time.time < end) yield return new WaitForFixedUpdate();
        if (!done()) Check(false, "timed out: " + what);
    }

    private static IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/Plow_{name}.png");
        yield return null;
        yield return null;
    }

    private void Put(Vector2 at, Vector2 velocity = default)
    {
        ball.Body.position = at;
        ball.transform.position = at;
        ball.Body.velocity = velocity;
    }

    // ------------------------------------------------------------------ the run

    private IEnumerator Run()
    {
        CourseDefinition glacier = Courses.Find("Glacier"), forest = Courses.Default;
        Check(gen.Course == glacier, $"a Boss Test of the Snowplow starts on the Glacier ({gen.Course.id})");
        Check(gen.BossArena != null && gen.BossArena.Kind == BossKind.Snowplow, "and its hole 9 holds the Snowplow");
        ((List<BossKind>)typeof(BossTest).GetField("bosses", Any).GetValue(null)).Clear(); // from here on, the holes' own pools

        Time.timeScale = 0f;
        ball.Teleport(new Vector2(-50f, -50f));
        yield return BossHoles(forest, BossKind.GolfCart, 1800f, 2600f, 3300f, new Vector2Int(20, 12));
        yield return BossHoles(glacier, BossKind.Snowplow, 2340f, 3380f, 4290f, new Vector2Int(22, 13));
        Check(!forest.bossHoles.Any(hole => hole.pool.Contains(BossKind.Snowplow)), "the Forest never deals the Snowplow");
        Time.timeScale = 1f;
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step per frame, as fast as the editor can go

        yield return StartFight(9);
        if (plow != null)
        {
            Rink();
            yield return Blade();
            yield return Laps();
            yield return Gritter(3, 30f);
            yield return Whiteout(2.5f, true);
            yield return Defeat();
        }

        yield return StartFight(18);
        if (plow != null)
        {
            yield return Hard();
        }

        Time.captureDeltaTime = 0f;
        File.AppendAllText(Log, $"DONE {failed} failed\n");
    }

    private IEnumerator BossHoles(CourseDefinition course, BossKind kind, float nine, float eighteen, float twentySeven, Vector2Int size)
    {
        typeof(CourseGenerator).GetMethod("LoadCourse", Any).Invoke(gen, new object[] { course });
        foreach ((int hole, float health, bool hard) in new[] { (9, nine, false), (18, eighteen, true), (27, twentySeven, true) })
        {
            gen.Generate(hole);
            yield return null;
            BossContext boss = gen.BossArena.Contexts[0];
            // Past hole 18 the endless growth comes on top.
            bool healthy = hole > 18 ? course.BossFor(hole).health == health && boss.Health > health * 2f : Mathf.Approximately(boss.Health, health * 2f);
            Check(boss.Kind == kind && healthy && boss.Hard == hard && gen.BossArena.Rect.size == size,
                  $"{course.id} hole {hole}: {boss.Kind}, {boss.Health:0} HP, hard {boss.Hard}, arena {gen.BossArena.Rect.size}");
        }
    }

    private IEnumerator StartFight(int hole)
    {
        plow = null;
        ball.Teleport(new Vector2(-50f, -50f));
        gen.Generate(hole);
        yield return Steps(5);
        room = gen.BossArena;
        ballHealth.SetMaximumHealth(100000f, true);
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(room.Rect.xMin + 3f, Centre.y));
        yield return Until(() => room.State == BossRoom.BossState.Fighting, 6f, "the fight starts");
        plow = room.Bosses.FirstOrDefault() as Snowplow;
        Check(plow != null, $"hole {hole}: the Snowplow arrives");
        if (plow == null) yield break;
        plowBody = plow.GetComponent<Rigidbody2D>();
        Put(Centre);
        yield return Until(() => Mode == "Drive", 4f, "it starts driving");
    }

    // ------------------------------------------------------------------ the rink and the blade

    private void Rink()
    {
        HashSet<Vector2Int> ice = gen.Obstacles.Ice, sand = gen.Obstacles.Sand;
        int icy = 0, snowy = 0;
        foreach (Vector2Int c in room.Rect.allPositionsWithin)
        {
            if (ice.Contains(c)) icy++;
            if (sand.Contains(c)) snowy++;
        }

        Check(icy == 22 * 13 && snowy == 12, $"the rink is all ice ({icy} of {22 * 13} tiles), with {snowy} tiles of snow in the corners");
    }

    /// <summary>Hold it still at a spot, facing right.</summary>
    private void Park(Vector2 at)
    {
        Set(plow, "driveSpeed", 0f);
        Set(plow, "turnRate", 0f);
        Set(plow, "heading", Vector2.right);
        Set(plow, "moveDir", Vector2.right);
        plowBody.position = at;
        plow.transform.position = at;
    }

    private IEnumerator Shoot(Vector2 from, Vector2 velocity)
    {
        Put(Centre + new Vector2(-8f, -4f));
        yield return Steps(35); // past its invincibility after a hit
        Put(from, velocity);
        float before = plow.Health.CurrentHealth;
        yield return Steps(35);
        lost = before - plow.Health.CurrentHealth;
    }

    private IEnumerator Blade()
    {
        Park(Centre);
        float speed = 14f, full = ballHealth.CurrentHealth;
        foreach (float off in new[] { 0f, 0.5f })
        {
            yield return Shoot(Centre + new Vector2(4f, off), Vector2.left * speed);
            Check(lost == 0f && ball.Body.velocity.x > speed * 0.6f && ball.Body.position.x > Centre.x + 1.2f,
                  $"front, {off} off the middle: blocked ({lost:0} HP), and bounces back at {ball.Body.velocity.x:0.0} u/s");
        }

        Check(ballHealth.CurrentHealth == full, "a hard shot at the blade doesn't hurt the ball");
        yield return Shoot(Centre + Vector2.left * 4f, Vector2.right * speed);
        Check(lost > 100f, $"back: full damage ({lost:0} HP)");
        yield return Shoot(Centre + Vector2.up * 4f, Vector2.down * speed);
        Check(lost > 100f, $"side: full damage ({lost:0} HP)");
        yield return Shoot(Centre + new Vector2(0.8f, -4f), Vector2.up * speed);
        Check(lost > 100f, $"side, right behind the blade: full damage ({lost:0} HP)");

        Put(Centre + Vector2.right * 5f);
        float before = plow.Health.CurrentHealth;
        AbilityUtil.Damage(plow.Health, 50f);
        Check(Mathf.Abs(before - plow.Health.CurrentHealth - 50f) < 0.1f, $"a blessing's 50 from the front deals {before - plow.Health.CurrentHealth:0}");

        // Drive it into a ball lying in its way.
        plow.Health.AddHealth(99999f);
        yield return Steps(40);
        Set(plow, "driveSpeed", 4.2f);
        Put(Centre + Vector2.right * 3f);
        full = ballHealth.CurrentHealth;
        yield return Until(() => ballHealth.CurrentHealth < full, 2f, "the blade reaches the ball");
        Check(Mathf.Abs(full - ballHealth.CurrentHealth - 12f * Hurt) < 0.1f && ball.Body.velocity.magnitude > 8f,
              $"the blade: {full - ballHealth.CurrentHealth:0.0} HP (12 x{Hurt:0.00}), and shoves it off at {ball.Body.velocity.magnitude:0.0} u/s");
        Set(plow, "turnRate", 480f);
    }

    // ------------------------------------------------------------------ polished ice and drifts

    private IEnumerator DragAt(Vector2Int cell, Action<float> found)
    {
        Put(LevelLayout.CellCenter(cell));
        yield return Steps(2);
        found(ball.SurfaceDragMultiplier);
    }

    /// <summary>The share of its speed the ball loses rolling across part of a tile.</summary>
    private IEnumerator LossAt(Vector2Int cell, Action<float> found)
    {
        Put(LevelLayout.CellCenter(cell) + Vector2.left * 0.35f, Vector2.right * 4f);
        yield return Steps(2);
        float from = ball.Body.velocity.x;
        yield return Steps(4);
        found(1f - ball.Body.velocity.x / from);
        Put(Centre);
    }

    private IEnumerator Laps()
    {
        Put(Centre);
        yield return Steps(5);
        float ice = 0f, polished = 0f, snow = 0f;
        yield return Until(() => Patches(false).Count > 8, 8f, "polished ice behind it");
        Vector2Int plain = Vector2Int.FloorToInt(Centre); // the blade test may have left polish in the middle
        while (Patches(false).Exists(p => p.Key == plain)) plain += Vector2Int.left;
        yield return DragAt(plain, d => ice = d);
        KeyValuePair<Vector2Int, GroundPatch> patch = Patches(false).OrderByDescending(p => Get<float>(p.Value, "timeLeft")).Skip(3).First();
        yield return DragAt(patch.Key, d => polished = d);
        yield return DragAt(room.Rect.min, d => snow = d);
        Check(Mathf.Abs(ice - 0.25f) < 0.001f && Mathf.Abs(polished - 0.1f) < 0.001f && snow == gen.SandDrag, $"drag on ice x{ice:0.00}, polished x{polished:0.00}, snow x{snow:0.00}");
        float iceLoss = 0f, polishedLoss = 0f;
        yield return LossAt(plain, d => iceLoss = d);
        yield return LossAt(patch.Key, d => polishedLoss = d);
        Check(polishedLoss < iceLoss * 0.6f, $"a rolling ball loses {polishedLoss:P1} of its speed on polished ice, {iceLoss:P1} on ice");
        yield return Expiry(patch, 6f, "polished ice");

        // Both ways round, long enough for more than four corners each way.
        HashSet<Vector2Int> own = new HashSet<Vector2Int>(gen.Obstacles.Sand);
        List<List<Vector2Int>> drifts = Get<List<List<Vector2Int>>>(plow, "drifts");
        int most = 0, mostPatches = 0;
        HashSet<Vector2Int> seen = new HashSet<Vector2Int>();
        foreach (int way in new[] { 1, -1 })
        {
            Set(plow, "lapStep", way);
            for (int i = 0; i < 900; i++)
            {
                yield return new WaitForFixedUpdate();
                most = Mathf.Max(most, drifts.Count);
                mostPatches = Mathf.Max(mostPatches, FindObjectsOfType<GroundPatch>().Length);
                foreach (List<Vector2Int> drift in drifts) seen.UnionWith(drift);
                if (way == 1 && i == 600) yield return Shot("1_laps");
            }
        }

        int snowy = gen.Obstacles.Sand.Count(room.Rect.Contains);
        Check(most == 4 && seen.Count > 12 && snowy <= 12 + 16, $"drifts at the corners: at most {most} at a time ({snowy - 12} tiles now, {seen.Count} different ones over the laps)");
        Check(mostPatches > 15 && mostPatches < 50, $"at most {mostPatches} polished tiles at once");
        Vector2Int blown = drifts[drifts.Count - 1][0];
        float onDrift = 0f;
        yield return DragAt(blown, d => onDrift = d);
        Check(onDrift == gen.SandDrag, $"a drift over ice: drag x{onDrift:0.00}");
        Put(Centre);
    }

    private IEnumerator Expiry(KeyValuePair<Vector2Int, GroundPatch> patch, float seconds, string what)
    {
        Put(Centre);
        float left = Get<float>(patch.Value, "timeLeft"), end = Time.time + left;
        yield return Until(() => patch.Value == null, seconds + 1f, what + " goes");
        float drag = 0f;
        yield return DragAt(patch.Key, d => drag = d);
        Check(left > seconds - 2.5f && left <= seconds && Mathf.Abs(Time.time - end) < 0.2f && Mathf.Abs(drag - 0.25f) < 0.001f,
              $"{what} lasts {seconds} s ({left:0.0} s left when seen, gone {Time.time - end:0.00} s off that), then it's ice again (x{drag:0.00})");
        Put(Centre);
    }

    // ------------------------------------------------------------------ phase 2

    /// <summary>Take its HP down to this share, with blessing damage.</summary>
    private IEnumerator Down(float share)
    {
        yield return Until(() => Mode == "Drive", 8f, "it's back on its laps");
        yield return Steps(20);
        AbilityUtil.Damage(plow.Health, plow.Health.CurrentHealth - plow.Health.MaximumHealth * share);
    }

    private IEnumerator Gritter(int volley, float frostEach)
    {
        yield return Down(0.68f);
        yield return Steps(100);
        Check(plow.Phase == 1, "still in phase 1 at 68% HP");
        yield return Down(0.66f);
        yield return Until(() => plow.Phase == 2, 3f, "phase 2 below 2/3 HP");
        Check(plow.Phase == 2, "phase 2 at 66% HP");

        // Lying still: the whole volley lands on the ball.
        Put(Centre);
        BallFrost.Clear(ball);
        yield return Until(() => FindObjectOfType<LobbedSnowball>() != null, 4f, "a volley");
        float full = ballHealth.CurrentHealth, peak = 0f, start = Time.time;
        bool iced = false;
        HashSet<int> balls = new HashSet<int>();
        while (Time.time - start < 0.45f * volley + 1.2f)
        {
            foreach (LobbedSnowball lob in FindObjectsOfType<LobbedSnowball>()) balls.Add(lob.GetInstanceID());
            if (ball.TryGetComponent(out BallFrost frost)) peak = Mathf.Max(peak, frost.Amount);
            iced |= ball.IsIced;
            if (Time.time - start < 0.9f && Time.time - start + Time.fixedDeltaTime >= 0.9f) yield return Shot($"2_volley_{volley}");
            yield return new WaitForFixedUpdate();
        }

        Check(balls.Count == volley, $"a volley of {balls.Count} snowballs");
        Check(volley * frostEach >= 100f ? iced : Mathf.Abs(peak - volley * frostEach) < 1f && !iced, $"frost {peak:0} from a volley on a still ball, frozen {iced}");
        Check(full - ballHealth.CurrentHealth >= 8f * Hurt * 0.69f, $"and {full - ballHealth.CurrentHealth:0.0} HP (8 x{Hurt:0.00} each, less while invincible)");

        // Rolling: the first one goes for where the ball will stop.
        BallFrost.Clear(ball);
        yield return Steps(60);
        Put(Centre + Vector2.left * 4f, Vector2.right * 1.5f);
        yield return Steps(3);
        Set(plow, "volleyTimer", 0f);
        yield return Until(() => FindObjectOfType<LobbedSnowball>() != null, 2f, "another volley");
        LobbedSnowball first = FindObjectOfType<LobbedSnowball>();
        Vector2 target = first != null ? Get<Vector2>(first, "to") : Vector2.zero;
        Vector2 now = ball.Body.position;
        Set(plow, "thrown", 0);
        Set(plow, "volleyTimer", 99f); // the rest of the volley could freeze it, and then it rolls further
        yield return Until(() => ball.IsStopped, 15f, "the ball stops");
        Check(Vector2.Distance(target, ball.Body.position) < 0.4f && Vector2.Distance(now, target) > 1f,
              $"it aims where the ball will stop: {Vector2.Distance(target, ball.Body.position):0.00} tiles off, {Vector2.Distance(now, target):0.0} ahead of the ball");
        Set(plow, "volleyTimer", 5f);

        yield return Until(() => Mode == "Drive" && Patches(true).Count > 6, 8f, "slush");
        yield return Shot($"2_slush_{volley}");
        Set(plow, "saltTimer", 999f); // no more on the tile being watched
        yield return Steps(30);
        KeyValuePair<Vector2Int, GroundPatch> slush = Patches(true).OrderByDescending(p => Get<float>(p.Value, "timeLeft")).First();
        float drag = 0f, loss = 0f;
        yield return DragAt(slush.Key, d => drag = d);
        yield return LossAt(slush.Key, d => loss = d);
        Check(drag == gen.SandDrag && loss > 0.1f, $"slush over ice: drag x{drag:0.00}, a rolling ball loses {loss:P0} of its speed in 0.08 s");
        if (volley == 3) yield return Expiry(slush, 8f, "slush");
        Set(plow, "saltTimer", 0f);
        Put(Centre);
    }

    // ------------------------------------------------------------------ phase 3

    private IEnumerator Whiteout(float stall, bool full)
    {
        BallFrost.Clear(ball);
        Put(Centre);
        yield return Down(0.35f);
        yield return Steps(100);
        Check(plow.Phase == 2, "still in phase 2 at 35% HP");
        yield return Down(0.32f);
        yield return Until(() => plow.Phase == 3, 3f, "phase 3 below 1/3 HP");

        // The first charge runs the ball over.
        yield return Until(() => Mode == "Aim", 6f, "it aims");
        BallFrost.Clear(ball);
        yield return Steps(30);
        Check(Get<SpriteRenderer>(plow, "lane").enabled && Get<SpriteRenderer>(plow, "headlights").enabled, "the red lane and the headlights show");
        yield return Shot($"3_aim_{stall}");
        yield return Until(() => Mode == "Charge", 2f, "it charges");
        BallFrost.Clear(ball);
        ballHealth.IsInvincible = false;
        float before = ballHealth.CurrentHealth;
        yield return Until(() => Mode == "Stalled", 3f, "it hits the boards");
        float crashed = Time.time, dealt = before - ballHealth.CurrentHealth;
        Check(Mathf.Abs(dealt - 20f * Hurt) < 0.1f, $"a charge at a still ball: {dealt:0.0} HP (20 x{Hurt:0.00})");
        Put(Centre);
        yield return Steps(20);
        float hp = plow.Health.CurrentHealth;
        AbilityUtil.Damage(plow.Health, 10f);
        Check(Mathf.Abs(hp - plow.Health.CurrentHealth - 15f) < 0.01f, $"stalled: a 10 hit deals {hp - plow.Health.CurrentHealth:0.0}");
        yield return Shot($"3_stall_{stall}");
        yield return Until(() => Mode != "Stalled", 4f, "the stall ends");
        Check(Mathf.Abs(Time.time - crashed - stall) < 0.08f, $"it's stalled for {Time.time - crashed:0.00} s");
        yield return Until(() => Mode == "Drive", 2f, "it drives on");
        hp = plow.Health.CurrentHealth;
        AbilityUtil.Damage(plow.Health, 10f);
        Check(Mathf.Abs(hp - plow.Health.CurrentHealth - 10f) < 0.01f, $"driving: a 10 hit deals {hp - plow.Health.CurrentHealth:0.0}");
        if (!full) yield break;

        // The second: a shot past the raised blade, then out of the way, then under the icicles.
        yield return Until(() => Mode == "Aim" && Get<float>(plow, "timer") < 0.3f, 8f, "it aims again");
        Vector2 aim = Get<Vector2>(plow, "aim");
        hp = plow.Health.CurrentHealth;
        Put(plowBody.position + aim * 2.6f, -aim * 14f);
        yield return Steps(12);
        Check(hp - plow.Health.CurrentHealth > 90f, $"the raised blade doesn't block: {hp - plow.Health.CurrentHealth:0} HP from the front");
        Put(plowBody.position - aim * 0.5f + Vector2.Perpendicular(aim) * 0.1f);
        yield return Until(() => Mode == "Stalled", 4f, "it hits the boards again");
        Icicles icicles = Get<Icicles>(plow, "icicles");
        Check(icicles != null, "icicles shake loose");
        if (icicles == null) yield break;
        RectInt under = Get<RectInt>(icicles, "under");
        Vector2Int end = Vector2.Distance(under.min, plowBody.position) > Vector2.Distance(under.max - Vector2Int.one, plowBody.position) ? under.min : under.max - Vector2Int.one;
        yield return Steps(2);
        ballHealth.IsInvincible = false;
        Put(LevelLayout.CellCenter(end));
        before = ballHealth.CurrentHealth;
        yield return Steps(20);
        bool warned = Get<List<SpriteRenderer>>(icicles, "shadows").All(s => s.enabled) && ballHealth.CurrentHealth == before;
        yield return Shot("3_icicles");
        yield return Steps(20);
        Check(warned && Mathf.Abs(before - ballHealth.CurrentHealth - 12f * Hurt) < 0.1f,
              $"icicles along {under}: shadows first ({warned}), then {before - ballHealth.CurrentHealth:0.0} HP (12 x{Hurt:0.00})");
        Check(Mathf.Min(under.xMin - room.Rect.xMin, room.Rect.xMax - under.xMax, under.yMin - room.Rect.yMin, room.Rect.yMax - under.yMax) == 0
              && Mathf.Min(under.width, under.height) == 1, "they hang along the boards");
        yield return Steps(5);
        Check(icicles == null, "and don't grow back");

        // The real ball, from behind the stalled plow.
        Vector2 from = plowBody.position - Get<Vector2>(plow, "aim") * 2.2f;
        hp = plow.Health.CurrentHealth;
        Put(from, Get<Vector2>(plow, "aim") * 13f);
        yield return Steps(20);
        Check(Mode == "Stalled" && hp - plow.Health.CurrentHealth > 120f, $"a full shot at the stalled plow: {hp - plow.Health.CurrentHealth:0} HP");
        Put(Centre);
    }

    // ------------------------------------------------------------------ the end, and the hard version

    private IEnumerator Defeat()
    {
        yield return Until(() => Mode == "Drive", 6f, "back on its laps");
        Put(Centre);
        yield return Until(() => Patches(false).Count > 4 && Patches(true).Count > 2 && Get<List<List<Vector2Int>>>(plow, "drifts").Count > 0, 12f, "polish, slush and drifts to clear");
        Set(plow, "volleyTimer", 0f);
        yield return Until(() => FindObjectOfType<LobbedSnowball>() != null, 8f, "a snowball in the air");
        int beaten = RunState.BossesBeaten.Count, enemyKinds = RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind));
        AbilityUtil.Damage(plow.Health, 99999f);
        yield return Steps(3);
        int patches = FindObjectsOfType<GroundPatch>().Length, snowy = gen.Obstacles.Sand.Count(room.Rect.Contains);
        Check(patches == 0 && snowy == 12, $"beaten: {patches} changed tiles and {snowy - 12} tiles of its drifts left");
        float before = ballHealth.CurrentHealth;
        yield return Steps(60);
        yield return Shot("4_beaten");
        yield return Until(() => room.State == BossRoom.BossState.Defeated, 5f, "the arena is won");
        yield return Steps(60);
        int left = FindObjectsOfType<GroundPatch>().Length, thrown = FindObjectsOfType<LobbedSnowball>().Length, hanging = FindObjectsOfType<Icicles>().Count(row => room.Rect.Overlaps(Get<RectInt>(row, "under"))); // other rooms have their own
        Check(ballHealth.CurrentHealth >= before && left + thrown + hanging == 0,
              $"afterwards the ball loses {before - ballHealth.CurrentHealth:0.0} HP, and {left} changed tiles, {thrown} snowballs and {hanging} icicle rows are left ({FindObjectsOfType<Icicles>().Length} on the whole hole)");
        float drag = 0f;
        yield return DragAt(Vector2Int.FloorToInt(Centre + Vector2.left * 2f), d => drag = d);
        Check(room.State == BossRoom.BossState.Defeated && gen.CurrentCup != null && gen.CurrentCup.gameObject.activeSelf && Mathf.Abs(drag - 0.25f) < 0.001f,
              "the cup is up, on plain ice");
        Check(RunState.BossesBeaten.Count == beaten + 1 && RunState.BossesBeaten.Contains(BossKind.Snowplow)
              && RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind)) == enemyKinds, "it counts as beaten, but not as an enemy boss");
        Check(!plow.GetComponent<Collider2D>().enabled && plow.GetComponentInChildren<SpriteRenderer>().sprite?.name == "Plow_Wreck0", "the wreck stays");
    }

    private IEnumerator Hard()
    {
        Check(plow.Hard && BossCatalog.NameOf(BossKind.Snowplow, true) == "THE SNOWPLOW IS BACK", "hole 18 has the hard one");
        Put(Centre);
        float fastest = 0f;
        int most = 0;
        bool twoLanes = false;
        int row = room.Rect.yMin + 2; // the bottom straight's middle row
        for (int i = 0; i < 800; i++)
        {
            Vector2 from = plowBody.position;
            yield return new WaitForFixedUpdate();
            fastest = Mathf.Max(fastest, Vector2.Distance(plowBody.position, from) / Time.fixedDeltaTime);
            most = Mathf.Max(most, FindObjectsOfType<GroundPatch>().Length);
            HashSet<Vector2Int> polished = new HashSet<Vector2Int>(Patches(false).Select(p => p.Key));
            int x = room.Rect.xMin + 11;
            twoLanes |= polished.Contains(new Vector2Int(x, row - 1)) && polished.Contains(new Vector2Int(x, row + 1)) && !polished.Contains(new Vector2Int(x, row));
        }

        yield return Shot("5_hard");
        Check(twoLanes, "it polishes two lanes, with a row of plain ice between");
        Check(fastest > 4.6f && fastest < 5.2f, $"it laps at {fastest:0.0} u/s (4.2 on hole 9)");
        Check(most < 90, $"at most {most} polished tiles at once");
        yield return Gritter(5, 30f);
        yield return Whiteout(1.8f, false);
    }
}
