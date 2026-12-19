using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A slow, crackling orb (Ball Lightning). It drifts towards the nearest enemy, bounces off walls,
/// and every ZapInterval seconds arcs lightning into up to ZapTargets enemies within ZapRadius.
/// Leave Damage at 0: the zaps do the damage, not the touch.
/// </summary>
public class BallLightningProjectile : BlessingProjectile
{
    private const float SeekRange = 8f;

    public float ZapRadius = 2.2f;
    public float ZapDamage = 8f;
    public float ZapInterval = 0.4f;
    public int ZapTargets = 2;
    public Sprite[] ZapFrames;

    private float speed;
    private float turnDegreesPerSecond;
    private float nextZap;
    private readonly List<HealthController> targets = new List<HealthController>();

    public BallLightningProjectile Launch(Vector2 dir, float driftSpeed, float turnRate)
    {
        speed = driftSpeed;
        turnDegreesPerSecond = turnRate;
        velocity = dir.normalized * driftSpeed;
        nextZap = 0.15f; // a first zap soon after it leaves the ball
        return this;
    }

    protected override void Move(float dt)
    {
        Vector2 position = transform.position;

        // Drift: turn slowly towards the nearest enemy, so it wanders into the crowd.
        HealthController target = AbilityUtil.NearestEnemy(position, SeekRange, null, true);
        if (target != null)
        {
            Vector2 wanted = (Vector2)target.transform.position - position;
            if (wanted.sqrMagnitude > 0.25f)
            {
                float current = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
                float desired = Mathf.Atan2(wanted.y, wanted.x) * Mathf.Rad2Deg;
                float angle = Mathf.MoveTowardsAngle(current, desired, turnDegreesPerSecond * dt) * Mathf.Deg2Rad;
                velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            }
            else
            {
                velocity *= 0.9f; // hover over the enemy instead of circling it
            }
        }
        else if (velocity.sqrMagnitude < speed * speed * 0.25f)
        {
            velocity = (velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.right) * speed;
        }

        Vector2 delta = velocity * dt;
        if (AbilityUtil.WallCast(position, delta, out RaycastHit2D wall))
        {
            velocity = Vector2.Reflect(velocity, wall.normal);
            transform.position = wall.point + wall.normal * 0.05f;
        }
        else
        {
            transform.position = position + delta;
        }

        if (age >= nextZap)
        {
            nextZap = age + ZapInterval;
            Zap();
        }
    }

    private void Zap()
    {
        Vector2 centre = transform.position;
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(centre, ZapRadius, null, true));
        int count = Mathf.Min(ZapTargets, targets.Count);
        for (int i = 0; i < count; i++)
        {
            LightningArc.Spawn(centre, targets[i].transform.position, 0.16f);
            AbilityUtil.Damage(targets[i], ZapDamage, ZapFrames, source: Source);
        }
    }
}
