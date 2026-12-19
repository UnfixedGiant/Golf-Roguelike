using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Static Trail's charged ground, added to the ball by StaticTrailAbility. An enemy standing in it
/// is zapped, and the zap arcs on to the enemies nearest it.
/// </summary>
public class StaticTrail : GroundTrail
{
    private const float CrackleFps = 10f;

    private int arcs;
    private float arcRange;
    private float arcFraction;
    private readonly List<HealthController> struck = new List<HealthController>();
    private float wireRange;
    private float wireInterval;
    private float wireDamage;
    private float nextWire;

    protected override string TrailName => "Static Trail";

    public void Configure(Sprite[] sparkFrames, Sprite[] zapFrames, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float tickDamage, float tickSeconds, int arcCount, float range,
                          float fraction)
    {
        arcs = arcCount;
        arcRange = range;
        arcFraction = fraction;
        ConfigureTrail(sparkFrames, CrackleFps, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage,
                       tickSeconds, zapFrames);
    }

    /// <summary>
    /// The rolling ball itself arcs into the nearest enemy within <paramref name="range"/> every
    /// <paramref name="interval"/> seconds (Live Wire). 0 range turns it off.
    /// </summary>
    public void SetLiveWire(float range, float interval, float damage)
    {
        wireRange = range;
        wireInterval = interval;
        wireDamage = damage;
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (wireRange <= 0f || Ball == null || Ball.IsFrozen || Time.time < nextWire ||
            Ball.Body.velocity.sqrMagnitude < 2.25f) // rolling at 1.5 u/s or more, like the trail
        {
            return;
        }

        Vector2 from = Ball.Body.position;
        HealthController target = AbilityUtil.NearestEnemy(from, wireRange, null, true);
        if (target == null)
        {
            return;
        }

        nextWire = Time.time + wireInterval;
        LightningArc.Spawn(from, target.transform.position, 0.12f);
        AbilityUtil.Damage(target, wireDamage, ImpactFrames, source: Source);
    }

    protected override void OnDamageTick(HealthController enemy, float amount)
    {
        Vector2 from = enemy.transform.position;
        base.OnDamageTick(enemy, amount);

        struck.Clear();
        struck.Add(enemy);
        for (int j = 0; j < arcs; j++)
        {
            HealthController next = null;
            foreach (HealthController candidate in AbilityUtil.EnemiesInRadius(from, arcRange, null, true))
            {
                if (!struck.Contains(candidate))
                {
                    next = candidate; // the list is nearest first
                    break;
                }
            }

            if (next == null)
            {
                return;
            }

            struck.Add(next);
            Vector2 to = next.transform.position;
            LightningArc.Spawn(from, to, 0.15f);
            AbilityUtil.Damage(next, amount * arcFraction, ImpactFrames, source: Source);
            from = to;
        }
    }
}
