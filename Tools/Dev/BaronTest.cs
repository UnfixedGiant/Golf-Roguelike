using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

/// <summary>
/// Dev check (PLAN.md 15d) of the Snow Baron: which holes deal him, his volleys, drifts, guard, boulder and head with the
/// real ball, the defeat, and two-boss fights beside the Lighthouse and the Windsock. Kept in Tools/Dev; copy into
/// Assets/Scripts/Dev to run (DevBoot suite "Baron", BossTest "2:"). Writes Temp/BaronTest.txt, and
/// Temp/PlaytestShots/Baron_*.png. About a minute.
/// </summary>
public class BaronTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Log = "Temp/BaronTest.txt";
    private const string ForestBosses = "TeeRex,GopherQueen,Windsock,Lighthouse";

    private CourseGenerator gen;
    private Ball ball;
    private HealthController ballHealth;
    private BossRoom room;
    private SnowBaron baron;
    private Rigidbody2D baronBody;
    private int failed;
    private float lost;        // HP the last shot took off him
    private float impactSpeed; // the ball's, just before that
    private float guardedPerSpeed;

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

    private string Mode
    {
        get => Field(typeof(SnowBaron), "mode").GetValue(baron).ToString();
        set => Set(baron, "mode", Enum.Parse(Field(typeof(SnowBaron), "mode").FieldType, value));
    }

    private Vector2 Centre => room.Rect.center;
    private Vector2 Middle => baronBody.position + baron.GetComponent<CircleCollider2D>().offset;
    private float Hurt => ballHealth.DifficultyMultiplier * ballHealth.DamageTakenMultiplier;
    private MonoBehaviour Boulder => Get<MonoBehaviour>(baron, "boulder");
    private Vector2 BoulderAt => Boulder.GetComponent<Rigidbody2D>().position;
    private int Snow => gen.Obstacles.Sand.Count(room.Rect.Contains);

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

    private const float DoorDepth = 0.25f; // a closed gate stands 0.2 outside the edge

    private static IEnumerator Shot(string name)
    {
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/Baron_{name}.png");
        yield return null;
        yield return null;
    }

    private void Put(Vector2 at, Vector2 velocity = default)
    {
        ball.Body.position = at;
        ball.transform.position = at;
        ball.Body.velocity = velocity;
    }

    /// <summary>He just stands there, guarded, so one thing at a time can be measured.</summary>
    private void Hold(string mode = "Wait")
    {
        Mode = mode;
        Set(baron, "timer", 999f);
    }

    private void Release()
    {
        Mode = "Wait";
        Set(baron, "timer", 0f);
    }

    // ------------------------------------------------------------------ the run

    private IEnumerator Run()
    {
        CourseDefinition glacier = Courses.Find("Glacier"), forest = Courses.Default;
        Check(gen.Course == glacier && gen.BossArena != null && gen.BossArena.Kind == BossKind.SnowBaron, $"a Boss Test of him starts on the Glacier ({gen.Course.id})");
        Force(24); // from here on, the holes' own pools
        Time.timeScale = 0f;
        ball.Teleport(new Vector2(-50f, -50f));
        yield return Pools(glacier, forest);
        Time.timeScale = 1f;
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step per frame, as fast as the editor can go

        yield return StartFight(3);
        if (baron != null)
        {
            yield return Volleys();
            yield return Drifts();
            yield return Guard();
            yield return RollingBoulder();
            yield return BoulderAndBall();
            yield return Launches();
            yield return Head();
            yield return Defeat();
        }

        yield return StartFight(3);
        if (baron != null) yield return DeathInPhase2();
        yield return StartFight(3);
        if (baron != null) yield return Enraged();
        yield return Pair(BossKind.Lighthouse);
        yield return Pair(BossKind.Windsock);
        Time.captureDeltaTime = 0f;
        File.AppendAllText(Log, $"DONE {failed} failed\n");
    }

    /// <summary>The bosses <paramref name="hole"/> must deal (none: its own pick).</summary>
    private static void Force(int hole, params BossKind[] kinds)
    {
        List<BossKind> forced = (List<BossKind>)typeof(BossTest).GetField("bosses", Any).GetValue(null);
        forced.Clear();
        forced.AddRange(kinds);
        typeof(BossTest).GetProperty("FirstHole").SetValue(null, hole);
    }

    private IEnumerator Pools(CourseDefinition glacier, CourseDefinition forest)
    {
        string Listed(CourseDefinition course) => string.Join("  ", course.bossHoles.Select(hole => $"{hole.hole}:{string.Join(",", hole.pool)}"));
        string big = ForestBosses, three = "TeeRex,GopherQueen,Windsock";
        Check(Listed(forest) == $"3:{three}  6:{big}  9:GolfCart  12:{big}  15:{big}  18:GolfCart  21:{big}  24:{big}  27:GolfCart", "the Forest's pools: " + Listed(forest));
        big = "Windsock,Lighthouse,SnowBaron,Emperor";
        Check(Listed(glacier) == $"3:SnowBaron,Emperor  6:{big}  9:Snowplow  12:{big}  15:{big}  18:Snowplow  21:{big}  24:{big}  27:Snowplow", "the Glacier's pools: " + Listed(glacier));

        HashSet<BossKind> dealt = (HashSet<BossKind>)typeof(RunState).GetField("bossesDealt", Any).GetValue(null);
        int seedWas = Get<int>(gen, "runSeed");
        int third = 0, his = 0, all = 0, inPairs = 0;
        const int seeds = 12;
        string sample = "";
        for (int seed = 1; seed <= seeds; seed++)
        {
            dealt.Clear();
            Set(gen, "runSeed", seed * 977);
            List<BossKind> met = new List<BossKind>();
            foreach (int hole in new[] { 3, 6, 12, 15, 21, 24 })
            {
                gen.Generate(hole);
                yield return null;
                if (hole == 24)
                {
                    if (gen.BossArena.Contexts.Any(c => c.Kind == BossKind.SnowBaron)) inPairs++;
                    if (gen.BossArena.Contexts.Select(c => c.Kind).Distinct().Count() != 2) Check(false, "hole 24 without two different bosses");
                    continue;
                }

                if (hole < 21) met.Add(gen.BossArena.Kind);
                BossContext boss = gen.BossArena.Contexts[0];
                bool baronHole = boss.Kind == BossKind.SnowBaron;
                if (hole == 3 && (baronHole || boss.Kind == BossKind.Emperor) && Mathf.Approximately(boss.Health, 1800f) && gen.BossArena.Rect.size == new Vector2Int(20, 12) && Snowy(gen.BossArena.Rect) == (baronHole ? 16 : 0)) third++;
                if (hole == 3 && baronHole) his++;
            }

            if (met.Distinct().Count() == 4) all++;
            sample = string.Join(", ", met);
        }

        Check(third == seeds && his > 0 && his < seeds, $"hole 3 deals him (with 16 tiles of snow) or the Emperor (without), with 1800 HP, in {third} of {seeds} seeds, him in {his}");
        Check(all == seeds, $"holes 3-15 deal all four before a rematch in {all} of {seeds} seeds ({sample})");
        Check(inPairs > 0, $"he's one of hole 24's pair in {inPairs} of {seeds} seeds");
        dealt.Clear();
        Set(gen, "runSeed", seedWas);
    }

    private int Snowy(RectInt rect) => gen.Obstacles.Sand.Count(rect.Contains);

    private IEnumerator StartFight(int hole)
    {
        if (hole == 3) Force(3, BossKind.SnowBaron); // or it might deal the Emperor
        baron = null;
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(-50f, -50f));
        gen.Generate(hole);
        yield return Steps(5);
        room = gen.BossArena;
        ballHealth.SetMaximumHealth(100000f, true);
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(room.Rect.xMin + 3f, Centre.y));
        yield return Until(() => room.State == BossRoom.BossState.Fighting, 6f, "the fight starts");
        baron = room.Bosses.OfType<SnowBaron>().FirstOrDefault();
        Check(baron != null, $"hole {hole}: the Snow Baron arrives");
        if (baron == null) yield break;
        baronBody = baron.GetComponent<Rigidbody2D>();
        Vector2 anchor = room.Contexts.First(c => c.Kind == BossKind.SnowBaron).Anchor;
        Check(Vector2.Distance(baronBody.position, anchor) < 0.01f && (hole != 3 || anchor == Centre), $"he stands at his anchor, {anchor - Centre} from the arena's middle");
        Put(Centre + new Vector2(-4f, -2f));
        yield return Until(() => Mode != "Intro", 4f, "his intro ends");
    }

    // ------------------------------------------------------------------ phase 1

    private IEnumerator Volleys()
    {
        yield return Shot("1_idle");
        yield return Until(() => FindObjectOfType<LobbedSnowball>() != null, 4f, "a volley");
        float full = ballHealth.CurrentHealth, peak = 0f, dealt = 0f;
        HashSet<int> balls = new HashSet<int>();
        yield return Shot("1_throw");
        Vector2 target = Get<Vector2>(FindObjectOfType<LobbedSnowball>(), "to");
        while (Mode == "Throw" || FindObjectOfType<LobbedSnowball>() != null)
        {
            foreach (LobbedSnowball lob in FindObjectsOfType<LobbedSnowball>()) balls.Add(lob.GetInstanceID());
            float now = ballHealth.CurrentHealth;
            if (dealt == 0f) dealt = full - now;
            if (ball.TryGetComponent(out BallFrost frost)) peak = Mathf.Max(peak, frost.Amount);
            yield return new WaitForFixedUpdate();
        }

        if (ball.TryGetComponent(out BallFrost last)) peak = Mathf.Max(peak, last.Amount); // the loop ends as the third one lands
        Check(balls.Count == 3, $"a volley of {balls.Count} snowballs");
        Check(Vector2.Distance(target, ball.Body.position) < 0.1f, "aimed at a still ball");
        Check(Mathf.Abs(dealt - 8f * Hurt) < 0.1f, $"a snowball deals {dealt:0.0} HP (8 x{Hurt:0.00})");
        Check(Mathf.Abs(peak - 90f) < 1f && !ball.IsIced, $"frost {peak:0} from all three on a still ball");
        Check(!gen.Obstacles.Sand.Contains(Vector2Int.FloorToInt(ball.Body.position)), "and no drift under it");

        yield return Until(() => Mode == "Wait", 4f, "he stops repacking");
        yield return Opening("volley");

        // Rolling: it goes for where the ball will stop.
        BallFrost.Clear(ball);
        Put(Centre + new Vector2(-6f, -3.5f), Vector2.right * 2.5f);
        Release();
        yield return Until(() => FindObjectOfType<LobbedSnowball>() != null, 2f, "another volley");
        target = Get<Vector2>(FindObjectOfType<LobbedSnowball>(), "to");
        Vector2 from = ball.Body.position;
        Hold();
        yield return Until(() => ball.IsStopped, 15f, "the ball stops");
        Check(Vector2.Distance(target, ball.Body.position) < 0.4f && Vector2.Distance(from, target) > 0.8f,
              $"at a rolling one, it's {Vector2.Distance(target, ball.Body.position):0.00} tiles off where the ball stops, {Vector2.Distance(from, target):0.0} ahead of it");
        Release();
    }

    /// <summary>His next opening: its length, and the stars.</summary>
    private IEnumerator Opening(string after)
    {
        yield return Until(() => Mode == "Pack", 12f, "he repacks after a " + after);
        float start = Time.time;
        yield return Steps(10);
        bool stars = Get<SpriteRenderer>(baron, "openingStars").enabled;
        yield return Shot($"{baron.Phase}_pack");
        yield return Until(() => Mode != "Pack", 4f, "he's done repacking");
        yield return null;
        yield return null;
        Check(stars && !Get<SpriteRenderer>(baron, "openingStars").enabled && Mathf.Abs(Time.time - start - 1.5f) < 0.1f,
              $"he repacks for {Time.time - start:0.00} s after a {after}, with stars ({stars}), and they go");
    }

    private IEnumerator Drifts()
    {
        // The ball is always gone by the time a snowball lands, and once it lay on the cup's tile.
        Vector2 cup = LevelLayout.CellCenter(gen.Layout.CupCell);
        Vector2[] spots = { cup, Centre + new Vector2(-6f, 3f), Centre + new Vector2(5f, -3f), Centre + new Vector2(-3f, -4f), Centre + new Vector2(3f, 4f),
                            Centre + new Vector2(-7f, 0f), Centre + new Vector2(0f, -4f), Centre + new Vector2(-4f, 1f), Centre + new Vector2(6f, 2f) };
        List<Vector2Int> own = Get<List<Vector2Int>>(baron, "drifts");
        own.ForEach(gen.MeltDrift);
        own.Clear();
        int spot = 0, most = 0, snowBefore = Snow;
        bool underBall = false, onCup = false, countsAgree = true;
        HashSet<Vector2Int> seen = new HashSet<Vector2Int>();
        HashSet<int> thrown = new HashSet<int>();
        Put(spots[0]);
        float end = Time.time + 25f;
        while (Time.time < end && thrown.Count < 12)
        {
            foreach (LobbedSnowball lob in FindObjectsOfType<LobbedSnowball>())
            {
                if (thrown.Add(lob.GetInstanceID())) Put(spots[++spot % spots.Length]);
            }

            most = Mathf.Max(most, own.Count);
            foreach (Vector2Int drift in own)
            {
                if (seen.Add(drift)) underBall |= drift == Vector2Int.FloorToInt(ball.Body.position);
            }

            onCup |= gen.Obstacles.Sand.Contains(gen.Layout.CupCell);
            countsAgree &= Snow == snowBefore + own.Count;
            yield return new WaitForFixedUpdate();
        }

        yield return Until(() => FindObjectOfType<LobbedSnowball>() == null, 3f, "they come down");
        most = Mathf.Max(most, own.Count);
        Check(thrown.Count >= 12 && most == 4 && seen.Count >= 7 && countsAgree && !underBall && !onCup,
              $"{thrown.Count} snowballs that miss leave {seen.Count} drifts, at most {most} at a time (snow on the ground agrees: {countsAgree}); on the ball: {underBall}, on the cup: {onCup}");
        Vector2Int newest = own[own.Count - 1];
        Hold();
        Put(LevelLayout.CellCenter(newest));
        yield return Steps(3);
        Check(ball.SurfaceDragMultiplier == gen.SandDrag, $"a drift slows the ball: drag x{ball.SurfaceDragMultiplier:0.0}");
        yield return Shot("1_drifts");
    }

    /// <summary>A shot along a line through his middle.</summary>
    private IEnumerator Shoot(Vector2 way, float distance = 3.5f)
    {
        BallFrost.Clear(ball);
        Put(Middle - way * distance, way * 14f);
        float before = baron.Health.CurrentHealth;
        impactSpeed = 14f;
        for (int i = 0; i < 25; i++)
        {
            yield return new WaitForFixedUpdate();
            if (baron.Health.CurrentHealth == before) impactSpeed = ball.Body.velocity.magnitude;
        }

        lost = before - baron.Health.CurrentHealth;
    }

    private IEnumerator Guard()
    {
        baron.Health.AddHealth(99999f);
        Hold();
        float guarded = float.MaxValue, open = float.MaxValue;
        for (int i = 0; i < 3; i++) // a crit can't hit three times running, all but surely
        {
            baron.Health.AddHealth(99999f); // or he could drop to phase 2
            yield return Shoot(Vector2.right);
            guarded = Mathf.Min(guarded, lost / impactSpeed);
        }

        for (int i = 0; i < 2; i++)
        {
            Put(Centre + new Vector2(-4f, -2f));
            baron.Health.AddHealth(99999f);
            Release();
            yield return Until(() => Mode == "Pack", 8f, "he repacks");
            yield return Steps(3);
            yield return Shoot(Vector2.right);
            open = Mathf.Min(open, lost / impactSpeed);
        }

        guardedPerSpeed = guarded;
        Check(guarded > 1f && Mathf.Abs(open / guarded - 2f) < 0.12f, $"a full shot deals {guarded * 14f:0} HP through his guard, {open * 14f:0} while he repacks (x{open / guarded:0.00})");
        Hold();
        float before = baron.Health.CurrentHealth;
        AbilityUtil.Damage(baron.Health, 50f);
        Check(Mathf.Abs(before - baron.Health.CurrentHealth - 50f) < 0.1f, $"a blessing's 50 through his guard deals {before - baron.Health.CurrentHealth:0}");
        Check(baron.Phase == 1 && Vector2.Distance(baronBody.position, Centre) < 0.01f, "he hasn't moved");
    }

    // ------------------------------------------------------------------ phase 2

    private void DamageTo(float share) => AbilityUtil.Damage(baron.Health, baron.Health.CurrentHealth - baron.Health.MaximumHealth * share);

    private IEnumerator RollingBoulder()
    {
        DamageTo(0.68f);
        yield return Steps(80);
        Check(baron.Phase == 1 && Boulder == null, "still in phase 1 at 68% HP");
        Put(Middle); // the worst place for the boulder to appear
        DamageTo(0.66f);
        yield return Until(() => baron.Phase == 2, 3f, "phase 2 below 2/3 HP");
        float full = ballHealth.CurrentHealth;
        Check(Boulder != null && Vector2.Distance(BoulderAt, ball.Body.position) > 1.2f, $"at 66%, the boulder breaks off {(Boulder != null ? Vector2.Distance(BoulderAt, ball.Body.position) : 0f):0.0} tiles from a ball lying under him");
        if (Boulder == null) yield break;
        yield return Steps(20);
        Check(ballHealth.CurrentHealth == full, "and leaves that ball alone");
        Put(Centre + new Vector2(-3f, -2f));
        yield return Shot("2_boulder");

        Hold();
        ball.SetFrozen(true); // out of its way
        yield return WatchBoulder(45f, "alone in the arena");
        ball.SetFrozen(false);
    }

    /// <summary>It has to keep rolling, all over the arena, inside it and off him.</summary>
    private IEnumerator WatchBoulder(float seconds, string where)
    {
        const float radius = 0.8f;
        HashSet<Vector2Int> seen = new HashSet<Vector2Int>();
        float slowest = float.MaxValue, stuck = float.MaxValue, outside = 0f, deepest = 0f, into = 0f;
        Collider2D[] solids = new Collider2D[4];
        Queue<Vector2> trail = new Queue<Vector2>();
        for (float t = 0f; t < seconds && Boulder != null; t += Time.fixedDeltaTime)
        {
            Vector2 from = BoulderAt;
            yield return new WaitForFixedUpdate();
            if (Boulder == null) break;
            Vector2 at = BoulderAt;
            seen.Add(Vector2Int.FloorToInt(at));
            slowest = Mathf.Min(slowest, Get<Vector2>(Boulder, "velocity").magnitude);
            outside = Mathf.Max(outside, room.Rect.xMin + radius - at.x, at.x - room.Rect.xMax + radius, room.Rect.yMin + radius - at.y, at.y - room.Rect.yMax + radius);
            deepest = Mathf.Max(deepest, radius + baron.GetComponent<CircleCollider2D>().radius - Vector2.Distance(at, Middle));
            if (Physics2D.OverlapCircle(at, radius - 0.1f, Geometry.WallFilter, solids) > 0) into += Time.fixedDeltaTime;
            trail.Enqueue(at);
            if (trail.Count > 150)
            {
                trail.Dequeue();
                stuck = Mathf.Min(stuck, trail.Max(p => Vector2.Distance(p, at))); // the furthest it has been from here in 3 s
            }
        }

        Check(slowest > 2.9f && stuck > 1f && seen.Count > (seconds > 30f ? 60 : 20), $"{where}, for {seconds:0} s it never rolls slower than {slowest:0.0} u/s, is always {stuck:0.0}+ tiles from where it was, and crosses {seen.Count} tiles");
        Check(outside < DoorDepth && deepest < 0.15f && into == 0f, $"it stays inside ({outside:0.00} over the edge), out of solid things ({into:0.00} s in one) and off him ({deepest:0.00} deep)");
    }

    private void PlaceBoulder(Vector2 at, Vector2 velocity)
    {
        Boulder.GetComponent<Rigidbody2D>().position = at;
        Boulder.transform.position = at;
        Set(Boulder, "velocity", velocity);
        Set(Boulder, "hit", 0f);
    }

    private IEnumerator BoulderAndBall()
    {
        Hold();
        yield return Steps(60); // his last snowballs
        ballHealth.IsInvincible = false;
        Put(Centre + new Vector2(-6f, -3f));
        PlaceBoulder(Centre + new Vector2(-8f, -4.5f), new Vector2(2.4f, 1.8f));
        float full = ballHealth.CurrentHealth;
        yield return Until(() => ballHealth.CurrentHealth < full, 2f, "it reaches the ball");
        float shoved = ball.Body.velocity.magnitude;
        Check(Mathf.Abs(full - ballHealth.CurrentHealth - 12f * Hurt) < 0.1f && shoved > 5f, $"it rolls into a still ball: {full - ballHealth.CurrentHealth:0.0} HP (12 x{Hurt:0.00}), shoved off at {shoved:0.0} u/s");
        Vector2 at = ball.Body.position;
        yield return Steps(25);
        Check(Vector2.Distance(at, ball.Body.position) > 1f, $"the ball gets away ({Vector2.Distance(at, ball.Body.position):0.0} tiles in half a second)");

        // Held in its way all the time: one hit per cooldown.
        yield return Steps(40);
        List<float> hits = new List<float>();
        full = ballHealth.CurrentHealth;
        for (int i = 0; i < 150; i++)
        {
            ballHealth.IsInvincible = false;
            Put(BoulderAt + Get<Vector2>(Boulder, "velocity").normalized * 0.7f);
            yield return new WaitForFixedUpdate();
            if (ballHealth.CurrentHealth < full) hits.Add(Time.time);
            full = ballHealth.CurrentHealth;
        }

        float gap = hits.Skip(1).Select((t, i) => t - hits[i]).DefaultIfEmpty(0f).Min();
        Check(hits.Count >= 2 && hits.Count <= 4 && gap > 0.77f, $"a ball held in front of it is hit {hits.Count} times in 3 s, {gap:0.00} s apart at least");
    }

    /// <summary>A shot at the boulder, 2.5 tiles short of him.</summary>
    private IEnumerator Launch(Vector2 way, string mode)
    {
        baron.Health.AddHealth(99999f);
        Hold(mode);
        yield return Steps(40);
        ballHealth.IsInvincible = false;
        BallFrost.Clear(ball);
        PlaceBoulder(Middle - way * 4f, Vector2.Perpendicular(way) * 0.1f + way * 3f);
        Put(Middle - way * 7f, way * 14f);
        float full = ballHealth.CurrentHealth, before = baron.Health.CurrentHealth, fastest = 0f, speed = 14f;
        bool launched = false;
        for (int i = 0; i < 100 && baron.Health.CurrentHealth == before; i++)
        {
            if (!launched) speed = ball.Body.velocity.magnitude;
            yield return new WaitForFixedUpdate();
            launched |= Get<float>(Boulder, "hit") > 0f;
            fastest = Mathf.Max(fastest, Get<Vector2>(Boulder, "velocity").magnitude);
            if (launched && i % 100 == 12 && mode == "Wait") yield return Shot("2_launch");
        }

        lost = before - baron.Health.CurrentHealth;
        yield return Steps(5);
        float after = Get<Vector2>(Boulder, "velocity").magnitude;
        Check(launched && ballHealth.CurrentHealth == full && fastest > 8.5f, $"a full shot launches it at {fastest:0.0} u/s and doesn't hurt the ball");
        Check(Mathf.Abs(lost / speed / guardedPerSpeed - 3f) < 0.15f, $"into him ({mode}): {lost:0} HP, x{lost / speed / guardedPerSpeed:0.00} what that hit does through his guard");
        Check(Mathf.Abs(after - 3f) < 0.1f && Vector2.Dot(Get<Vector2>(Boulder, "velocity"), BoulderAt - Middle) > 0f, $"it bounces off and rolls on at {after:0.0} u/s");
        Check(Get<float>(baron, "staggered") > 0f, "he staggers");
    }

    private IEnumerator Launches()
    {
        yield return Launch(Vector2.right, "Wait");
        yield return Shot("2_hit");
        yield return Steps(40);
        yield return Launch(Vector2.left, "Pack");
        Release();
        Put(Centre + new Vector2(-4f, -3f));
        yield return Until(() => FindObjectsOfType<LobbedSnowball>().Length > 0, 5f, "he throws in phase 2 too");
        yield return Shot("2_throw");
        yield return Opening("volley");
    }

    // ------------------------------------------------------------------ phase 3

    private IEnumerator Head()
    {
        Hold();
        DamageTo(0.35f);
        yield return Steps(80);
        Check(baron.Phase == 2 && Boulder != null, "still in phase 2 at 35% HP");
        yield return Until(() => FindObjectOfType<LobbedSnowball>() == null, 3f, "no snowballs left");
        DamageTo(0.32f);
        yield return Until(() => baron.Phase == 3, 3f, "phase 3 below 1/3 HP");
        yield return Steps(2);
        Check(Boulder == null, "the boulder bursts");
        baron.Health.AddHealth(99999f);
        BallFrost.Clear(ball);

        int hitsOf8 = 0, hitsOf12 = 0, others = 0, coals = 0, mostCoal = 0;
        float outside = 0f, into = 0f;
        Collider2D[] solids = new Collider2D[4];
        float radius = baron.GetComponent<CircleCollider2D>().radius;
        for (int roll = 0; roll < 4; roll++)
        {
            yield return Until(() => Mode == "Aim", 6f, "he aims");
            Vector2 spot = Middle + (Centre - Middle).normalized * 3.5f + Vector2.down * 0.5f;
            Put(spot);
            float start = Time.time;
            yield return Steps(20);
            if (roll == 0)
            {
                Check(Get<SpriteRenderer>(baron, "lane").enabled, "the red lane shows");
                yield return Shot("3_aim");
            }

            yield return Until(() => Mode == "Roll", 3f, "he launches himself");
            Vector2 aim = Get<Vector2>(baron, "aim"), toBall = ball.Body.position - Middle;
            if (roll == 0) Check(Vector2.Angle(aim, toBall) < 5f && Time.time - start > 0.35f, $"{Vector2.Angle(aim, toBall):0} degrees off the ball, {Time.time - start:0.00} s after he took aim");
            start = Time.time;
            Vector2 from = Middle;
            float way = 0f, full = ballHealth.CurrentHealth, fastest = 0f;
            HashSet<int> flying = new HashSet<int>();
            int step = 0;
            while (Mode == "Roll" && Time.time < start + 6f)
            {
                ballHealth.IsInvincible = false;
                if (roll > 0) Put(spot); // held there, for the coal to find
                yield return new WaitForFixedUpdate();
                step++;
                way += Vector2.Distance(from, Middle);
                fastest = Mathf.Max(fastest, Vector2.Distance(from, Middle) / Time.fixedDeltaTime);
                from = Middle;
                outside = Mathf.Max(outside, room.Rect.xMin + radius - from.x, from.x - room.Rect.xMax + radius, room.Rect.yMin + radius - from.y, from.y - room.Rect.yMax + radius);
                if (Physics2D.OverlapCircle(from, radius - 0.1f, Geometry.WallFilter, solids) > 0) into += Time.fixedDeltaTime;
                RangeBall[] coal = FindObjectsOfType<RangeBall>();
                mostCoal = Mathf.Max(mostCoal, coal.Length);
                foreach (RangeBall lump in coal) if (flying.Add(lump.GetInstanceID())) coals++;
                float hit = (full - ballHealth.CurrentHealth) / Hurt;
                full = ballHealth.CurrentHealth;
                if (Mathf.Abs(hit - 8f) < 0.05f) hitsOf8++;
                else if (Mathf.Abs(hit - 12f) < 0.05f) hitsOf12++;
                else if (hit > 0.05f && Mathf.Abs(hit % 4f) > 0.1f && Mathf.Abs(hit % 4f) < 3.9f) others++; // two at once add up to 16 or 20
                if (roll == 0 && step == 20) yield return Shot("3_roll");
                if (roll == 1 && step == 64) yield return Shot("3_spit");
                from = Middle; // a screenshot takes a few steps
            }

            float rolled = Time.time - start;
            if (roll == 0)
            {
                Check(rolled > 2f && rolled < 3.1f && way > 9f && fastest > 10f && fastest < 13f, $"he rolls for {rolled:0.0} s, {way:0} tiles, from {fastest:0.0} u/s");
                yield return Opening("roll");
            }
        }

        Check(coals >= 8 && mostCoal >= 3 && mostCoal <= 10, $"{coals} lumps of coal over 4 rolls, at most {mostCoal} at once");
        Check(hitsOf8 > 0 && hitsOf12 > 0 && others == 0, $"the ball took {hitsOf8} hits of 8 (coal), {hitsOf12} of 12 (the head) and {others} of anything else");
        Check(!ball.TryGetComponent(out BallFrost frost) || frost.Amount == 0f, "and no frost");
        Check(outside < DoorDepth && into == 0f, $"he stays inside the arena ({outside:0.00} over the edge, {into:0.00} s in something solid)");

        yield return Until(() => Mode == "Pack", 8f, "he repacks");
        yield return Steps(5);
        yield return Shoot(room.Rect.center.x > Middle.x ? Vector2.left : Vector2.right, 3f);
        Check(lost / impactSpeed > guardedPerSpeed * 1.85f, $"a full shot at the head while he repacks: {lost:0} HP");
        Hold();
    }

    // ------------------------------------------------------------------ the end

    private IEnumerator Beaten(string how)
    {
        int beaten = RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind));
        AbilityUtil.Damage(baron.Health, 999999f);
        yield return Steps(3);
        Check(baron.IsDying && FindObjectsOfType<RangeBall>().Length == 0 && Boulder == null && FindObjectsOfType<ContactHazard>().Count(h => h.name == "Hazard") == 0 && Snow == 16,
              $"beaten {how}: {FindObjectsOfType<RangeBall>().Length} coal and {Snow - 16} drifts of his left, and no boulder");
        ballHealth.IsInvincible = false;
        float before = ballHealth.CurrentHealth;
        yield return Steps(15);
        yield return Shot("4_death");
        yield return Until(() => room.State == BossRoom.BossState.Defeated, 5f, "the arena is won");
        yield return Steps(60);
        Check(ballHealth.CurrentHealth >= before && FindObjectsOfType<LobbedSnowball>().Length == 0 && Snow == 16, "nothing hurts the ball afterwards, and nothing new lands");
        Check(gen.CurrentCup != null && gen.CurrentCup.gameObject.activeSelf, "the cup is up");
        Check(RunState.BossesBeaten.Contains(BossKind.SnowBaron) && RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind)) == beaten + 1, "he counts as an enemy boss");
        Check(!baron.GetComponent<Collider2D>().enabled && baron.GetComponentInChildren<SpriteRenderer>().sprite?.name == "Baron_Corpse0", "what's left of him stays, flat");
        yield return Shot("4_beaten");
    }

    private IEnumerator Defeat()
    {
        Put(Centre + new Vector2(-5f, -4f));
        Release();
        yield return Until(() => FindObjectsOfType<RangeBall>().Length > 0, 8f, "coal in the air");
        yield return Beaten("with coal in the air");
    }

    private IEnumerator DeathInPhase2()
    {
        DamageTo(0.6f);
        yield return Until(() => baron.Phase == 2, 3f, "phase 2");
        Put(Centre + new Vector2(-5f, -3f));
        yield return Until(() => FindObjectsOfType<LobbedSnowball>().Length > 1, 6f, "snowballs in the air");
        yield return Beaten("with snowballs in the air and the boulder rolling");
    }

    private IEnumerator Enraged()
    {
        Check(baron.Phase == 1 && baron.Enrage(), "enraged from phase 1");
        yield return Until(() => baron.Phase == 3, 3f, "phase 3");
        Check(Boulder == null && baron.Health.RemainingHealthPercentage == 1f, "he's a head at once, unhurt and without a boulder");
        Put(Centre + new Vector2(-4f, -2f));
        yield return Until(() => Mode == "Roll", 4f, "he rolls");
        yield return Until(() => Mode == "Pack", 4f, "and repacks");
        yield return Steps(10);
        yield return Shot("5_enraged");
    }

    // ------------------------------------------------------------------ two at once

    private IEnumerator Pair(BossKind partner)
    {
        Force(24, BossKind.SnowBaron, partner);
        yield return StartFight(24);
        Force(24);
        if (baron == null) yield break;
        BossBase other = room.Bosses.FirstOrDefault(boss => boss != baron);
        Check(room.Finale && other != null && room.Contexts[1].Kind == partner, $"hole 24: with {other?.DisplayName}");
        if (other == null) yield break;
        Put(Centre + new Vector2(-9f, -5f));
        DamageTo(0.6f);
        yield return Until(() => Boulder != null, 4f, "the boulder breaks off");
        yield return Shot("6_" + partner);
        yield return WatchBoulder(20f, "beside " + other.DisplayName);

        // The partner falls first (it may be unhurt during its intro).
        yield return Until(() => { AbilityUtil.Damage(other.Health, 999999f); return other.Health.IsDead; }, 30f, "the partner falls");
        yield return Until(() => baron.Phase == 3, 8f, "he enrages");
        yield return Steps(2);
        Check(Boulder == null, "and the boulder bursts");
        float radius = baron.GetComponent<CircleCollider2D>().radius, outside = 0f, into = 0f;
        Collider2D[] solids = new Collider2D[4];
        int rolls = 0;
        string was = "";
        for (float end = Time.time + 25f; Time.time < end && rolls < 4;)
        {
            if (Mode == "Pack" && was == "Roll") rolls++;
            was = Mode;
            Vector2 at = Middle;
            outside = Mathf.Max(outside, room.Rect.xMin + radius - at.x, at.x - room.Rect.xMax + radius, room.Rect.yMin + radius - at.y, at.y - room.Rect.yMax + radius);
            if (Physics2D.OverlapCircle(at, radius - 0.1f, Geometry.WallFilter, solids) > 0) into += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }

        yield return Shot($"6_{partner}_head");
        Check(rolls == 4 && outside < DoorDepth && into == 0f, $"the head rolls {rolls} times, {outside:0.00} over the edge and {into:0.00} s in something solid");
        AbilityUtil.Damage(baron.Health, 999999f);
        yield return Until(() => room.State == BossRoom.BossState.Defeated, 6f, "both are beaten");
        Check(gen.CurrentCup != null && gen.CurrentCup.gameObject.activeSelf, "the cup is up");
    }
}
