using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

/// <summary>
/// Dev tool (kept in Tools/Dev; copy into Assets/Scripts/Dev to run, start a run with BossTest.Restart so nothing is
/// saved, skip the opening hand, AddComponent, Begin()): checks every club in a walled box far from the course, with
/// real shots at dummies. Results go to Temp/ClubTest.txt, one PASS or FAIL line each.
/// </summary>
public class ClubTest : MonoBehaviour
{
    public string OutFile = "Temp/ClubTest.txt";
    public bool Done;

    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private static readonly Vector2 Centre = new Vector2(400f, 400f);
    private static readonly Vector2 Left = Centre + Vector2.left * 9f;
    private const float HalfW = 12f, HalfH = 5f;

    private Ball ball;
    private HealthController ballHealth;
    private readonly StringBuilder log = new StringBuilder();
    private readonly List<GameObject> props = new List<GameObject>();

    private class Dummy { public HealthController Health; public List<float> Hits = new List<float>(); public bool Airborne; }

    public void Begin() => StartCoroutine(Run());

    private void Check(string name, bool ok, string detail)
    {
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
        File.WriteAllText(OutFile, log.ToString());
    }

    private static bool Near(float a, float b, float tolerance = 0.03f) => Mathf.Abs(a - b) <= tolerance * Mathf.Max(1f, b);

    private static void Wall(Vector2 at, Vector2 size)
    {
        GameObject go = new GameObject("Wall") { tag = "Wall", layer = LayerMask.NameToLayer("Wall") };
        go.transform.position = at;
        go.AddComponent<BoxCollider2D>().size = size;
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
        health.DamageFilters.Add(d => { dummy.Hits.Add(d); dummy.Airborne |= ball.IsAirborne; return d; });
        props.Add(go);
        return dummy;
    }

    private GameObject Zone(SurfaceZone.SurfaceKind kind, Vector2 at, Vector2 size, float drag, Vector2 push)
    {
        GameObject go = new GameObject(kind.ToString());
        go.transform.position = at;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = size;
        go.AddComponent<SurfaceZone>().Setup(kind, drag, 1f, push);
        props.Add(go);
        return go;
    }

    private IEnumerator Stage(Club club, Vector2 at)
    {
        foreach (GameObject go in props) Destroy(go);
        props.Clear();
        ball.Teleport(at);
        ball.Club = club;
        RunState.ClubUpgrade = null;
        yield return Steps(3);
    }

    private static IEnumerator Steps(int count)
    {
        for (int i = 0; i < count; i++) yield return new WaitForFixedUpdate();
    }

    private IEnumerator UntilLanded()
    {
        for (int i = 0; i < 200 && ball.IsAirborne; i++) yield return new WaitForFixedUpdate();
    }

    /// <summary>The first hit, with a chance crit taken out.</summary>
    private static float First(Dummy dummy, float expected)
    {
        if (dummy.Hits.Count == 0) return -1f;
        return Near(dummy.Hits[0], expected * 2f, 0.05f) ? dummy.Hits[0] / 2f : dummy.Hits[0];
    }

    private static float Damage(Dummy dummy)
    {
        float total = 0f;
        foreach (float hit in dummy.Hits) total += hit;
        return total;
    }

    /// <summary>Lobs aimed straight at enemies walking at a tee's pace, all ways, as the share of the way flown changes.</summary>
    private IEnumerator AimAtWalkers()
    {
        foreach (float share in new[] { Clubs.WedgeShare }) // 2026-12-23: 0.40 hit 24/72, 0.30 hit 47/72, 0.25 hits 63/72
        {
            int hits = 0, shots = 0;
            float damage = 0f;
            foreach (float pace in new[] { 2f, 3f, 4f })
            foreach (float distance in new[] { 2.5f, 3.5f, 4.5f })
            for (int way = 0; way < 8; way++)
            {
                yield return Stage(Club.Wedge, Centre + Vector2.left * 3f);
                Vector2 at = ball.Body.position + Vector2.right * distance;
                Dummy walker = MakeDummy(at);
                walker.Health.GetComponent<Rigidbody2D>().velocity = Quaternion.Euler(0f, 0f, way * 45f) * Vector2.right * pace;
                float speed = distance * 0.6f / share;
                ball.Shoot(Vector2.right, speed / 14f);
                ball.Lob(distance, -Mathf.Log(1f - share) / 0.6f, speed * Clubs.WedgeLanding);
                yield return UntilLanded();
                yield return Steps(1);
                shots++;
                if (walker.Hits.Count > 0) { hits++; damage += speed * Clubs.WedgeLanding * 9f; }
            }

            log.AppendLine($"INFO  Lobs flying {share:0.00} of the way ({-Mathf.Log(1f - share) / 0.6f:0.00} s, up to {14f * share / 0.6f:0.0} tiles): {hits}/{shots} walkers hit, {damage / Mathf.Max(1, hits):0} damage each");
        }
    }

    /// <summary>The first hit on a dummy 2 tiles away, over what the plain club deals with the same shot.</summary>
    private float baseHit;
    private IEnumerator FirstHit(Club club, ClubUpgrade? upgrade, float power, System.Action before = null)
    {
        yield return Stage(club, Left);
        RunState.ClubUpgrade = upgrade;
        Dummy target = MakeDummy(Left + Vector2.right * 2f);
        if (before != null) before();
        ball.Shoot(Vector2.right, power);
        yield return Steps(40);
        baseHit = First(target, (14f * power * (club == Club.Driver ? 1.3f : 1f) - 1.1f) * 9f);
    }

    private IEnumerator TimeToReady(Club club, ClubUpgrade? upgrade, System.Action<float> done)
    {
        yield return Stage(club, Left);
        RunState.ClubUpgrade = upgrade;
        ball.Shoot(Vector2.right, 0.7f);
        float t = 0f;
        while (!ball.IsReady && t < 10f) { yield return new WaitForFixedUpdate(); t += Time.fixedDeltaTime; }
        done(t);
    }

    private IEnumerator Upgrades()
    {
        // ---- Putter
        yield return Stage(Club.Putter, Left);
        RunState.ClubUpgrade = ClubUpgrade.Blade;
        MakeDummy(Left + Vector2.right * 2f);
        MakeDummy(Left + Vector2.right * 3.5f);
        ball.Shoot(Vector2.right, 0.8f);
        yield return Steps(40);
        float blade = RelicEffects.Active.BallDamageMultiplier(ballHealth);
        Check("Blade", Near(blade, 1.3f), $"x{blade:0.00} after two enemies");

        yield return FirstHit(Club.Putter, null, 0.45f); float soft = baseHit;
        yield return FirstHit(Club.Putter, ClubUpgrade.ShortGame, 0.45f); float softer = baseHit;
        yield return FirstHit(Club.Putter, null, 0.6f); float hard = baseHit;
        yield return FirstHit(Club.Putter, ClubUpgrade.ShortGame, 0.6f);
        // First() takes a doubled hit for a crit, so the multiplier is asked for as well.
        yield return Stage(Club.Putter, Left);
        RunState.ClubUpgrade = ClubUpgrade.ShortGame;
        ball.Shoot(Vector2.right, 0.45f);
        float under50 = RelicEffects.Active.BallDamageMultiplier(ballHealth);
        Check("Short Game", Near(under50, 2f) && soft > 0f && Near(baseHit, hard), $"x{under50:0.00} at 45% power, x{baseHit / hard:0.00} at 60%");

        float plain = 0f, sooner = 0f;
        yield return TimeToReady(Club.Putter, null, t => plain = t);
        yield return TimeToReady(Club.Putter, ClubUpgrade.LongPutter, t => sooner = t);
        Check("Long Putter", sooner < plain * 0.8f && sooner > plain * 0.6f, $"ready after {plain:0.00} > {sooner:0.00} s");

        // ---- Driver
        yield return Stage(Club.Driver, Centre + Vector2.right * 6f);
        RunState.ClubUpgrade = ClubUpgrade.BigDog;
        Dummy shoved = MakeDummy(Centre + Vector2.right * 9.5f);
        AddWalker(shoved);
        ball.Shoot(Vector2.right, 1f);
        while (shoved.Hits.Count == 0) yield return new WaitForFixedUpdate();
        ball.Teleport(Left); // or it comes back off the wall and hits again
        yield return Steps(30);
        float crash = shoved.Hits.Count > 1 ? shoved.Hits.Find(hit => Near(hit, ClubUpgrades.BigDogDamage)) : 0f;
        Check("Big Dog", shoved.Health.transform.position.x > Centre.x + 10.8f && crash > 0f, $"knocked {shoved.Health.transform.position.x - Centre.x - 9.5f:0.0} tiles into the wall for {crash:0}");

        yield return TimeToReady(Club.Driver, null, t => plain = t);
        yield return TimeToReady(Club.Driver, ClubUpgrade.LightShaft, t => sooner = t);
        float putter = 0f;
        yield return TimeToReady(Club.Putter, null, t => putter = t);
        Check("Light Shaft", sooner < plain - 0.3f && sooner > putter, $"ready after {plain:0.00} > {sooner:0.00} s (Putter {putter:0.00}, launched slower)");

        MethodInfo locked = typeof(RelicEffects).GetMethod("HandleRoomLocked", Hidden);
        yield return FirstHit(Club.Driver, null, 0.6f); hard = baseHit;
        yield return FirstHit(Club.Driver, ClubUpgrade.TeeItHigh, 0.6f, () => locked.Invoke(RelicEffects.Active, new object[] { null })); float first = baseHit;
        yield return FirstHit(Club.Driver, ClubUpgrade.TeeItHigh, 0.6f);
        if (Near(first / hard, 3.2f)) first /= 2f; // a chance crit on top, which First() can't tell
        Check("Tee It High", Near(first / hard, 1.6f) && Near(baseHit / hard, 1f), $"x{first / hard:0.00} on the room's first shot, x{baseHit / hard:0.00} on the next");

        // ---- Iron
        for (int i = 0; i < 3; i++)
        {
            ClubUpgrade upgrade = new[] { ClubUpgrade.Forged, ClubUpgrade.Stinger, ClubUpgrade.FollowUp }[i];
            yield return Stage(Club.Iron, Left);
            RunState.ClubUpgrade = upgrade;
            MakeDummy(Left + Vector2.right * 1.5f, 10f);
            MakeDummy(Left + Vector2.right * 3f, 10f);
            MakeDummy(Left + Vector2.right * 4.5f, 10f);
            ball.Shoot(Vector2.right, 0.6f);
            yield return Steps(35);
            if (i == 0)
            {
                yield return Steps(60);
                bool still = ball.IsGliding;
                yield return Steps(40);
                Check("Forged", still && !ball.IsGliding, $"gliding 1.2+ s after the kill: {still}, later: {ball.IsGliding}");
            }
            else if (i == 1)
            {
                ballHealth.IsInvincible = false;
                bool gliding = ball.IsGliding, hurt = ballHealth.TakeDamage(5f);
                yield return Steps(60);
                ballHealth.IsInvincible = false;
                bool after = ballHealth.TakeDamage(5f);
                Check("Stinger", gliding && !hurt && after, $"hurt while gliding: {hurt}, afterwards: {after}");
            }
            else
            {
                float follow = RelicEffects.Active.BallDamageMultiplier(ballHealth);
                ball.Body.velocity = Vector2.zero;
                yield return Steps(10);
                float stopped = RelicEffects.Active.BallDamageMultiplier(ballHealth);
                Check("Follow Up", Near(follow, 1.2f) && Near(stopped, 1f), $"x{follow:0.00} after three kills, x{stopped:0.00} once stopped");
            }
        }

        // ---- Wedge
        float expected = ball.LobDistance(0f);
        for (int i = 0; i < 3; i++)
        {
            ClubUpgrade upgrade = new[] { ClubUpgrade.FlopShot, ClubUpgrade.SkipShot, ClubUpgrade.SandWedge }[i];
            yield return Stage(Club.Wedge, Left);
            RunState.ClubUpgrade = upgrade;
            expected = ball.LobDistance(0.8f);
            Dummy wide = MakeDummy(Left + new Vector2(expected, 2.1f)), close = MakeDummy(Left + new Vector2(expected, 1.2f));
            int landings = 0;
            float second = 0f;
            System.Action<float> land = speed => { landings++; second = speed; };
            ball.OnLanded += land;
            ball.Shoot(Vector2.right, 0.8f);
            float launch = 14f * 0.8f * Clubs.WedgeLanding;
            yield return Steps(28);
            bool dazed = EnemyStatus.Of(close.Health).IsDazed;
            yield return Steps(40);
            ball.OnLanded -= land;
            if (i == 0) Check("Flop Shot", wide.Hits.Count == 1 && landings == 1, $"{wide.Hits.Count} hit at 2.1 tiles, {landings} landing");
            if (i == 1) Check("Skip Shot", landings == 2 && Near(second, launch * 0.6f) && !ball.IsAirborne, $"{landings} landings, the second at {second / launch:0.00} of the first");
            if (i == 2) Check("Sand Wedge", dazed && !EnemyStatus.Of(close.Health).IsDazed && landings == 1, $"stunned: {dazed}, 0.8 s later: {EnemyStatus.Of(close.Health).IsDazed}");
        }

        // ---- Hockey Stick
        yield return TimeToReady(Club.Putter, null, t => plain = t);
        yield return TimeToReady(Club.HockeyStick, null, t => sooner = t);
        yield return FirstHit(Club.Putter, null, 0.6f); hard = baseHit;
        yield return FirstHit(Club.HockeyStick, null, 0.6f);
        Check("Hockey Stick", sooner < plain * 0.7f && sooner > plain * 0.35f && Near(baseHit / hard, 0.85f), $"ready after {plain:0.00} > {sooner:0.00} s, x{baseHit / hard:0.00} damage");

        for (int i = 0; i < 2; i++)
        {
            yield return Stage(Club.HockeyStick, Centre + Vector2.right * 9f);
            RunState.ClubUpgrade = i == 0 ? (ClubUpgrade?)null : ClubUpgrade.OneTimer;
            ball.Shoot(Vector2.right, 0.8f);
            bool before = false;
            for (int s = 0; s < 100 && ball.Body.velocity.x > 0f; s++) { before |= ball.IsReady; yield return new WaitForFixedUpdate(); }
            yield return Steps(1);
            bool after = ball.IsReady;
            ball.Shoot(Vector2.left, 0.8f);
            yield return Steps(2);
            Check(i == 0 ? "No One-Timer" : "One-Timer", !before && after == (i == 1) && !ball.IsReady, $"ready before the wall {before}, after {after}, after the next shot {ball.IsReady}");
        }

        yield return Stage(Club.HockeyStick, Left);
        RunState.ClubUpgrade = ClubUpgrade.SlapShot;
        ball.Shoot(Vector2.right, 0.5f);
        float standing = ball.Body.velocity.magnitude;
        yield return Steps(5);
        ball.Shoot(Vector2.right, 0.5f);
        float rolling = ball.Body.velocity.magnitude;
        Check("Slap Shot", Near(rolling / standing, 1.2f), $"{standing:0.0} u/s at rest, {rolling:0.0} rolling");

        yield return Stage(Club.HockeyStick, Left);
        RunState.ClubUpgrade = ClubUpgrade.HatTrick;
        string row = "";
        for (int shot = 0; shot < 5; shot++)
        {
            if (shot == 4) for (int s = 0; s < 1000 && !ball.IsStopped; s++) yield return new WaitForFixedUpdate();
            ball.Shoot(shot % 2 == 0 ? Vector2.right : Vector2.left, 0.3f);
            row += $"{RelicEffects.Active.BallDamageMultiplier(ballHealth) / Clubs.HockeyDamage:0.0} ";
            yield return Steps(5);
        }

        Check("Hat Trick", row == "1.0 1.0 1.6 1.6 1.0 ", $"x{row}(the ball stopped before the last)");
        RunState.ClubUpgrade = null;
    }

    private void AddWalker(Dummy dummy) // EnemyShove only moves kinds that walk
    {
        AngryGoose goose = dummy.Health.gameObject.AddComponent<AngryGoose>();
        goose.enabled = false;
    }

    private void Recharge() => typeof(Ball).GetField("nextSpaceTime", Hidden).SetValue(ball, 0f);

    private IEnumerator Abilities()
    {
        // ---- Block
        yield return Stage(Club.Putter, Left);
        ball.SpaceItem = SpaceItem.Block;
        Dummy attacker = MakeDummy(Left + Vector2.right * 1.2f);
        AddWalker(attacker);
        ballHealth.IsInvincible = false;
        Recharge();
        bool used = ball.Block(), again = ball.Block();
        float cooldown = ball.SpaceCooldownLeft;
        yield return Steps(5);
        bool blocked = !ballHealth.TakeDamage(10f);
        yield return Steps(60);
        float pushed = attacker.Health.transform.position.x - Left.x - 1.2f;
        ballHealth.IsInvincible = false;
        bool next = ballHealth.TakeDamage(10f);
        Recharge();
        ballHealth.IsInvincible = false;
        ball.Block();
        yield return Steps(60);
        ballHealth.IsInvincible = false;
        bool late = ballHealth.TakeDamage(10f);
        Check("Block", used && !again && Near(cooldown, 8f) && blocked && pushed > 1.5f && next && late, $"blocked {blocked}, attacker pushed {pushed:0.0} tiles, next hit hurts {next}, too late hurts {late}, {cooldown:0.0} s");

        // ---- Deep Breath
        yield return Stage(Club.Putter, Left);
        ball.SpaceItem = SpaceItem.DeepBreath;
        Recharge();
        float step = Time.fixedDeltaTime;
        Time.captureDeltaTime = 0f; // real time: the ability counts it
        yield return new WaitForSecondsRealtime(0.3f); // any hit-stop is over
        ball.Breathe();
        float slow = Time.timeScale;
        GameFeel.HitStop(0.05f);
        float stop = Time.timeScale;
        yield return new WaitForSecondsRealtime(0.25f);
        float afterStop = Time.timeScale;
        PauseMenu pause = FindObjectOfType<PauseMenu>();
        pause.Pause();
        yield return new WaitForSecondsRealtime(1.6f);
        bool paused = Time.timeScale == 0f;
        pause.Resume();
        float resumed = Time.timeScale;
        yield return new WaitForSecondsRealtime(0.8f);
        float still = Time.timeScale;
        yield return new WaitForSecondsRealtime(0.8f);
        Check("Deep Breath", slow == 0.4f && stop == 0.05f && afterStop == 0.4f && paused && resumed == 0.4f && still == 0.4f && Time.timeScale == 1f && Near(Time.fixedDeltaTime, step, 0.001f),
              $"{slow}, hit-stop {stop}, then {afterStop}, paused {paused}, resumed {resumed}, still {still}, over {Time.timeScale}, step {Time.fixedDeltaTime:0.0000}");
        Time.captureDeltaTime = Time.fixedDeltaTime;

        // ---- Drop
        yield return Stage(Club.Putter, Left);
        ball.SpaceItem = SpaceItem.Drop;
        Recharge();
        bool same = ball.ReturnToLastShot();
        ball.Shoot(Vector2.right, 0.6f);
        int strokes = ball.Strokes;
        yield return Steps(30);
        RoomController room = new GameObject("Room").AddComponent<RoomController>();
        room.enabled = false;
        props.Add(room.gameObject);
        typeof(RoomController).GetProperty("Rect").SetValue(room, new RectInt((int)Left.x + 2, (int)Left.y - 4, 8, 8));
        typeof(RoomController).GetProperty("State").SetValue(room, RoomController.RoomState.Fighting);
        bool escaped = ball.ReturnToLastShot();
        float free = ball.SpaceCooldownLeft;
        typeof(RoomController).GetProperty("State").SetValue(room, RoomController.RoomState.Cleared);
        bool back = ball.ReturnToLastShot();
        yield return Steps(5);
        Check("Drop", !same && !escaped && free == 0f && back && Vector2.Distance(ball.Body.position, Left) < 0.05f && ball.IsStopped && ball.Strokes == strokes && ball.SpaceCooldownLeft > 9f,
              $"same spot {same}, out of a locked room {escaped}, otherwise {back}, {Vector2.Distance(ball.Body.position, Left):0.00} tiles off, strokes {strokes} > {ball.Strokes}");

        // ---- Slide
        yield return Stage(Club.Putter, Left);
        ball.SpaceItem = SpaceItem.Slide;
        Recharge();
        bool still0 = ball.Slide();
        Zone(SurfaceZone.SurfaceKind.Sand, Left + Vector2.right * 4f, new Vector2(2f, 4f), 6f, Vector2.zero);
        ball.Shoot(Vector2.right, 0.6f);
        yield return Steps(10);
        bool slid = ball.Slide();
        float wait = ball.SpaceCooldownLeft, start = ball.Body.velocity.magnitude;
        Vector2 predicted = ball.PredictRestPosition();
        yield return Steps(45); // 0.9 s: over the sand, short of the far wall
        float held = ball.Body.velocity.magnitude, sandAt = ball.Body.position.x - Left.x;
        yield return Steps(65); // 2.2 s in all, off the wall and on
        float bouncing = ball.Body.velocity.magnitude;
        yield return Steps(40);
        float slower = ball.Body.velocity.magnitude;
        Check("Slide", !still0 && slid && Near(wait, 10f) && Near(held, start) && sandAt > 5.5f && !ball.IsSliding && slower < bouncing * 0.85f && predicted.x - Left.x > start * 2f && ball.Strokes > 0,
              $"at rest {still0}, {start:0.0} > {held:0.0} u/s past sand ({sandAt:0.0} tiles), then {bouncing:0.0} > {slower:0.0}; rest predicted {predicted.x - Left.x:0.0} tiles on; {wait:0.0} s");

        yield return Stage(Club.Putter, Left);
        Recharge();
        ball.Shoot(Vector2.right, 0.6f);
        yield return Steps(5);
        ball.Slide();
        ball.Body.velocity = Vector2.zero;
        yield return Steps(5);
        bool overAtRest = !ball.IsSliding;
        ball.Shoot(Vector2.right, 0.6f);
        yield return Steps(5);
        Recharge();
        ball.Slide();
        ball.Teleport(Left);
        Check("Slide ends with the ball", overAtRest && !ball.IsSliding, $"over at rest {overAtRest}, after a teleport {!ball.IsSliding}");

        // Blessings open with their element's course, never with an achievement. The save is only changed in memory, and put back.
        object save = typeof(SaveData).GetProperty("Current", Hidden).GetValue(null);
        List<string> courses = (List<string>)save.GetType().GetField("courses").GetValue(save);
        List<string> kept = new List<string>(courses);
        List<AbilityDefinition> all = new List<AbilityDefinition>(AbilityLibrary.All);
        courses.Clear();
        List<AbilityDefinition> first = all.FindAll(Achievements.IsUnlocked);
        courses.Add("Glacier");
        int withGlacier = all.FindAll(Achievements.IsUnlocked).Count;
        courses.Clear();
        courses.AddRange(kept);
        int winter = all.FindAll(b => b.Element == BlessingElement.Winter).Count;
        Check("Blessing stages", winter > 0 && !first.Exists(b => b.Element == BlessingElement.Winter) && first.Count == all.Count - winter && withGlacier == all.Count,
              $"{first.Count} open on a new save, {withGlacier} of {all.Count} with the Glacier, {winter} Winter");
        ball.SpaceItem = SpaceItem.Bump;
    }

    private IEnumerator Run()
    {
        Time.captureDeltaTime = Time.fixedDeltaTime; // one physics step a frame, as fast as it renders
        ball = FindObjectOfType<Ball>();
        ballHealth = ball.GetComponent<HealthController>();
        HoleManager manager = FindObjectOfType<HoleManager>();
        manager.enabled = false; // no Magpies
        manager.StopAllCoroutines();
        ballHealth.SetMaximumHealth(100000f, true);
        Wall(Centre + new Vector2(0f, HalfH + 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(0f, -HalfH - 0.5f), new Vector2(HalfW * 2f + 2f, 1f));
        Wall(Centre + new Vector2(HalfW + 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));
        Wall(Centre + new Vector2(-HalfW - 0.5f, 0f), new Vector2(1f, HalfH * 2f + 2f));

        // ---- Putter and Driver
        float[] speeds = new float[2], damage = new float[2], ready = new float[2];
        for (int i = 0; i < 2; i++)
        {
            yield return Stage(i == 0 ? Club.Putter : Club.Driver, Left);
            Dummy target = MakeDummy(Left + Vector2.right * 2f);
            ball.Shoot(Vector2.right, 0.5f);
            speeds[i] = ball.Body.velocity.magnitude;
            yield return Steps(20);
            damage[i] = First(target, (speeds[i] - 1.1f) * 9f);
            yield return Stage(ball.Club, Left);
            ball.Shoot(Vector2.right, 0.5f);
            float t = 0f;
            while (!ball.IsReady && t < 10f) { yield return new WaitForFixedUpdate(); t += Time.fixedDeltaTime; }
            ready[i] = t;
        }

        Check("Driver launch", Near(speeds[1] / speeds[0], 1.3f), $"{speeds[0]:0.0} > {speeds[1]:0.0} u/s");
        Check("Driver damage", damage[1] / damage[0] > 1.25f && damage[1] / damage[0] < 1.45f, $"{damage[0]:0} > {damage[1]:0}");
        Check("Driver ready later", ready[1] > ready[0] + 0.3f, $"{ready[0]:0.00} > {ready[1]:0.00} s");

        // ---- Iron
        for (int i = 0; i < 2; i++)
        {
            yield return Stage(i == 0 ? Club.Putter : Club.Iron, Left);
            Dummy victim = MakeDummy(Left + Vector2.right * 2f, 10f);
            ball.Shoot(Vector2.right, 0.7f);
            for (int s = 0; s < 60 && !victim.Health.IsDead; s++) yield return new WaitForFixedUpdate();
            yield return Steps(1);
            float at = ball.Body.velocity.magnitude;
            yield return Steps(40);
            float later = ball.Body.velocity.magnitude;
            Check(i == 0 ? "Putter slows after a kill" : "Iron holds its pace", victim.Health.IsDead && (i == 0 ? later < at * 0.75f : Near(later, at, 0.02f)), $"{at:0.0} > {later:0.0} u/s after 0.8 s");
            yield return Steps(40);
            if (i == 1) Check("Iron slows again", ball.Body.velocity.magnitude < at * 0.9f, $"{ball.Body.velocity.magnitude:0.0} u/s after 1.6 s");
        }

        // ---- A kill makes the ball ready
        yield return Stage(Club.Putter, Left);
        Dummy prey = MakeDummy(Left + Vector2.right * 2f, 10f);
        ball.Shoot(Vector2.right, 0.7f);
        bool early = false;
        for (int s = 0; s < 60 && !prey.Health.IsDead; s++) { early |= ball.IsReady; yield return new WaitForFixedUpdate(); }
        yield return Steps(1);
        float pace = ball.Body.velocity.magnitude;
        bool afterKill = ball.IsReady;
        ball.Shoot(Vector2.right, 0.7f);
        yield return Steps(5);
        bool onceOnly = !ball.IsReady;
        yield return Stage(Club.Putter, Left);
        prey = MakeDummy(Left + Vector2.right * 2f, 10f);
        ball.Shoot(Vector2.right, 0.5f);
        for (int s = 0; s < 1000 && !ball.IsStopped; s++) yield return new WaitForFixedUpdate();
        bool dead = prey.Health.IsDead;
        ball.Body.velocity = Vector2.left * 8f; // knocked away by something
        yield return Steps(2);
        Check("Kill readies the ball", !early && afterKill && pace > 5f && onceOnly && dead && !ball.IsReady,
              $"before {early}, after {afterKill} at {pace:0.0} u/s, still after the next shot {!onceOnly}, still after stopping {ball.IsReady}");

        // ---- Wedge
        yield return Stage(Club.Wedge, Left);
        Bumper bush = Bumper.Create(null, Left + Vector2.right * 2.3f, null); // a low prop
        props.Add(bush.gameObject);
        Zone(SurfaceZone.SurfaceKind.Water, Left + Vector2.right * 3f, Vector2.one, 1f, Vector2.zero);
        Zone(SurfaceZone.SurfaceKind.Sand, Left + Vector2.right * 3.8f, Vector2.one * 0.8f, 6f, Vector2.zero);
        Zone(SurfaceZone.SurfaceKind.Slope, Left + Vector2.right * 3.8f, Vector2.one * 0.8f, 1f, Vector2.up * 20f);
        Dummy under = MakeDummy(Left + Vector2.right * 1.2f);
        int splashes = 0;
        System.Action<SurfaceZone> splash = z => splashes++;
        ball.OnHazard += splash;
        float expected = ball.LobDistance(0.8f), launch = 14f * 0.8f;
        Dummy near = MakeDummy(Left + new Vector2(expected, 1.2f)), far = MakeDummy(Left + new Vector2(expected, 2.4f));
        ball.Shoot(Vector2.right, 0.8f);
        float top = 0f;
        bool readyInAir = false;
        while (ball.IsAirborne) { top = Mathf.Max(top, ball.Loft); readyInAir |= ball.IsReady; yield return new WaitForFixedUpdate(); }
        float flown = ball.Body.position.x - Left.x;
        Check("Wedge flight", Mathf.Abs(flown - expected) < 0.35f && Mathf.Abs(ball.Body.position.y - Left.y) < 0.02f && splashes == 0 && under.Hits.Count == 0 && !readyInAir,
              $"flew {flown:0.0} of {expected:0.0} tiles over a bumper, water, sand and a slope; {splashes} splashes, {under.Hits.Count} hits below, top {top:0.0}");
        yield return Steps(2);
        float wanted = launch * Clubs.WedgeLanding * 9f;
        Check("Wedge landing", Near(First(near, wanted), wanted) && far.Hits.Count == 0, $"{First(near, wanted):0} of {wanted:0} damage at 1.2 tiles, {far.Hits.Count} hits at 2.4");

        yield return Stage(Club.Wedge, Left);
        Zone(SurfaceZone.SurfaceKind.Water, Left + Vector2.right * expected, Vector2.one * 2f, 1f, Vector2.zero);
        near = MakeDummy(Left + new Vector2(expected, 1.2f));
        ball.Shoot(Vector2.right, 0.8f);
        yield return UntilLanded();
        yield return Steps(2);
        Check("Landing in water", splashes == 1 && near.Hits.Count == 0, $"{splashes} splash, {near.Hits.Count} hits");
        ball.OnHazard -= splash;
        yield return new WaitForSeconds(1.2f); // the game's own respawn after the splash

        yield return Stage(Club.Wedge, Left);
        bush = Bumper.Create(null, Left + Vector2.right * expected, null);
        props.Add(bush.gameObject);
        yield return Steps(1);
        ball.Shoot(Vector2.right, 0.8f);
        yield return UntilLanded();
        flown = ball.Body.position.x - Left.x;
        Check("Never lands in a prop", flown > expected + 0.3f && ball.Body.velocity.x > 1f, $"came down at {flown:0.0}, past the bumper at {expected:0.0}");
        yield return Steps(5);
        ball.Teleport(Left + Vector2.right * (expected - 2f));
        ball.Club = Club.Putter;
        ball.Shoot(Vector2.right, 0.5f);
        yield return Steps(40);
        Check("Props are solid again", ball.Body.velocity.x < 0f || ball.Body.position.x < Left.x + expected, $"ball at {ball.Body.position.x - Left.x:0.0}");

        yield return Stage(Club.Wedge, Centre + Vector2.right * 9f);
        ball.Shoot(Vector2.right, 1f);
        yield return UntilLanded();
        Check("Walls stop a lob", ball.Body.position.x < Centre.x + HalfW, $"{Centre.x + HalfW - ball.Body.position.x:0.0} tiles inside the wall");

        yield return Stage(Club.Wedge, Left);
        under = MakeDummy(Left + Vector2.right * 1.2f);
        ball.Shoot(Vector2.right, 0.19f);
        yield return Steps(1);
        bool rolled = !ball.IsAirborne;
        yield return Steps(40);
        Check("A soft putt rolls", rolled && under.Hits.Count > 0, $"rolled {rolled}, {under.Hits.Count} hits");

        yield return Stage(Club.Wedge, Left);
        near = MakeDummy(Left + new Vector2(3f, 1f));
        ball.Shoot(Vector2.right, 0.8f);
        while (ball.Body.position.x < Left.x + 3f) yield return new WaitForFixedUpdate();
        typeof(Ball).GetField("nextSpaceTime", Hidden).SetValue(ball, 0f);
        ball.Brake();
        yield return Steps(5);
        Check("Stop drops a lob", !ball.IsAirborne && ball.IsStopped && near.Hits.Count == 1, $"{near.Hits.Count} landing hit, stopped {ball.IsStopped}");

        // A Rake Knight's guard turns a rolling ball away, but not one that lands on him.
        for (int i = 0; i < 2; i++)
        {
            yield return Stage(i == 0 ? Club.Putter : Club.Wedge, Left);
            Dummy knight = MakeDummy(Left + Vector2.right * expected);
            knight.Health.gameObject.AddComponent<FrontGuard>().Facing = Vector2.left;
            yield return Steps(2);
            ball.Shoot(Vector2.right, 0.8f);
            yield return Steps(i == 0 ? 60 : 1);
            yield return UntilLanded();
            Check(i == 0 ? "A guard stops a rolling ball" : "A lob lands over a guard", knight.Hits.Count > 0 == (i == 1), $"{knight.Hits.Count} hits");
        }

        // Contact damage and knock-back miss a flying ball, and catch a rolling one.
        for (int i = 0; i < 2; i++)
        {
            yield return Stage(i == 0 ? Club.Wedge : Club.Putter, Left);
            GameObject mower = new GameObject("Hazard");
            mower.transform.position = Left + Vector2.right * 3f;
            CircleCollider2D blade = mower.AddComponent<CircleCollider2D>();
            blade.isTrigger = true;
            blade.radius = 0.5f;
            mower.AddComponent<ContactHazard>().Setup(10f, 7f);
            props.Add(mower);
            ballHealth.IsInvincible = false;
            float before = ballHealth.CurrentHealth;
            ball.Shoot(Vector2.right, 0.8f);
            yield return Steps(22);
            bool hurt = ballHealth.CurrentHealth < before;
            Check(i == 0 ? "Hazards miss a flying ball" : "Hazards catch a rolling ball", hurt == (i == 1), $"hurt: {hurt}");
        }

        // The cup only takes a ball on the ground.
        yield return Stage(Club.Wedge, Left);
        GameObject hole = new GameObject("Cup");
        hole.transform.position = Left + Vector2.right * 2f;
        Cup cup = hole.AddComponent<Cup>();
        cup.Setup(ball, null, null);
        cup.Configure(0.5f, 50f, 0.5f);
        props.Add(hole);
        ball.Shoot(Vector2.right, 0.8f);
        yield return UntilLanded();
        Check("Flies over the cup", !cup.Holed, $"holed: {cup.Holed}");

        yield return AimAtWalkers();
        yield return Upgrades();
        yield return Abilities();

        // ---- catalogue
        bool icons = true;
        foreach (Club club in Clubs.All)
        {
            icons &= Clubs.Icon(club) != null;
            foreach (ClubUpgrade upgrade in ClubUpgrades.For(club)) icons &= ClubUpgrades.Card(upgrade, club).Icon != null;
        }

        foreach (SpaceItem item in SpaceItems.All) icons &= SpaceItems.Icon(item) != null;
        HudArt art = HudArt.Default;
        icons &= art.Find("ClubRack") != null && art.Find("LobShadow") != null && art.Find("LobRing") != null && art.Frames("LobLand").Length == 5;
        Check("Art", icons, $"art found: {icons}");

        // ---- the pro shop: changed in memory only (nothing here saves) and put back
        object save = typeof(SaveData).GetProperty("Current", Hidden).GetValue(null);
        FieldInfo clubField = save.GetType().GetField("club");
        List<string> owned = (List<string>)save.GetType().GetField("owned").GetValue(save);
        List<string> ownedBefore = new List<string>(owned);
        object clubBefore = clubField.GetValue(save);
        bool unowned = true, bought = true;
        foreach (Club club in Clubs.All)
        {
            clubField.SetValue(save, Clubs.ShopId(club));
            owned.RemoveAll(id => id.StartsWith("club."));
            unowned &= Clubs.Equipped == Club.Putter && (club == Club.Putter) == (ShopCatalog.NextPrice(Clubs.Item(club)) == 0);
            owned.Add(Clubs.ShopId(club));
            bought &= Clubs.Equipped == club;
        }

        clubField.SetValue(save, "Driver"); // how saves from before the shop stored it
        bool old = Clubs.Equipped == Club.Putter;
        owned.Clear();
        owned.AddRange(ownedBefore);
        clubField.SetValue(save, clubBefore);
        Check("Clubs must be bought", unowned && bought && old, $"not owned: Putter and a price {unowned}, owned: equips {bought}, old save: Putter {old}");

        yield return Stage(Club.Putter, Left);
        log.AppendLine("# done");
        File.WriteAllText(OutFile, log.ToString());
        Time.captureDeltaTime = 0f;
        Done = true;
    }
}
