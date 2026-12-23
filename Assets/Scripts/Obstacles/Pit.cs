using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A patch of floor the ball and enemies can fall into (Glacier): a crevasse, open from the start, or thin
/// ice. A ball crossing thin ice at <see cref="CrackSpeed"/> or more, or a charging enemy, adds a crack;
/// the third opens the whole patch into water after a moment's warning, for the rest of the hole. The
/// ball takes the water penalty (its SurfaceZone does that); an enemy that ends up in one dies, and pays
/// its XP as usual. Walking enemies go round open pits (EnemyNav), but charges and shoves don't.
/// </summary>
public class Pit : MonoBehaviour
{
    public const float CrackSpeed = 8f;
    public const int Cracks = 3;
    /// <summary>An enemy this fast is charging, not walking.</summary>
    private const float ChargeSpeed = 5f;
    /// <summary>From the last crack to open water: time for the ball that made it to get off.</summary>
    private const float OpenDelay = 0.6f;

    private CourseGenerator course;
    private Ball ball;
    private HashSet<Vector2Int> cells;
    private Sprite[] splash;
    private Sprite[] chips;
    private Vector2 centre;
    private float radius;
    private int cracks;
    private float openAt = float.PositiveInfinity;
    private bool ballCrossing; // this pass has had its crack
    private readonly HashSet<HealthController> crossing = new HashSet<HealthController>();
    private readonly List<HealthController> near = new List<HealthController>();

    public bool IsOpen { get; private set; }

    /// <summary><paramref name="open"/>: a crevasse. <paramref name="splash"/> plays where an enemy falls in.</summary>
    public static Pit Create(CourseGenerator course, Ball ball, IEnumerable<Vector2Int> cells, bool open, Sprite[] splash, Sprite[] chips)
    {
        GameObject go = new GameObject(open ? "Crevasse" : "Thin Ice");
        go.transform.SetParent(course.PropRoot, false);
        Pit pit = go.AddComponent<Pit>();
        pit.course = course;
        pit.ball = ball;
        pit.cells = new HashSet<Vector2Int>(cells);
        pit.splash = splash;
        pit.chips = chips;

        Bounds bounds = new Bounds();
        foreach (Vector2Int c in pit.cells)
        {
            if (bounds.size == Vector3.zero) bounds = new Bounds(LevelLayout.CellCenter(c), Vector3.one);
            else bounds.Encapsulate(new Bounds(LevelLayout.CellCenter(c), Vector3.one));
        }

        go.transform.position = pit.centre = bounds.center;
        pit.radius = bounds.extents.magnitude;
        if (open)
        {
            pit.IsOpen = true;
            EnemyNav.AddPits(pit.cells);
        }

        return pit;
    }

    private void FixedUpdate()
    {
        if (!IsOpen)
        {
            WatchBall();
            if (Time.time >= openAt)
            {
                IsOpen = true;
                course.OpenThinIce(cells);
                EnemyNav.AddPits(cells);
                GameFeel.Shake(0.25f);
            }
        }

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        near.Clear();
        near.AddRange(AbilityUtil.EnemiesInRadius(centre, radius));
        if (crossing.Count > 0)
        {
            crossing.RemoveWhere(enemy => !near.Contains(enemy));
        }

        foreach (HealthController enemy in near)
        {
            // Only enemies that walk: planted ones, gophers and magpies don't stand on it.
            if (enemy == null || !IsOver(enemy.transform.position) || !EnemyShove.CanMove(enemy))
            {
                crossing.Remove(enemy);
            }
            else if (IsOpen)
            {
                Drown(enemy);
            }
            else if (enemy.TryGetComponent(out Rigidbody2D body) && body.velocity.magnitude >= ChargeSpeed && crossing.Add(enemy))
            {
                Crack(enemy.transform.position);
            }
        }
    }

    private bool IsOver(Vector2 point) => cells.Contains(Vector2Int.FloorToInt(point));

    /// <summary>One crack per fast pass: it counts again once the ball has left or slowed right down.</summary>
    private void WatchBall()
    {
        float speed = ball.IsOutOfReach || !IsOver(ball.Body.position) ? 0f : ball.Body.velocity.magnitude;
        if (speed >= CrackSpeed && !ballCrossing)
        {
            ballCrossing = true;
            Crack(ball.Body.position);
        }
        else if (speed < CrackSpeed * 0.5f)
        {
            ballCrossing = false;
        }
    }

    private void Crack(Vector2 at)
    {
        if (cracks >= Cracks)
        {
            return;
        }

        cracks++;
        course.ShowCracks(cells, cracks);
        SpriteFx.Spawn(chips, at, 16f, "Player", -1);
        GameFeel.Shake(0.12f);
        if (cracks == Cracks)
        {
            openAt = Time.time + OpenDelay;
        }
    }

    private void Drown(HealthController enemy)
    {
        SpriteFx.Spawn(splash, enemy.transform.position, 14f, "Player", 3);
        enemy.TakeDamage(enemy.MaximumHealth * 1000f, true); // past any guard that takes a share off
        AbilityUtil.ReportIfKilled(enemy);
    }
}
