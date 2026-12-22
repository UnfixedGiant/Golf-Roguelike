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

        // ---- Wedge
        yield return Stage(Club.Wedge, Left);
        Bumper bush = Bumper.Create(null, Left + Vector2.right * 3f, null); // a low prop
        props.Add(bush.gameObject);
        Zone(SurfaceZone.SurfaceKind.Water, Left + Vector2.right * 4.2f, Vector2.one, 1f, Vector2.zero);
        Zone(SurfaceZone.SurfaceKind.Sand, Left + Vector2.right * 5.2f, Vector2.one, 6f, Vector2.zero);
        Zone(SurfaceZone.SurfaceKind.Slope, Left + Vector2.right * 5.2f, Vector2.one, 1f, Vector2.up * 20f);
        Dummy under = MakeDummy(Left + Vector2.right * 2f);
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
            yield return Steps(25);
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

        // ---- catalogue
        bool icons = true;
        foreach (Club club in Clubs.All) icons &= Clubs.Icon(club) != null;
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
