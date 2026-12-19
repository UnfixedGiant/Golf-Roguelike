using UnityEngine;

/// <summary>
/// Turns towards its target at a limited rate, so it flies out in a curve and swoops onto the
/// enemy (flying swords). If the target dies first it picks the nearest other enemy.
/// </summary>
public class HomingProjectile : BlessingProjectile
{
    private const float SeekRange = 8f;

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
}
