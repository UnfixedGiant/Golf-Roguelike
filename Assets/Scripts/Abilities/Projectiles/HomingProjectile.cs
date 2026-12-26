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

    /// <summary>After a hit it goes on to an enemy it hasn't hit yet (Devourer).</summary>
    public bool SeeksFresh;
    /// <summary>Set: a wall stops it, and it goes when this ball leaves play (Dark Matter's slow orbs).</summary>
    public Ball Owner;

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

        if (target == null || target.IsDead || !target.isActiveAndEnabled || (SeeksFresh && HasHit(target)))
        {
            target = SeeksFresh ? NearestUnhit(position) : AbilityUtil.NearestEnemy(position, SeekRange, null, true);
        }

        if (target != null)
        {
            Vector2 wanted = (Vector2)target.transform.position - position;
            Steer(wanted, turnDegreesPerSecond * dt, speed);
        }

        if (Owner != null && ((Owner.IsFrozen && !Owner.IsCarried) || AbilityUtil.WallCast(position, velocity * dt, out _)))
        {
            Despawn();
            return;
        }

        transform.position = position + velocity * dt;
    }

    // A loop, not a lambda: this can run every physics step.
    private HealthController NearestUnhit(Vector2 from)
    {
        foreach (HealthController enemy in AbilityUtil.EnemiesInRadius(from, SeekRange))
        {
            if (!HasHit(enemy) && AbilityUtil.CanSee(from, enemy))
            {
                return enemy;
            }
        }

        return null;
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
