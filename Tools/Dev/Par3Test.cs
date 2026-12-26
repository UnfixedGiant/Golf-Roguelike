using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev to run, start a Forest run that saves nothing, then
/// AddComponent and Begin()): builds the par 3 holes for Seeds seeds, checks each one, and plays its ace with the real
/// ball, which must drop in one. Also counts how many slightly-off shots still do, and checks that the ball, cup and
/// physics settings AceFinder copies haven't changed. Results go to Temp/Par3Test.txt, one PASS or FAIL line each.
/// </summary>
public class Par3Test : MonoBehaviour
{
    public int Seeds = 15;
    /// <summary>How many of the seeds also get the slightly-off shots.</summary>
    public int OffSeeds = 6;
    public string OutFile = "Temp/Par3Test.txt";
    public bool Done;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private readonly StringBuilder log = new StringBuilder();
    private CourseGenerator gen;
    private Ball ball;
    private bool sunk;

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
        File.WriteAllText(OutFile, log.ToString());
    }

    private static float Value(object of, string field) => (float)of.GetType().GetField(field, Hidden).GetValue(of);

    /// <summary>Build a hole with the ball off the map, so it can't lock a room. Returns the milliseconds it took.</summary>
    private double Build(int seed, int hole)
    {
        ball.SetFrozen(false);
        ball.Teleport(new Vector2(-50f, -50f));
        FieldInfo dealt = typeof(RunState).GetField("bossesDealt", Hidden);
        dealt.FieldType.GetMethod("Clear").Invoke(dealt.GetValue(null), null);
        typeof(CourseGenerator).GetField("runSeed", Hidden).SetValue(gen, seed);
        System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
        gen.Generate(hole);
        return watch.Elapsed.TotalMilliseconds;
    }

    private static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    /// <summary>One shot from the tee; sets <see cref="sunk"/>.</summary>
    private IEnumerator Shoot(float degreesOff, float powerOff)
    {
        Cup cup = gen.CurrentCup;
        cup.StopAllCoroutines(); // the last shot's sinking
        typeof(Cup).GetProperty("Holed").GetSetMethod(true).Invoke(cup, new object[] { false });
        ball.SetFrozen(false);
        ball.Teleport(gen.TeePosition);
        ball.ResetStrokes();
        yield return Steps(2);
        ball.Shoot(Quaternion.Euler(0f, 0f, degreesOff) * gen.Ace.Direction, gen.Ace.Power + powerOff);
        yield return Steps(1);
        for (int i = 0; i < 600 && !cup.Holed && !ball.IsStopped; i++) yield return new WaitForFixedUpdate();
        sunk = cup.Holed && ball.Strokes == 1;
    }

    private IEnumerator Run()
    {
        Time.captureDeltaTime = Time.fixedDeltaTime;
        QualitySettings.vSyncCount = 0; // as fast as it can: the physics steps stay the same
        Application.targetFrameRate = -1;
        gen = FindObjectOfType<CourseGenerator>();
        ball = FindObjectOfType<Ball>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false;
        manager.StopAllCoroutines();
        ball.GetComponent<HealthController>().SetMaximumHealth(100000f, true);

        // The base ball, whatever the save has bought.
        ball.Club = Club.Putter;
        ball.PowerMultiplier = ball.DragMultiplier = 1f;
        ball.Bounciness = AceFinder.Bounciness;

        List<HoleCard> cards = gen.Course.holeCards.Where(card => card.Par3).ToList();
        Check("Par 3 cards", cards.Count == 2, string.Join(", ", cards.Select(card => $"{card.Hole} {card.Name}")));

        List<string> wrong = new List<string>(), missed = new List<string>();
        List<double> times = new List<double>();
        int holes = 0, bank = 0, sideFights = 0, noSideFight = 0;
        Vector2[] offs = { new Vector2(0.5f, 0f), new Vector2(-0.5f, 0f), new Vector2(0f, 0.02f), new Vector2(0f, -0.02f) }; // degrees, power
        int[] offSunk = new int[offs.Length];
        int offHoles = 0;
        float narrowest = float.MaxValue;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            foreach (HoleCard card in cards)
            {
                times.Add(Build(seed, card.Hole));
                yield return Steps(3); // the old hole's objects go, and the walls' collider is rebuilt
                holes++;
                if (holes == 1) CheckConstants();

                string at = $"{seed}/{card.Hole}";
                if (!gen.IsPar3)
                {
                    wrong.Add(at + " not a par 3");
                    continue;
                }

                AceShot ace = gen.Ace;
                LevelLayout layout = gen.Layout;
                if (layout.Par != 3) wrong.Add($"{at} par {layout.Par}");
                if (layout.CupCell != ace.Cup || layout.RoomAt(ace.Cup) != layout.GreenRoom) wrong.Add(at + " cup off the green");
                if (gen.Encounters.Any(room => room.OnRoute || layout.RouteRooms.Contains(room.Index) || ace.Lane.Any(room.Rect.Contains))) wrong.Add(at + " fight on the way");
                if (ace.Lane.Any(gen.Obstacles.Used.Contains)) wrong.Add(at + " obstacle in the lane");
                if (!ObstaclePlanner.AllFairwayReachable(layout, gen.Obstacles)) wrong.Add(at + " cut off");
                bank += ace.Bounces > 0 ? 1 : 0;
                sideFights += gen.Encounters.Count;
                noSideFight += gen.Encounters.Count == 0 ? 1 : 0;
                narrowest = Mathf.Min(narrowest, ace.AimWindow);

                yield return Shoot(0f, 0f);
                if (!sunk)
                {
                    missed.Add($"{at} ({ace.Bounces} bounces, {ace.Power:0.00} at {ace.Direction}, cup {ace.Cup}, ball ended at {ball.Body.position})");
                }

                if (seed > OffSeeds) continue;
                offHoles++;
                for (int i = 0; i < offs.Length; i++)
                {
                    yield return Shoot(offs[i].x, offs[i].y);
                    offSunk[i] += sunk ? 1 : 0;
                }
            }
        }

        Check("Par 3 holes", wrong.Count == 0, wrong.Count == 0 ? $"{holes} built: par 3, clear lane, no fight on the way" : string.Join("; ", wrong));
        Check("The ace drops in one", missed.Count == 0, $"{holes - missed.Count} of {holes}" + (missed.Count > 0 ? ", missed " + string.Join("; ", missed) : ""));
        log.AppendLine($"      slightly off, of {offHoles}: +0.5 deg {offSunk[0]}, -0.5 deg {offSunk[1]}, +2% power {offSunk[2]}, -2% power {offSunk[3]}");
        log.AppendLine($"      {bank} off a wall, narrowest aim {narrowest:0.0} deg, {sideFights / (float)holes:0.0} side fights each, {noSideFight} holes with none");
        log.AppendLine($"      Generate (planning and building): {times.Average():0} ms on average, {times.Max():0} at most");

        // Favors change how the ball bounces and rolls, and the hole is planned for the ball it gets.
        List<string> lost = new List<string>();
        int upgraded = 0;
        for (int stacks = 1; stacks <= 3; stacks++)
        {
            ball.Bounciness = AceFinder.Bounciness + stacks * Favors.BouncePerStack;
            ball.DragMultiplier = Mathf.Pow(Favors.RollDragPerStack, stacks);
            for (int seed = 1; seed <= OffSeeds; seed++)
            {
                foreach (HoleCard card in cards)
                {
                    Build(seed, card.Hole);
                    yield return Steps(3);
                    upgraded++;
                    sunk = false;
                    if (gen.IsPar3) yield return Shoot(0f, 0f);
                    if (!sunk) lost.Add($"{stacks} stacks {seed}/{card.Hole}");
                }
            }
        }

        Check("An upgraded ball aces it too", lost.Count == 0, $"{upgraded - lost.Count} of {upgraded}, with 1-3 Rubber Cores and Smooth Rolls" + (lost.Count > 0 ? ", missed " + string.Join(", ", lost) : ""));
        ball.Bounciness = AceFinder.Bounciness;
        ball.DragMultiplier = 1f;

        List<string> strays = new List<string>();
        for (int seed = 1; seed <= 3; seed++)
        {
            foreach (int hole in cards.SelectMany(card => new[] { card.Hole - 1, card.Hole + 1 }))
            {
                Build(seed, hole);
                if (gen.IsPar3) strays.Add($"{seed}/{hole}");
                yield return Steps(2);
            }
        }

        Check("The holes either side aren't par 3s", strays.Count == 0, strays.Count == 0 ? "3 seeds" : string.Join(", ", strays));
        ball.SetFrozen(false);
        log.AppendLine("# done");
        File.WriteAllText(OutFile, log.ToString());
        Done = true;
    }

    /// <summary>What AceFinder copies from the prefabs and the project's settings.</summary>
    private void CheckConstants()
    {
        CircleCollider2D circle = ball.GetComponent<CircleCollider2D>();
        Cup cup = gen.CurrentCup;
        (string, float, float)[] pairs =
        {
            ("ball radius", circle.radius * ball.transform.lossyScale.x, AceFinder.BallRadius), ("launch", ball.MaxPower, AceFinder.LaunchSpeed),
            ("rolling drag", Value(ball, "rollingDrag"), AceFinder.RollingDrag), ("settle speed", Value(ball, "settleSpeed"), AceFinder.SettleSpeed),
            ("settle drag", Value(ball, "settleDrag"), AceFinder.SettleDrag), ("stop speed", Value(ball, "stopSpeed"), AceFinder.StopSpeed),
            ("bounce speed", Physics2D.velocityThreshold, AceFinder.BounceSpeed), ("time step", Time.fixedDeltaTime, AceFinder.TimeStep),
            ("capture radius", Value(cup, "captureRadius"), AceFinder.CaptureRadius), ("capture speed", Value(cup, "captureSpeed"), AceFinder.CaptureSpeed),
            ("gimme radius", Value(cup, "gimmeRadius"), AceFinder.GimmeRadius), ("gimme speed", Value(cup, "gimmeSpeed"), AceFinder.GimmeSpeed),
        };
        List<string> off = pairs.Where(p => Mathf.Abs(p.Item2 - p.Item3) > 0.0005f).Select(p => $"{p.Item1} is {p.Item2}, AceFinder has {p.Item3}").ToList();
        Check("AceFinder's copies match", off.Count == 0, off.Count == 0 ? $"{pairs.Length} values" : string.Join("; ", off));
    }
}
