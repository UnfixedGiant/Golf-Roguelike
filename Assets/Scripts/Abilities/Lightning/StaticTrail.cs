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
