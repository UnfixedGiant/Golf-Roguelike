using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Dev check (PLAN.md 15d) of the Emperor: which holes deal him, his arena, slides, guard, squad, frost trail and the
/// breaking ice with the real ball, the defeat, and two-boss fights beside the Lighthouse and the Snow Baron. Kept in
/// Tools/Dev; copy into Assets/Scripts/Dev to run (DevBoot suite "Emperor", BossTest "2:"). Writes Temp/EmperorTest.txt,
/// and Temp/PlaytestShots/Emperor_*.png. A minute or two.
/// </summary>
public class EmperorTest : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Log = "Temp/EmperorTest.txt";
    private const float Radius = 0.85f;
    private const float DoorDepth = 0.25f; // a closed gate stands 0.2 outside the edge

    private CourseGenerator gen;
    private Ball ball;
    private HealthController ballHealth;
    private BossRoom room;
    private Emperor emperor;
    private Rigidbody2D body;
    private int failed;
    private int splashes;
    private float lost;        // HP the last shot took off him
    private float impactSpeed; // the ball's, just before that

    public void Begin()
    {
        File.WriteAllText(Log, "");
        Directory.CreateDirectory("Temp/PlaytestShots");
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        ballHealth = ball.GetComponent<HealthController>();
        ball.OnHazard += zone => splashes++;
        ball.Club = default; // the Wedge would lob over the water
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
        get => Field(typeof(Emperor), "mode").GetValue(emperor).ToString();
        set => Set(emperor, "mode", Enum.Parse(Field(typeof(Emperor), "mode").FieldType, value));
    }

    private Vector2 Centre => room.Rect.center;
    private float Hurt => ballHealth.DifficultyMultiplier * ballHealth.DamageTakenMultiplier;
    private SlidePath Path => Get<SlidePath>(emperor, "path");
    private static int Dots(SlidePath path) => Get<List<SpriteRenderer>>(path, "dots").Count(dot => dot.enabled);
    private List<RectInt> Patches => Get<List<RectInt>>(emperor, "patches");
    private List<Vector2Int> Cracking => Get<List<Vector2Int>>(emperor, "cracking");
    private MonoBehaviour[] Squad => Get<Array>(emperor, "squad")?.Cast<MonoBehaviour>().ToArray() ?? new MonoBehaviour[0];
    private int SquadOut => Squad.Count(penguin => penguin.gameObject.activeSelf);
    private int Trail => Get<SpriteRenderer[]>(emperor, "trail").Count(mark => mark != null && mark.enabled);
    private float FrostOnBall => ball.TryGetComponent(out BallFrost frost) ? frost.Amount : 0f;
    private bool Upright => Get<SpriteRenderer>(emperor, "sr").transform.localRotation == Quaternion.identity;
    private string Ground(Vector2Int c) => Get<Tilemap>(gen, "groundMap").GetSprite(new Vector3Int(c.x, c.y, 0))?.name ?? "nothing";
    private bool Wet(Vector2 at) => gen.Obstacles.Water.Contains(Vector2Int.FloorToInt(at));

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
        ScreenCapture.CaptureScreenshot($"Temp/PlaytestShots/Emperor_{name}.png");
        yield return null;
        yield return null;
    }

    private void Put(Vector2 at, Vector2 velocity = default)
    {
        ball.Body.position = at;
        ball.transform.position = at;
        ball.Body.velocity = velocity;
    }

    private void Move(Vector2 at)
    {
        body.position = at;
        emperor.transform.position = at;
    }

    /// <summary>He just stands there, so one thing at a time can be measured.</summary>
    private void Hold(string mode = "Waddle")
    {
        Mode = mode;
        Set(emperor, "timer", 999f);
        Set(emperor, "waddleSpeed", 0f);
        Path.HideDots();
    }

    /// <summary>He goes for the ball at once.</summary>
    private void Release()
    {
        Mode = "Waddle";
        Set(emperor, "timer", 0f);
    }

    // ------------------------------------------------------------------ the run

    private IEnumerator Run()
    {
        Check(gen.Course.id == "Glacier" && gen.BossArena != null && gen.BossArena.Kind == BossKind.Emperor, $"a Boss Test of him starts on the Glacier ({gen.Course.id})");
        Pools(Courses.Find("Glacier"), Courses.Default);
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step per frame, as fast as the editor can go

        yield return StartFight(3, BossKind.Emperor);
        if (emperor != null)
        {
            yield return SmallRink();
            yield return Slides(3, 9f);
            yield return SlideHits();
            yield return Guard();
            yield return CallsSquad();
            yield return RageBegins();
            yield return Slides(5, 12f);
            yield return Frost();
            yield return BreakUp();
            yield return OverWater();
            yield return Beaten("with the ice broken up");
        }

        yield return StartFight(3, BossKind.Emperor);
        if (emperor != null) yield return DeathInPhase2();
        yield return StartFight(3, BossKind.Emperor);
        if (emperor != null) yield return Enraged();
        yield return Pair(BossKind.Lighthouse);
        yield return Pair(BossKind.SnowBaron);
        Time.captureDeltaTime = 0f;
        File.AppendAllText(Log, $"DONE {failed} failed\n");
    }

    private void Pools(CourseDefinition glacier, CourseDefinition forest)
    {
        string Listed(CourseDefinition course) => string.Join("  ", course.bossHoles.Select(hole => $"{hole.hole}:{string.Join(",", hole.pool)}"));
        string three = "TeeRex,GopherQueen,Windsock", big = three + ",Lighthouse";
        Check(Listed(forest) == $"3:{three}  6:{big}  9:GolfCart  12:{big}  15:{big}  18:GolfCart  21:{big}  24:{big}  27:GolfCart", "the Forest's pools: " + Listed(forest));
        big = "Windsock,Lighthouse,SnowBaron,Emperor";
        Check(Listed(glacier) == $"3:SnowBaron,Emperor  6:{big}  9:Snowplow  12:{big}  15:{big}  18:Snowplow  21:{big}  24:{big}  27:Snowplow", "the Glacier's pools: " + Listed(glacier));
        Check(string.Join(",", glacier.bossHoles.Select(hole => $"{hole.health:0}/{hole.extraPar}/{hole.gold}")).StartsWith("900/16/8,1300/12/10,2340/12/12,2000/10/14,2300/10/16,3380/12/20,2800/10/22,1680/18/30"),
              "with the same health, par and gold as before");

        // The dealing itself, without building the holes.
        HashSet<BossKind> dealt = (HashSet<BossKind>)typeof(RunState).GetField("bossesDealt", Any).GetValue(null);
        int all = 0, third = 0, pairs = 0;
        HashSet<BossKind> firsts = new HashSet<BossKind>(), inPairs = new HashSet<BossKind>();
        const int seeds = 500;
        for (int seed = 1; seed <= seeds; seed++)
        {
            dealt.Clear();
            List<BossKind> met = new List<BossKind>();
            foreach (int hole in new[] { 3, 6, 9, 12, 15, 18, 21, 24 })
            {
                List<BossKind> kinds = new List<BossKind>();
                bool picked = (bool)typeof(CourseGenerator).GetMethod(hole == 24 ? "PickFinale" : "PickBoss", Any)
                    .Invoke(null, new object[] { glacier.BossFor(hole), unchecked(seed * 977 * 7919 + hole * 104729), kinds });
                if (!picked) Check(false, $"no boss on hole {hole}");
                kinds.ForEach(RunState.RecordBossDealt);
                if (hole < 18 && hole != 9) met.AddRange(kinds);
                if (hole == 24 && kinds.Distinct().Count() == 2) pairs++;
                if (hole == 24) inPairs.UnionWith(kinds);
            }

            firsts.Add(met[0]);
            if (met[0] == BossKind.SnowBaron || met[0] == BossKind.Emperor) third++;
            if (met.Distinct().Count() == 4) all++;
        }

        dealt.Clear();
        Check(third == seeds && firsts.Count == 2, $"hole 3 deals the Baron or him in {third} of {seeds} seeds, and both turn up");
        Check(all == seeds, $"holes 3, 6, 12 and 15 deal all four in {all} of {seeds} seeds");
        Check(pairs == seeds && inPairs.Count == 4, $"hole 24 has two different bosses in {pairs} of {seeds} seeds, and all four turn up");
    }

    private IEnumerator StartFight(int hole, params BossKind[] kinds)
    {
        emperor = null;
        List<BossKind> forced = (List<BossKind>)typeof(BossTest).GetField("bosses", Any).GetValue(null);
        forced.Clear();
        forced.AddRange(kinds);
        typeof(BossTest).GetProperty("FirstHole").SetValue(null, hole);
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(-50f, -50f));
        gen.Generate(hole);
        yield return Steps(5);
        room = gen.BossArena;
        ballHealth.SetMaximumHealth(100000f, true);
        BallFrost.Clear(ball);
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(room.Rect.xMin + 3f, Centre.y));
        yield return Until(() => room.State == BossRoom.BossState.Fighting, 6f, "the fight starts");
        emperor = room.Bosses.OfType<Emperor>().FirstOrDefault();
        Check(emperor != null, $"hole {hole}: the Emperor arrives");
        if (emperor == null) yield break;
        body = emperor.GetComponent<Rigidbody2D>();
        yield return Until(() => Mode != "Intro", 4f, "his intro ends");
    }

    // ------------------------------------------------------------------ the arena

    private RottenLog[] Blocks => FindObjectsOfType<RottenLog>().Where(block => room.Rect.Contains(Vector2Int.FloorToInt(block.transform.position))).ToArray();
    private IEnumerable<Vector2Int> Door => Enumerable.Range(room.Rect.yMin, room.Rect.height).Where(y => gen.Layout.IsFloor(room.Rect.xMin - 1, y)).Select(y => new Vector2Int(room.Rect.xMin, y));

    private IEnumerator SmallRink()
    {
        RectInt rect = room.Rect;
        int ice = 0;
        foreach (Vector2Int cell in rect.allPositionsWithin) ice += gen.Obstacles.Ice.Contains(cell) ? 1 : 0;
        Check(rect.size == new Vector2Int(20, 12) && ice == 240 && Mathf.Approximately(room.Contexts[0].Health, 1800f), $"the arena is {rect.size}, {ice} tiles of ice, and he has {room.Contexts[0].Health:0} HP");
        Vector2 spawn = body.position;
        RottenLog[] blocks = Blocks;
        float nearest = blocks.Select(block => (Vector2)block.transform.position)
            .SelectMany(at => Door.Select(LevelLayout.CellCenter).Append(LevelLayout.CellCenter(gen.Layout.CupCell)).Append(new Vector2(rect.xMax - 4.5f, Centre.y)).Select(spot => Vector2.Distance(at, spot)))
            .DefaultIfEmpty(0f).Min();
        Check(blocks.Length == 2 && nearest > 3f && rect.Contains(Vector2Int.FloorToInt(spawn)), $"{blocks.Length} ice blocks, {nearest:0.0} tiles or more from the door, the cup and where he appears");
        emperor.enabled = false;
        Move(Centre + new Vector2(8f, -4.5f));
        Put(Centre + new Vector2(-5f, 0f));
        yield return Steps(3);
        Check(ball.SurfaceDragMultiplier == CourseGenerator.IceDrag, $"the ball's drag there is x{ball.SurfaceDragMultiplier:0.00}");
        yield return Shot("0_arena");
        if (blocks.Length != 2) yield break;

        Vector2 block0 = blocks[0].transform.position;
        Vector2Int cell0 = Vector2Int.FloorToInt(block0);
        bool blocked = gen.Obstacles.Blocked.Contains(cell0);
        float furthest = float.MinValue;
        for (int hit = 0; hit < 2; hit++)
        {
            Put(block0 + Vector2.left * 2f, Vector2.right * 14f);
            for (int i = 0; i < 12; i++)
            {
                yield return new WaitForFixedUpdate();
                furthest = Mathf.Max(furthest, ball.Body.position.x - block0.x);
            }

            Check(blocks[0].GetComponent<Collider2D>().enabled == (hit == 0), $"after {hit + 1} hard hits a block {(hit == 0 ? "stands" : "is broken")}");
        }

        Check(furthest < -0.4f && blocked && !gen.Obstacles.Blocked.Contains(cell0), $"it stops the ball ({furthest:0.00}), until it's broken");
        emperor.enabled = true;
    }

    // ------------------------------------------------------------------ slides

    private static float Off(IReadOnlyList<Vector2> points, Vector2 at) =>
        Enumerable.Range(1, points.Count - 1).Min(i => Vector2.Distance(at, Geometry.ClosestOnSegment(at, points[i - 1], points[i])));

    /// <summary>He keeps to the dots whatever the ball does, bounces as often as he should off something solid, and is dizzy at the end.</summary>
    private IEnumerator Slides(int bounces, float speed)
    {
        Vector2[] from = { new Vector2(5f, 0f), new Vector2(-4.5f, -3.5f), new Vector2(6f, 3f), new Vector2(0f, -4f), new Vector2(-7f, 2f), new Vector2(2f, 0f) };
        Vector2[] to = { new Vector2(-5f, -3.5f), new Vector2(4f, 1f), new Vector2(-2f, -1f), new Vector2(-3f, 3.5f), new Vector2(3f, -4f), new Vector2(2f, 4f) };
        Collider2D[] solids = new Collider2D[4];
        float worst = 0f, dotsOff = 0f, fastest = 0f, warned = 9f, dizzyLeast = 9f, dizzyMost = 0f, into = 0f;
        int right = 0, touching = 0, ended = 0, clean = 0, starred = 0;
        string counts = "";
        Set(emperor, "crackTimer", 999f);
        for (int i = 0; i < from.Length; i++)
        {
            Hold();
            Move(Centre + from[i]);
            Put(Centre + to[i]);
            yield return Steps(3);
            Release();
            yield return Until(() => Mode == "Windup", 2f, "he winds up");
            float start = Time.time;
            List<Vector2> points = new List<Vector2>(Path.Points);
            List<SpriteRenderer> dots = Get<List<SpriteRenderer>>(Path, "dots").Where(dot => dot.enabled).ToList();
            float length = Enumerable.Range(1, points.Count - 1).Sum(leg => Vector2.Distance(points[leg - 1], points[leg]));
            if (Mathf.Abs(dots.Count - length * 2f) > 1.5f) Check(false, $"{dots.Count} dots along {length:0.0} tiles");
            dotsOff = Mathf.Max(dotsOff, dots.Max(dot => Off(points, dot.transform.position)));
            if (Vector2.Angle(points[1] - points[0], to[i] - from[i]) > 1f) Check(false, "he doesn't aim at the ball");
            if (i == 0) yield return Shot($"{emperor.Phase}_windup");
            Put(new Vector2(-50f, -50f)); // the ball is gone: he has to do what the dots said all the same
            yield return Until(() => Mode == "Slide", 3f, "he slides");
            warned = Mathf.Min(warned, Time.time - start);
            counts += $" {points.Count - 2}";
            if (points.Count - 2 == bounces) right++;
            if (points.Skip(1).Take(bounces).All(at => Physics2D.OverlapCircle(at, Radius + 0.15f, Geometry.WallFilter, solids) > 0)) touching++;
            Vector2 was = body.position;
            float end = Time.time + 12f;
            for (int step = 0; Mode == "Slide" && Time.time < end; step++)
            {
                yield return new WaitForFixedUpdate();
                worst = Mathf.Max(worst, Off(points, body.position));
                fastest = Mathf.Max(fastest, Vector2.Distance(was, body.position) / Time.fixedDeltaTime);
                if (Physics2D.OverlapCircle(body.position, Radius - 0.05f, Geometry.WallFilter, solids) > 0) into += Time.fixedDeltaTime;
                if (i == 0 && step == 25) yield return Shot($"{emperor.Phase}_slide");
                was = body.position; // a screenshot takes a few steps
            }

            start = Time.time;
            if (Mode == "Dizzy" && Vector2.Distance(body.position, points[points.Count - 1]) < 0.05f) ended++;
            yield return Steps(5);
            if (Upright && Dots(Path) == 0) clean++;
            if (Get<SpriteRenderer>(emperor, "openingStars").enabled) starred++;
            if (i == 0) yield return Shot($"{emperor.Phase}_dizzy");
            yield return Until(() => Mode != "Dizzy", 3f, "he recovers");
            dizzyLeast = Mathf.Min(dizzyLeast, Time.time - start);
            dizzyMost = Mathf.Max(dizzyMost, Time.time - start);
        }

        int n = from.Length;
        Check(worst < 0.05f && dotsOff < 0.01f, $"phase {emperor.Phase}: over {n} slides he's {worst:0.000} tiles off the path at most, and the dots {dotsOff:0.000}");
        Check(right == n && touching == n && into == 0f, $"bounces:{counts} (wanted {bounces}), each off something solid in {touching} of {n}, and {into:0.00} s inside anything");
        Check(Mathf.Abs(fastest - speed) < 0.3f && warned > 0.45f, $"at {fastest:0.0} u/s, after {warned:0.00} s of warning or more");
        Check(ended == n && clean == n && starred == n && dizzyLeast > 1.12f && dizzyMost < 1.3f,
              $"{ended} of {n} end dizzy where the dots did, upright without dots ({clean}), with stars ({starred}), for {dizzyLeast:0.00}-{dizzyMost:0.00} s");
    }

    /// <summary>What the ball loses in one step.</summary>
    private float Loss(ref float before)
    {
        float loss = (before - ballHealth.CurrentHealth) / Hurt;
        before = ballHealth.CurrentHealth;
        return loss;
    }

    private IEnumerator SlideHits()
    {
        // A still ball, and one coming at him at full speed.
        foreach (float speed in new[] { 0f, 14f })
        {
            Hold();
            Move(Centre + new Vector2(6f, 0f));
            Put(Centre + new Vector2(-4f, 0f));
            yield return Steps(60);
            Release();
            yield return Until(() => Mode == "Slide", 4f, "he slides at the ball");
            Vector2 heading = Path.Heading;
            if (speed > 0f) Put(body.position + heading * 4f, -heading * speed);
            ballHealth.IsInvincible = false;
            float full = ballHealth.CurrentHealth, sideways = 0f;
            List<float> hits = new List<float>();
            while (Mode == "Slide" && Path.Heading == heading)
            {
                yield return new WaitForFixedUpdate();
                float loss = Loss(ref full);
                if (loss > 0.05f)
                {
                    hits.Add(loss);
                    sideways = Mathf.Abs(Vector2.Dot(ball.Body.velocity, Vector2.Perpendicular(heading)));
                }
            }

            Check(hits.Count == 1 && Mathf.Abs(hits[0] - 14f) < 0.1f && sideways > 4f,
                  $"a ball at {speed:0} u/s on his first leg is hit {hits.Count} time for {hits.FirstOrDefault():0.0}, and shoved aside at {sideways:0.0} u/s");
            Put(new Vector2(-50f, -50f));
            yield return Until(() => Mode == "Dizzy", 12f, "the slide ends");
        }

        Hold();
        Move(Centre);
        yield return Steps(60);
        ballHealth.IsInvincible = false;
        float before = ballHealth.CurrentHealth;
        Put(Centre + new Vector2(-1.5f, 0f), Vector2.right * 2f);
        yield return Steps(40);
        float bump = Loss(ref before);
        Check(Mathf.Abs(bump - 8f) < 0.1f, $"a slow ball that rolls up to him is bumped for {bump:0.0}");
        yield return Steps(60);
        ballHealth.IsInvincible = false;
        yield return Shoot(Vector2.right);
        bump = Loss(ref before);
        Check(bump == 0f && lost > 0f, $"a full shot goes through him unhurt ({bump:0.0}) and deals {lost:0}");

        // Chilled in mid-slide he only slows down.
        Move(Centre + new Vector2(6f, 0f));
        Put(Centre + new Vector2(-4f, 2f));
        Release();
        yield return Until(() => Mode == "Slide", 4f, "he slides");
        Put(new Vector2(-50f, -50f));
        EnemyStatus.Of(emperor).Freeze(0.6f);
        yield return Steps(2);
        Vector2 was = body.position;
        yield return Steps(10);
        float slowed = Vector2.Distance(was, body.position) / (10 * Time.fixedDeltaTime);
        yield return Until(() => Mode == "Dizzy", 14f, "a chilled slide ends");
        yield return Steps(3);
        Check(slowed > 2.5f && slowed < 6f && Upright && Dots(Path) == 0, $"a freeze slows his slide to {slowed:0.0} u/s, and it still ends dizzy, upright, without dots");
    }

    /// <summary>A shot along a line through his middle.</summary>
    private IEnumerator Shoot(Vector2 way, float distance = 3.5f)
    {
        BallFrost.Clear(ball);
        Put(body.position - way * distance, way * 14f);
        float before = emperor.Health.CurrentHealth;
        impactSpeed = 14f;
        for (int i = 0; i < 25; i++)
        {
            yield return new WaitForFixedUpdate();
            if (emperor.Health.CurrentHealth == before) impactSpeed = ball.Body.velocity.magnitude;
        }

        lost = before - emperor.Health.CurrentHealth;
    }

    private IEnumerator Guard()
    {
        float[] perSpeed = { float.MaxValue, float.MaxValue };
        for (int i = 0; i < 6; i++) // the lowest of three each: a crit can't hit three times running, all but surely
        {
            emperor.Health.AddHealth(99999f);
            Hold(i % 2 == 0 ? "Waddle" : "Dizzy");
            Move(Centre);
            yield return Steps(20);
            yield return Shoot(Vector2.right);
            perSpeed[i % 2] = Mathf.Min(perSpeed[i % 2], lost / impactSpeed);
        }

        Check(perSpeed[0] > 1f && Mathf.Abs(perSpeed[1] / perSpeed[0] - 2f) < 0.12f, $"a full shot deals {perSpeed[0] * 14f:0} HP through his guard, {perSpeed[1] * 14f:0} while he's dizzy (x{perSpeed[1] / perSpeed[0]:0.00})");
        Hold();
        emperor.Health.AddHealth(99999f);
        yield return Steps(20);
        float before = emperor.Health.CurrentHealth;
        AbilityUtil.Damage(emperor.Health, 50f);
        Check(Mathf.Abs(before - emperor.Health.CurrentHealth - 50f) < 0.1f, $"a blessing's 50 through his guard deals {before - emperor.Health.CurrentHealth:0}");
    }

    // ------------------------------------------------------------------ phase 2

    private void DamageTo(float share) => AbilityUtil.Damage(emperor.Health, emperor.Health.CurrentHealth - emperor.Health.MaximumHealth * share);

    private IEnumerator CallsSquad()
    {
        Hold();
        Move(Centre + new Vector2(6f, 4f));
        Vector2 spot = Centre + new Vector2(-5f, 0.5f); // clear of the blocks both ways
        Put(spot);
        DamageTo(0.68f);
        yield return Steps(80);
        Check(emperor.Phase == 1 && Squad.Length == 0, "still in phase 1 at 68% HP");
        DamageTo(0.66f);
        yield return Until(() => emperor.Phase == 2, 3f, "phase 2 below 2/3 HP");
        emperor.Health.AddHealth(99999f);

        int threes = 0, through = 0, gone = 0, early = 0, eights = 0, others = 0, hurtCalls = 0;
        float shortest = 9f, spread = 0f;
        const int calls = 4;
        for (int call = 0; call < calls; call++)
        {
            Move(Centre + new Vector2(6f, 4f));
            Put(spot);
            if (call > 0)
            {
                Mode = "Dizzy";
                Set(emperor, "timer", 0f);
            }

            yield return Until(() => Mode == "Call", 2f, "he calls after his opening");
            float start = Time.time;
            yield return null;
            SlidePath[] paths = Squad.Select(penguin => Get<SlidePath>(penguin, "path")).ToArray();
            if (SquadOut == 3 && paths.All(path => Dots(path) > 5) && Squad.All(penguin => !penguin.GetComponent<SpriteRenderer>().enabled)) threes++;
            if (Off(paths[0].Points, spot) < 0.05f) through++;
            // Square to the lane, as a block can end it before it gets as far as the ball.
            spread = Mathf.Max(spread, paths.Skip(1).Max(path => Mathf.Abs(Mathf.Abs(Vector2.Dot(spot - path.Points[0], Vector2.Perpendicular(path.Heading))) - 1.5f)));
            if (call == 0) yield return Shot("2_call");
            yield return Until(() => Squad.Any(penguin => penguin.GetComponent<SpriteRenderer>().enabled), 3f, "they come");
            shortest = Mathf.Min(shortest, Time.time - start);
            if (call == 0)
            {
                Check(Squad.All(penguin => penguin.GetComponentInChildren<HealthController>() == null && penguin.GetComponentInChildren<Collider2D>() == null && !penguin.CompareTag("Enemy")),
                      "they're hazards: no health, no collider, not tagged as enemies");
            }

            ballHealth.IsInvincible = false;
            float full = ballHealth.CurrentHealth;
            bool hurt = false;
            int step = 0;
            for (float end = Time.time + 5f; SquadOut > 0 && Time.time < end; step++)
            {
                if (!hurt) Put(spot);
                yield return new WaitForFixedUpdate();
                float loss = Loss(ref full);
                if (Mathf.Abs(loss - 8f) < 0.1f) eights++;
                else if (loss > 0.05f) others++;
                hurt |= loss > 0.05f;
                if (!hurt && Mode == "Windup") early++;
                if (call == 0 && step == 12) yield return Shot("2_squad");
                if (Mode == "Slide") Hold(); // only the squad here
            }

            hurtCalls += hurt ? 1 : 0;
            if (SquadOut == 0 && paths.All(path => Dots(path) == 0)) gone++;
        }

        Check(threes == calls && through == calls && spread < 0.05f, $"{threes} of {calls} calls line up three, dots first, the leader through the ball ({through}) and the others 1.5 tiles to the sides");
        Check(shortest > 0.75f * EnemyDifficulty.Telegraph && shortest < 1.2f, $"{shortest:0.00} s of warning");
        Check(hurtCalls == calls && eights >= calls && others == 0, $"a still ball is hit {eights} times for 8, and {others} for anything else, in {hurtCalls} of {calls} calls");
        Check(gone == calls && early == 0, $"they're gone after crossing in {gone} of {calls}, and he never winds up before they reach the ball ({early})");

        // A fast shot at the leader.
        Hold();
        yield return Steps(60);
        int bowled = 0;
        float cost = 0f;
        for (int call = 0; call < 2; call++)
        {
            Move(Centre + new Vector2(6f, 4f));
            Put(spot);
            Mode = "Dizzy";
            Set(emperor, "timer", 0f);
            yield return Until(() => SquadOut == 3 && Squad[0].GetComponent<SpriteRenderer>().enabled, 4f, "they come again");
            Hold();
            ballHealth.IsInvincible = false;
            float full = ballHealth.CurrentHealth;
            Vector2 way = Squad[0].transform.right;
            Put(Squad[0].GetComponent<Rigidbody2D>().position + way * 3f, -way * 9f);
            yield return Steps(14);
            cost += Loss(ref full);
            if (!Squad[0].gameObject.activeSelf && Squad[1].gameObject.activeSelf) bowled++;
            if (call == 0) yield return Shot("2_bowled");
            Put(new Vector2(-50f, -50f));
            yield return Until(() => SquadOut == 0, 4f, "the rest cross");
        }

        Check(bowled == 2 && cost == 0f, $"a shot at 9 u/s bowls the leader over in {bowled} of 2, for {cost:0.0} HP");

        // By the boards all three still have room, and the leader still finds the ball.
        Vector2 wall = new Vector2(Centre.x - 5f, room.Rect.yMax - 0.3f);
        Put(wall);
        Mode = "Dizzy";
        Set(emperor, "timer", 0f);
        yield return Until(() => Mode == "Call", 2f, "he calls");
        SlidePath[] lanes = Squad.Select(penguin => Get<SlidePath>(penguin, "path")).ToArray();
        Check(lanes.All(path => path.Points.All(at => at.y < room.Rect.yMax && at.y > room.Rect.yMin)) && Off(lanes[0].Points, wall) < 0.25f
              && Vector2.Distance(lanes[1].Points[0], lanes[2].Points[0]) > 1.4f, "with the ball by the boards, all three lanes are inside and apart");
    }

    // ------------------------------------------------------------------ phase 3

    private IEnumerator RageBegins()
    {
        yield return Until(() => SquadOut == 0, 6f, "the squad is gone");
        Hold();
        Move(Centre + new Vector2(5f, 0f));
        Put(Centre + new Vector2(-6f, 3f));
        DamageTo(0.35f);
        yield return Steps(80);
        Check(emperor.Phase == 2, "still in phase 2 at 35% HP");
        Release();
        yield return Until(() => Mode == "Slide", 4f, "he slides");
        yield return Steps(10);
        DamageTo(0.32f); // in the middle of it
        yield return Steps(4);
        Check(emperor.Transitioning && Upright && Dots(Path) == 0, "a phase change in mid-slide leaves him upright, without dots");
        yield return Until(() => emperor.Phase == 3, 3f, "phase 3 below 1/3 HP");
        emperor.Health.AddHealth(99999f);

        // Straight from one slide into the next, on the spot, and never a squad.
        Set(emperor, "waddleSpeed", 1.3f);
        Set(emperor, "crackTimer", 999f);
        yield return Until(() => Mode == "Dizzy", 12f, "he slides");
        yield return Until(() => Mode != "Dizzy", 3f, "he recovers");
        float start = Time.time;
        Vector2 stood = body.position;
        yield return Until(() => Mode == "Slide", 3f, "he slides again");
        Check(Time.time - start < 0.8f && Vector2.Distance(stood, body.position) < 0.3f && SquadOut == 0, $"he slides again {Time.time - start:0.00} s after recovering, without waddling or a squad");
    }

    private IEnumerator Frost()
    {
        Hold();
        Move(Centre + new Vector2(6f, 0f));
        Put(Centre + new Vector2(-4f, -2f));
        yield return Steps(170); // the last trail
        Check(Trail == 0, "a trail is gone after 3 s");
        Release();
        yield return Until(() => Mode == "Slide", 4f, "he slides");
        Put(new Vector2(-50f, -50f));
        yield return Until(() => Mode == "Dizzy", 14f, "the slide ends");
        int marks = Trail;
        Hold("Dizzy");
        float[] ends = Get<float[]>(emperor, "trailEnds");
        SpriteRenderer newest = Get<SpriteRenderer[]>(emperor, "trail").Select((mark, i) => (mark, end: ends[i]))
            .Where(m => m.mark != null && m.mark.enabled && Vector2.Distance(m.mark.transform.position, body.position) > 1.5f) // not under him
            .OrderByDescending(m => m.end).First().mark;
        BallFrost.Clear(ball);
        ballHealth.IsInvincible = false;
        float before = ballHealth.CurrentHealth, full = FrostOnBall, start = Time.time;
        List<float> gains = new List<float>(), times = new List<float>();
        Vector2 at = newest.transform.position;
        Put(at);
        yield return Shot("3_trail");
        for (float end = start + 3.6f; Time.time < end;)
        {
            Put(at);
            yield return new WaitForFixedUpdate();
            if (FrostOnBall > full + 0.5f)
            {
                gains.Add(FrostOnBall - full);
                times.Add(Time.time);
            }

            full = FrostOnBall;
        }

        times = times.Skip(1).ToList(); // the screenshot held up the first reading
        float gap = times.Skip(1).Select((t, i) => t - times[i]).DefaultIfEmpty(0f).Min();
        Check(marks > 15 && marks <= 40, $"{marks} marks lie behind him at the end of a slide");
        Check(gains.Count >= 2 && gains.All(gain => Mathf.Abs(gain - 20f) < 1f) && gap > 0.47f, $"a ball on one gains {string.Join(", ", gains.Select(gain => gain.ToString("0")))} frost, {gap:0.00} s apart at least");
        Check(ballHealth.CurrentHealth == before && ball.SurfaceDragMultiplier == CourseGenerator.IceDrag, "and no damage, and no other drag than the ice's");
        Check(Trail == 0 && times.Count > 0 && times[times.Count - 1] < start + 3.05f, "until it's gone");
        BallFrost.Clear(ball);
    }

    private static int Gap(RectInt a, RectInt b) => Mathf.Max(Mathf.Max(b.xMin - a.xMax, a.xMin - b.xMax), Mathf.Max(b.yMin - a.yMax, a.yMin - b.yMax));
    private static int Gap(RectInt a, Vector2Int cell) => Gap(a, new RectInt(cell, Vector2Int.one));

    /// <summary>What's wrong with where these patches are ("" if nothing).</summary>
    private string Wrong(List<RectInt> patches)
    {
        RectInt rect = room.Rect;
        ArenaMap map = room.Contexts[0].Map;
        List<Vector2Int> solid = map.Blocks.Concat(map.Pillars).Select(cell => rect.min + cell).ToList();
        string wrong = patches.Count > 6 ? "too many " : "";
        foreach (RectInt patch in patches)
        {
            if (patch.size != new Vector2Int(2, 2)) wrong += "size ";
            if (patch.xMin < rect.xMin + 1 || patch.xMax > rect.xMax - 1 || patch.yMin < rect.yMin + 1 || patch.yMax > rect.yMax - 1) wrong += "boards ";
            if (Gap(patch, gen.Layout.CupCell) < 2) wrong += "cup ";
            if (Door.Any(cell => Gap(patch, cell) < 2)) wrong += "door ";
            if (solid.Any(cell => Gap(patch, cell) < 2)) wrong += "solid ";
            if (map.Anchors.Any(anchor => Gap(patch, new RectInt(rect.min + Vector2Int.RoundToInt(anchor) - Vector2Int.one, new Vector2Int(2, 2))) < 2)) wrong += "partner ";
            if (patches.Any(other => !other.Equals(patch) && Gap(patch, other) < 2)) wrong += "each other ";
        }

        // From the cup to every dry tile.
        HashSet<Vector2Int> dry = new HashSet<Vector2Int>();
        foreach (Vector2Int cell in rect.allPositionsWithin) if (!solid.Contains(cell) && !patches.Any(patch => patch.Contains(cell))) dry.Add(cell);
        int all = dry.Count, reached = 0;
        Queue<Vector2Int> open = new Queue<Vector2Int>();
        if (dry.Remove(gen.Layout.CupCell)) open.Enqueue(gen.Layout.CupCell);
        while (open.Count > 0)
        {
            Vector2Int cell = open.Dequeue();
            reached++;
            foreach (Vector2Int side in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left }) if (dry.Remove(cell + side)) open.Enqueue(cell + side);
        }

        return reached == all ? wrong : wrong + $"cut off: {all - reached} ";
    }

    /// <summary>The picker alone, over and over from nothing, with the ball anywhere.</summary>
    private void PickManyPatches()
    {
        MethodInfo pick = typeof(Emperor).GetMethod("TryPickPatch", Any);
        List<RectInt> real = new List<RectInt>(Patches);
        Vector2 at = ball.Body.position;
        string wrong = "";
        int near = 0, sum = 0;
        const int runs = 200;
        for (int run = 0; run < runs; run++)
        {
            Patches.Clear();
            for (int i = 0; i < 6; i++)
            {
                Put(new Vector2(UnityEngine.Random.Range(room.Rect.xMin + 0.3f, room.Rect.xMax - 0.3f), UnityEngine.Random.Range(room.Rect.yMin + 0.3f, room.Rect.yMax - 0.3f)));
                object[] args = { null };
                if (!(bool)pick.Invoke(emperor, args)) continue;
                RectInt patch = (RectInt)args[0];
                Patches.Add(patch);
                sum++;
                foreach (Vector2 spot in new[] { ball.Body.position, ball.RespawnPosition }) if (Gap(patch, Vector2Int.FloorToInt(spot)) < 1) near++;
            }

            wrong += Wrong(Patches);
        }

        Check(wrong == "" && near == 0 && sum > runs * 4, $"the picker, {runs} times from nothing: {(float)sum / runs:0.0} patches on average, {near} by the ball, rules broken: {(wrong == "" ? "none" : wrong)}");
        Patches.Clear();
        Patches.AddRange(real);
        Put(at);
    }

    private IEnumerator BreakUp()
    {
        Hold();
        Put(Centre + new Vector2(-6f, 0f));
        yield return Steps(5);
        PickManyPatches();
        Set(emperor, "crackTimer", 0f);
        yield return Until(() => Cracking.Count == 4, 1f, "a patch cracks");
        float start = Time.time;
        List<Vector2Int> cells = new List<Vector2Int>(Cracking);
        string stages = "";
        while (Cracking.Count > 0 && Time.time < start + 4f)
        {
            string shown = string.Join("/", cells.Select(Ground).Distinct());
            if (!stages.EndsWith(shown + " ")) stages += shown + " ";
            if (shown == "ThinIce3" && Time.time - start < 1.4f) yield return Shot("3_cracks");
            yield return new WaitForFixedUpdate();
        }

        float took = Time.time - start;
        yield return Steps(2);
        Check(stages == "ThinIce1 ThinIce2 ThinIce3 " && Mathf.Abs(took - 2f) < 0.1f && cells.All(cell => gen.Obstacles.Water.Contains(cell) && !gen.Obstacles.ThinIce.Contains(cell) && !Ground(cell).StartsWith("ThinIce")),
              $"a patch shows {stages}and is {Ground(cells[0])} after {took:0.00} s");
        yield return Until(() => Cracking.Count == 4, 6f, "the next patch");
        Check(Mathf.Abs(Time.time - start - 5f) < 0.2f, $"the next one starts {Time.time - start:0.0} s after the first");

        Move(new Vector2(-50f, 50f)); // out of the ball's way (the cracking goes on)

        // The worst case for a respawn: at rest on a patch as it opens, with the last shot taken from there too.
        RectInt patch = Patches[Patches.Count - 1];
        Vector2 inward = patch.center.x > Centre.x ? Vector2.left : Vector2.right;
        Put(patch.center + inward * 1.5f);
        yield return Steps(3);
        Put(patch.center);
        yield return Steps(2);
        ball.Shoot(Vector2.up, 0.02f);
        splashes = 0;
        yield return Until(() => splashes > 0, 4f, "it falls in");
        yield return Until(() => !ball.IsFrozen, 3f, "it comes back");
        yield return CameBack("a ball resting on a patch as it opens");

        Set(emperor, "crackEvery", 0.1f);
        Set(emperor, "crackTimer", 0.1f);
        int quiet = 0;
        yield return Until(() => (quiet = Cracking.Count == 0 ? quiet + 1 : 0) > 60, 30f, "the rest opens"); // six, or no room for more
        Set(emperor, "crackTimer", 999f);
        int wet = 0;
        foreach (Vector2Int cell in room.Rect.allPositionsWithin) wet += gen.Obstacles.Water.Contains(cell) ? 1 : 0;
        string wrong = Wrong(Patches);
        Check(Patches.Count >= 4 && wet == Patches.Count * 4 && wrong == "", $"{Patches.Count} patches in the end, {wet} tiles of water, rules broken: {(wrong == "" ? "none" : wrong)}");
        yield return Shot("3_water");

        // Shot into one.
        patch = Patches[0];
        inward = patch.center.x > Centre.x ? Vector2.left : Vector2.right;
        Vector2 from = patch.center + inward * 1.8f;
        Put(from);
        yield return Steps(3);
        int strokes = ball.Strokes;
        splashes = 0;
        ball.Shoot(-inward, 0.5f);
        yield return Until(() => splashes > 0, 3f, "a shot goes in");
        yield return Until(() => !ball.IsFrozen, 3f, "and comes back");
        Check(ball.Strokes == strokes + 2 && Vector2.Distance(ball.Body.position, from) < 0.1f, $"a shot into the water costs {ball.Strokes - strokes} strokes, and the ball is back where it was hit from");
        yield return CameBack("a ball shot into the water");
    }

    private IEnumerator CameBack(string which)
    {
        Vector2 at = ball.Body.position;
        bool dry = !Wet(at) && room.Rect.Contains(Vector2Int.FloorToInt(at));
        yield return Steps(100);
        Check(dry && splashes == 1 && !ball.IsFrozen && room.State == BossRoom.BossState.Fighting, $"{which} is put back on dry ground in the arena, once ({splashes} splash), and the fight goes on");
    }

    private IEnumerator OverWater()
    {
        float health = emperor.Health.CurrentHealth;
        int crossed = 0, sat = 0, slides = 0;
        foreach (RectInt patch in Patches.Take(4).ToArray())
        {
            Hold();
            Vector2 inward = patch.center.x > Centre.x ? Vector2.left : Vector2.right;
            Move(patch.center + inward * 1.8f);
            Put(patch.center - inward * 1.6f);
            yield return Steps(2);
            Release();
            yield return Until(() => Mode == "Slide", 4f, "he slides at a ball beyond the water");
            Put(new Vector2(-50f, -50f));
            bool over = false;
            for (float end = Time.time + 12f; Mode == "Slide" && Time.time < end;)
            {
                over |= Wet(body.position);
                yield return new WaitForFixedUpdate();
            }

            slides++;
            crossed += over ? 1 : 0;
            sat += Wet(body.position) ? 1 : 0;
        }

        Check(slides > 0 && crossed == slides && emperor.Health.CurrentHealth == health && !emperor.IsDying, $"he slides over open water {crossed} of {slides} times, unhurt");
        Check(sat == 0, $"and never sits dizzy in it ({sat})");
    }

    // ------------------------------------------------------------------ the end

    private IEnumerator Beaten(string how)
    {
        List<Vector2Int> cracks = new List<Vector2Int>(Cracking);
        List<RectInt> open = Patches.Where(patch => !cracks.Contains(patch.min)).ToList();
        if (!room.Rect.Contains(Vector2Int.FloorToInt(ball.Body.position))) Put(new Vector2(room.Rect.xMin + 1.5f, (float)Door.Average(cell => cell.y) + 0.5f)); // always dry
        yield return Steps(2);
        int beaten = RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind));
        AbilityUtil.Damage(emperor.Health, 999999f);
        yield return Steps(3);
        Check(emperor.IsDying && SquadOut == 0 && Trail == 0 && Dots(Path) == 0 && Squad.All(penguin => Dots(Get<SlidePath>(penguin, "path")) == 0) && Upright,
              $"beaten {how}: {SquadOut} penguins, {Trail} marks and {Dots(Path)} dots of his left");
        Check(!gen.Obstacles.ThinIce.Any(room.Rect.Contains) && cracks.All(cell => !Ground(cell).StartsWith("ThinIce") && !Wet(cell)), $"the {cracks.Count} tiles that were cracking hold");
        ballHealth.IsInvincible = false;
        float before = ballHealth.CurrentHealth;
        yield return Steps(15);
        yield return Shot("4_death");
        yield return Until(() => room.State == BossRoom.BossState.Defeated, 5f, "the arena is won");
        yield return Steps(150);
        Check(ballHealth.CurrentHealth >= before && !cracks.Any(cell => Wet(cell)), "nothing hurts the ball afterwards, and nothing more opens");
        Check(gen.CurrentCup != null && gen.CurrentCup.gameObject.activeSelf && Wrong(open) == "", $"the cup is up, and can be reached from everywhere ({open.Count} patches open)");
        Check(RunState.BossesBeaten.Contains(BossKind.Emperor) && RunState.BossesBeaten.Count(kind => !BossCatalog.IsCourseBoss(kind)) == beaten + 1, "he counts as an enemy boss");
        SpriteRenderer look = Get<SpriteRenderer>(emperor, "sr");
        Check(!emperor.GetComponent<Collider2D>().enabled && look.sprite?.name == "Emperor_Corpse0" && look.enabled != Wet(body.position), "what's left of him stays, flat, unless he sank");
        GameObject chest = GameObject.Find("Chest");
        Check(chest == null || !Wet(chest.transform.position), "the chest isn't in the water");
        yield return Shot("4_beaten");
    }

    private IEnumerator DeathInPhase2()
    {
        Put(Centre + new Vector2(-5f, 0.5f));
        DamageTo(0.6f);
        yield return Until(() => SquadOut == 3 && Squad.All(penguin => penguin.GetComponent<SpriteRenderer>().enabled), 6f, "a squad on its way");
        yield return Beaten("with his squad on the ice");
    }

    private IEnumerator Enraged()
    {
        Check(emperor.Phase == 1 && emperor.Enrage(), "enraged from phase 1");
        yield return Until(() => emperor.Phase == 3, 3f, "phase 3");
        Check(emperor.Health.RemainingHealthPercentage == 1f && SquadOut == 0, "he goes straight to phase 3, unhurt and without a squad");
        Put(Centre + new Vector2(-5f, 0f));
        yield return Until(() => Cracking.Count > 0 && Trail > 3, 20f, "he slides while the ice cracks");
        yield return Shot("5_enraged");
        yield return Beaten("in mid-slide, with a patch cracking");
    }

    // ------------------------------------------------------------------ two at once

    private IEnumerator Pair(BossKind partner)
    {
        yield return StartFight(24, BossKind.Emperor, partner);
        if (emperor == null) yield break;
        BossBase other = room.Bosses.FirstOrDefault(boss => boss != emperor);
        Check(room.Finale && other != null && room.Contexts[1].Kind == partner && room.Rect.size == new Vector2Int(24, 14), $"hole 24: with {other?.DisplayName}");
        if (other == null) yield break;
        PickManyPatches();
        Put(Centre + new Vector2(-8f, -3f));
        yield return Watch(14f, "beside " + other.DisplayName + " in phase 1", 1);
        DamageTo(0.6f);
        yield return Watch(16f, "in phase 2", 1);
        yield return Shot("6_" + partner);

        if (partner == BossKind.Lighthouse)
        {
            yield return Fell(other); // the partner first
        }
        else
        {
            DamageTo(0.3f); // both go on, and the Baron throws drifts about
        }

        yield return Until(() => emperor.Phase == 3, 9f, "phase 3");
        Set(emperor, "crackEvery", 2.5f);
        yield return Watch(24f, "in phase 3", 2);
        string wrong = Wrong(Patches);
        Check(Patches.Count >= 4 && wrong == "", $"{Patches.Count} patches on plain snow, rules broken: {(wrong == "" ? "none" : wrong)}");
        yield return Shot($"6_{partner}_rage");
        yield return Fell(emperor);
        if (partner != BossKind.Lighthouse)
        {
            yield return Until(() => other.Phase == 3, 9f, "the partner enrages");
            yield return Fell(other);
        }

        yield return Until(() => room.State == BossRoom.BossState.Defeated, 6f, "both are beaten");
        Check(gen.CurrentCup != null && gen.CurrentCup.gameObject.activeSelf, "the cup is up");
    }

    /// <summary>Over and over: there are moments it can't be hurt.</summary>
    private IEnumerator Fell(BossBase boss) => Until(() => { AbilityUtil.Damage(boss.Health, 999999f); return boss.Health.IsDead; }, 15f, boss.DisplayName + " falls");

    /// <summary>He keeps sliding, inside the arena and out of solid things, and no drift lands on broken ice.</summary>
    private IEnumerator Watch(float seconds, string where, int least)
    {
        Collider2D[] solids = new Collider2D[4];
        float outside = 0f, into = 0f;
        int slides = 0, afloat = 0;
        string was = "";
        RectInt rect = room.Rect;
        for (float end = Time.time + seconds; Time.time < end;)
        {
            emperor.Health.AddHealth(99999f);
            if (Mode == "Dizzy" && was == "Slide") slides++;
            was = Mode;
            Vector2 at = body.position;
            outside = Mathf.Max(outside, Mathf.Max(rect.xMin + Radius - at.x, at.x - rect.xMax + Radius), Mathf.Max(rect.yMin + Radius - at.y, at.y - rect.yMax + Radius));
            if (Physics2D.OverlapCircle(at, Radius - 0.05f, Geometry.WallFilter, solids) > 0) into += Time.fixedDeltaTime;
            afloat += gen.Obstacles.Sand.Count(cell => rect.Contains(cell) && (gen.Obstacles.Water.Contains(cell) || gen.Obstacles.ThinIce.Contains(cell)));
            yield return new WaitForFixedUpdate();
        }

        Check(slides >= least && outside < DoorDepth && into == 0f && afloat == 0,
              $"{where}: {slides} slides in {seconds:0} s, {outside:0.00} over the edge, {into:0.00} s in something solid, {afloat} drifts on broken ice");
    }
}
