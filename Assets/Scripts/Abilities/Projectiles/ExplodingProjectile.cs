using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flies in a straight line and explodes on the first enemy it touches, on a wall, or where its
/// lifetime runs out (fireballs). The explosion damages every enemy in ExplosionRadius. Leave
/// Damage at 0: the blast does the damage, not the touch.
/// </summary>
public class ExplodingProjectile : BlessingProjectile
{
    public float ExplosionRadius = 1.2f;
    public float ExplosionDamage;
    public Sprite[] ExplosionFrames;
    public float ExplosionFps = 18f;
    public float Shake = 0.1f;
    /// <summary>
    /// Drops from the sky (Meteor Shower): passes over walls and enemies and only explodes when its
    /// lifetime runs out, where it was aimed.
    /// </summary>
    public bool Falling;

    private bool exploded;
    private readonly List<HealthController> targets = new List<HealthController>();

    public ExplodingProjectile Launch(Vector2 launchVelocity)
    {
        velocity = launchVelocity;
        return this;
    }

    protected override void Move(float dt)
    {
        Vector2 position = transform.position;
        Vector2 delta = velocity * dt;
        if (Falling)
        {
            transform.position = position + delta;
            return;
        }

        if (AbilityUtil.WallCast(position, delta, out RaycastHit2D wall))
        {
            transform.position = wall.point + wall.normal * 0.1f;
            Explode();
            return;
        }

        transform.position = position + delta;
        if (AbilityUtil.NearestEnemy(transform.position, HitRadius) != null)
        {
            Explode();
        }
    }

    protected override void OnExpire()
    {
        Explode();
    }

    private void Explode()
    {
        if (exploded)
        {
            return;
        }

        exploded = true;
        Vector2 centre = transform.position;
        if (ExplosionFrames != null && ExplosionFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(ExplosionFrames, centre, ExplosionRadius * 2f, ExplosionFps);
        }

        AbilityUtil.ReportFireBlast(centre, ExplosionRadius); // only Fire blessings launch these

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(centre, ExplosionRadius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            if (AbilityUtil.Damage(targets[i], ExplosionDamage, source: Source))
            {
                HitEffect?.Invoke(targets[i]);
            }
        }

        if (Shake > 0f)
        {
            GameFeel.Shake(Shake);
        }

        Despawn();
    }
}
