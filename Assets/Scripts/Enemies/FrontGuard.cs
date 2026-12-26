using UnityEngine;

/// <summary>
/// Turns away the ball's own hits from the front (the Rake Knight's rake, the
/// Robo-Mower's blades; the Snowplow's blade, PLAN.md 15c): the ball bounces off with sparks. Blessings ignore it. The owner sets
/// <see cref="Facing"/>; PlayerDamage asks <see cref="Blocks"/> before every hit. Disabled, it blocks nothing.
/// A soft guard blocks nothing either: its owner asks <see cref="CameFromFront"/> itself (the Yeti).
/// </summary>
[DisallowMultipleComponent]
public class FrontGuard : MonoBehaviour
{
    /// <summary>Share of its speed the ball keeps when it bounces off.</summary>
    private const float Bounce = 0.8f;
    /// <summary>Where a ball that got inside is put back to bounce from.</summary>
    private const float BounceDistance = 0.5f;
    /// <summary>Further out than this, the ball can't be touching the owner.</summary>
    private const float TouchRange = 0.8f;
    private const float SlowBall = 1.5f;

    [Tooltip("Half the guarded angle, in degrees (60: the front 120).")]
    [SerializeField] private float halfAngle = 60f;
    [SerializeField] private bool soft;

    private Ball ball;
    private Vector2 approach; // from the owner to where the ball last was before it came in

    public Vector2 Facing { get; set; } = Vector2.right;

    /// <summary>Is <paramref name="point"/> on the guarded side?</summary>
    public bool Covers(Vector2 point) => Vector2.Angle(Facing, point - (Vector2)transform.position) <= halfAngle;

    /// <summary>Did the ball come in from the guarded side?</summary>
    public bool CameFromFront => Covers((Vector2)transform.position + approach);

    /// <summary>The ball just bounced off.</summary>
    public event System.Action Blocked;

    private void Awake()
    {
        ball = FindAnyObjectByType<Ball>();
    }

    private void FixedUpdate()
    {
        if (ball == null)
        {
            return;
        }

        // A full shot is past the middle before its hit registers, so remember the side it came from.
        Vector2 offset = ball.Body.position - (Vector2)transform.position;
        if (offset.magnitude > TouchRange || ball.Body.velocity.magnitude < SlowBall)
        {
            approach = offset;
        }
    }

    /// <summary>Does <paramref name="enemy"/> have a guard that stops this ball? If so the ball has been bounced off it.</summary>
    public static bool Blocks(HealthController enemy, Rigidbody2D ball, Vector2 hitPoint, Sprite[] sparkFrames)
    {
        if (enemy.IsDead || !enemy.TryGetComponent(out FrontGuard guard) || !guard.enabled || guard.soft)
        {
            return false;
        }

        Vector2 centre = guard.transform.position;
        if (!guard.CameFromFront)
        {
            return false;
        }

        Vector2 normal = guard.approach.normalized;
        if (Vector2.Dot(ball.velocity, normal) < 0f)
        {
            if (Vector2.Dot(ball.position - centre, normal) < BounceDistance)
            {
                ball.position = centre + normal * BounceDistance; // back out of his body
            }

            ball.velocity = Vector2.Reflect(ball.velocity, normal) * Bounce;
            SpriteFx.Spawn(sparkFrames, hitPoint, 24f, "Ability", 5);
            GameFeel.Shake(0.12f);
            guard.Blocked?.Invoke();
        }

        return true;
    }
}
