using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Black Hole's vortexes, added to the ball by BlackHoleAbility (see GroundCircles): they drag enemies in,
/// hurting and marking them.
/// </summary>
public class Vortexes : GroundCircles
{
    private const float DamageTick = 0.5f;

    private Sprite[] vortexFrames;
    private Sprite[] impactFrames;
    private Sprite[] sigilFrames;
    private Sprite[] burstFrames;
    private float pullSpeed;
    private float dps;
    private float burstDamage;
    private float maxRadius;
    private float maxSeconds;
    private readonly List<HealthController> caught = new List<HealthController>();

    protected override string CirclesName => "Vortexes";
    protected override float FadeTime => 0.3f;

    public void Configure(Sprite[] vortex, Sprite[] impact, Sprite[] sigil, float pull, float damagePerSecond)
    {
        vortexFrames = vortex;
        impactFrames = impact;
        sigilFrames = sigil;
        pullSpeed = pull;
        dps = damagePerSecond;
    }

    /// <summary>Touching vortexes merge, up to these limits, and each bursts as it ends (Event Horizon). 0 damage turns it off.</summary>
    public void SetHorizon(float damage, Sprite[] burst, float radiusLimit, float secondsLimit)
    {
        burstDamage = damage;
        burstFrames = burst;
        maxRadius = radiusLimit;
        maxSeconds = secondsLimit;
    }

    public void Open(Vector2 centre, float radius, float seconds)
    {
        while (burstDamage > 0f && TakeTouching(centre, radius, out Vector2 otherCentre, out float otherRadius, out float left))
        {
            // The areas add up, and the middle leans towards the bigger one.
            float area = radius * radius;
            float otherArea = otherRadius * otherRadius;
            centre = (centre * area + otherCentre * otherArea) / (area + otherArea);
            radius = Mathf.Min(maxRadius, Mathf.Sqrt(area + otherArea));
            seconds = Mathf.Min(maxSeconds, seconds + left);
        }

        PlaceCircle(centre, vortexFrames, impactFrames, radius, seconds, dps * DamageTick, DamageTick);
    }

    protected override void OnEnemyTick(HealthController enemy, Vector2 centre)
    {
        EnemyStatus status = EnemyStatus.Of(enemy);
        status.Pull(centre, pullSpeed, DamageTick * 1.1f);
        status.Mark(EnemyStatus.BaseMark, EnemyStatus.BaseMarkSeconds, Source, sigilFrames);
    }

    protected override void OnCircleEnded(Vector2 centre, float radius)
    {
        if (burstDamage <= 0f || Ball == null || Ball.IsFrozen)
        {
            return;
        }

        AbilityUtil.SpawnSized(burstFrames, centre, radius * 2f, 18f);
        caught.Clear();
        caught.AddRange(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        foreach (HealthController enemy in caught)
        {
            AbilityUtil.Damage(enemy, burstDamage, source: Source);
        }
    }
}
