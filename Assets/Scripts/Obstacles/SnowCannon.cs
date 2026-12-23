using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes a Sprinkler a snow cannon (Glacier): where its spray comes down it slowly builds drifts, up to
/// <see cref="MaxDrifts"/> at a time. One that a Fire blast melts can come back.
/// </summary>
public class SnowCannon : MonoBehaviour
{
    public const int MaxDrifts = 6;
    private const float Interval = 2.5f;

    private CourseGenerator course;
    private Sprinkler spray;
    private readonly List<Vector2Int> drifts = new List<Vector2Int>();
    private float nextAt;

    public static void Attach(Sprinkler spray, CourseGenerator course)
    {
        spray.name = "Snow Cannon";
        SnowCannon cannon = spray.gameObject.AddComponent<SnowCannon>();
        cannon.spray = spray;
        cannon.course = course;
        cannon.nextAt = Time.time + Interval;
    }

    private void FixedUpdate()
    {
        if (Time.time < nextAt)
        {
            return;
        }

        nextAt = Time.time + Interval;
        drifts.RemoveAll(c => !course.Obstacles.Sand.Contains(c));
        Vector2Int cell = Vector2Int.FloorToInt(spray.JetEnd);
        if (drifts.Count < MaxDrifts && course.TryAddDrift(cell, Vector2Int.FloorToInt(transform.position)))
        {
            drifts.Add(cell);
        }
    }
}
