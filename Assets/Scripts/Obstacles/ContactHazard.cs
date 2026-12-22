using UnityEngine;

/// <summary>
/// Hurts the ball on contact no matter how fast it is going (unlike enemies, which lose to a fast
/// ball), then knocks it away. Used by the runaway mower and the Robo-Mower's blades.
/// Works with a solid collider (collision) or a trigger.
/// </summary>
public class ContactHazard : MonoBehaviour
{
    [SerializeField] private float damage = 10f;
    [Tooltip("Speed the ball is knocked away at.")]
    [SerializeField] private float knockback = 7f;
    [Tooltip("Seconds before the same hazard can hurt the ball again.")]
    [SerializeField] private float cooldown = 0.8f;
    [SerializeField] private float shake = 0.25f;

    private float readyAt;

    public void Setup(float damageAmount, float knockSpeed)
    {
        damage = damageAmount;
        knockback = knockSpeed;
    }

    private void OnCollisionEnter2D(Collision2D coll) => Hit(coll.collider);
    private void OnCollisionStay2D(Collision2D coll) => Hit(coll.collider);
    private void OnTriggerStay2D(Collider2D coll) => Hit(coll);

    /// <summary>Hurt and knock away <paramref name="other"/> if it's the ball (and the cooldown is over).</summary>
    public void Hit(Collider2D other)
    {
        if (Time.time < readyAt || !other.CompareTag("Player"))
        {
            return;
        }

        Ball ball = other.GetComponent<Ball>();
        if (ball == null || ball.IsOutOfReach)
        {
            return;
        }

        readyAt = Time.time + cooldown;

        Vector2 away = ball.Body.position - (Vector2)transform.position;
        away = away.sqrMagnitude > 0.0001f ? away.normalized : (Vector2)transform.right;

        // Hit head-on by something driving along a lane (mower): knock the ball off to the side,
        // or it lands further down the same lane and gets run over again.
        Vector2 forward = transform.right;
        if (Vector2.Dot(away, forward) > 0.6f)
        {
            Vector2 side = new Vector2(-forward.y, forward.x);
            float sign = Vector2.Dot(away, side);
            if (Mathf.Abs(sign) < 0.05f)
            {
                sign = Random.value < 0.5f ? -1f : 1f;
            }

            away = (away + side * Mathf.Sign(sign) * 1.5f).normalized;
        }

        ball.Body.velocity = away * Mathf.Max(knockback, ball.Body.velocity.magnitude);

        HealthController health = other.GetComponent<HealthController>();
        if (health != null && health.TakeDamage(damage))
        {
            GameFeel.HitStop(0.04f);
        }

        GameFeel.Shake(shake);
    }
}
