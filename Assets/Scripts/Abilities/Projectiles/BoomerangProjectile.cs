using UnityEngine;

/// <summary>
/// Thrown out in a curving arc that slows to a stop at its range, then flies back to whoever
/// threw it, speeding up. It flies over walls and can hit an enemy on the way out and back.
/// </summary>
public class BoomerangProjectile : BlessingProjectile
{
    private const float CurveDegrees = 50f;   // how far the path bends by the turn-around point
    private const float CatchDistance = 0.35f;
    private const float ReturnAcceleration = 30f;

    private Transform thrower;
    private Vector2 direction;
    private float speed;
    private float outTime;
    private float curveSign;
    private float returnSpeed;
    private bool returning;

    /// <summary>Called when the thrower catches it (War Glaive throws it again).</summary>
    public System.Action<Vector2> OnCaught;

    /// <summary>Throw towards <paramref name="dir"/>; it turns around after <paramref name="range"/> units.</summary>
    public BoomerangProjectile Throw(Transform owner, Vector2 dir, float range, float throwSpeed, bool curveLeft)
    {
        thrower = owner;
        direction = dir.normalized;
        speed = throwSpeed;
        // Speed falls linearly to zero, so the distance covered is speed * time / 2.
        outTime = 2f * range / Mathf.Max(0.1f, throwSpeed);
        curveSign = curveLeft ? 1f : -1f;
        velocity = direction * speed;
        return this;
    }

    protected override void Move(float dt)
    {
        Vector2 position = transform.position;

        if (!returning && age < outTime)
        {
            float t = age / outTime;
            Vector2 dir = Quaternion.Euler(0f, 0f, curveSign * CurveDegrees * t) * direction;
            velocity = dir * speed * (1f - t);
            transform.position = position + velocity * dt;
            return;
        }

        returning = true;
        if (thrower == null)
        {
            Despawn();
            return;
        }

        Vector2 toThrower = (Vector2)thrower.position - position;
        float distance = toThrower.magnitude;
        if (distance < CatchDistance || distance > 25f) // caught, or the ball moved to another hole
        {
            if (distance < CatchDistance)
            {
                OnCaught?.Invoke(thrower.position);
            }

            Despawn();
            return;
        }

        returnSpeed = Mathf.Min(speed * 1.6f, returnSpeed + ReturnAcceleration * dt);
        velocity = toThrower / distance * returnSpeed;
        transform.position = position + velocity * dt;
    }
}
