using UnityEngine;

/// <summary>
/// Turns towards its target at a limited rate, so it flies out in a curve and swoops onto the
/// enemy (flying swords). If the target dies first it picks the nearest other enemy. With StickSeconds
/// set, it sticks in the enemy it hits and bursts back out of it later (Thousand Swords).
/// </summary>
public class HomingProjectile : BlessingProjectile
{
    private const float SeekRange = 8f;

    /// <summary>How long it stays stuck in what it hit; 0: it doesn't stick.</summary>
    public float StickSeconds;
    /// <summary>It burst out of what it was stuck in: where, and which way it points.</summary>
    public System.Action<Vector2, Vector2> OnBurst;

    private Transform stuckIn;
    private Vector2 stuckOffset;

    private HealthController target;
    private float speed;
    private float turnDegreesPerSecond;

    public HomingProjectile Launch(Vector2 dir, float launchSpeed, float turnRate, HealthController initialTarget)
    {
        velocity = dir.normalized * launchSpeed;
        speed = launchSpeed;
        turnDegreesPerSecond = turnRate;
        target = initialTarget;
        return this;
    }

    protected override void Move(float dt)
    {
        Vector2 position = transform.position;
        if (StickSeconds > 0f && Damage <= 0f)
        {
            if (stuckIn != null) // where it fell, if the enemy died
            {
                transform.position = (Vector2)stuckIn.position + stuckOffset;
            }

            return;
        }

        if (target == null || target.IsDead || !target.isActiveAndEnabled)
        {
            target = AbilityUtil.NearestEnemy(position, SeekRange, null, true);
        }

        if (target != null)
        {
            Vector2 wanted = (Vector2)target.transform.position - position;
            float current = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
            float desired = Mathf.Atan2(wanted.y, wanted.x) * Mathf.Rad2Deg;
            float angle = Mathf.MoveTowardsAngle(current, desired, turnDegreesPerSecond * dt) * Mathf.Deg2Rad;
            velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
        }

        transform.position = position + velocity * dt;
    }

    protected override void OnHit(HealthController enemy)
    {
        if (StickSeconds > 0f)
        {
            stuckIn = enemy.transform;
            stuckOffset = velocity.normalized * -0.2f; // the hilt sticks out the way it came
            Damage = 0f;
            Lifetime = age + StickSeconds;
        }
    }

    protected override void OnExpire()
    {
        if (StickSeconds > 0f && Damage <= 0f)
        {
            OnBurst?.Invoke(transform.position, -velocity.normalized);
        }
    }
}
