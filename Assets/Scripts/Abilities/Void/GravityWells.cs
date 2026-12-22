using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gravity Well's wells, added to the ball by GravityWellAbility (see GroundCircles): they drag enemies
/// towards their middle, then collapse on whatever is inside and mark it.
/// </summary>
public class GravityWells : GroundCircles
{
    private const float PullTick = 0.1f;

    private Sprite[] wellFrames;
    private Sprite[] collapseFrames;
    private Sprite[] sigilFrames;
    private float pullSpeed;
    private float damage;
    private float remnantShare;
    private float remnantSeconds;
    private float remnantRadius;
    private readonly List<HealthController> caught = new List<HealthController>();

    protected override string CirclesName => "Gravity Wells";
    protected override float FadeTime => 0.15f; // it's at its strongest right up to the collapse

    /// <summary><paramref name="remnant"/>: the size and damage of the well a big one leaves behind, as a share of its own (0: none).</summary>
    public void Configure(Sprite[] well, Sprite[] collapse, Sprite[] sigil, float pull, float collapseDamage,
                          float remnant, float remnantTime)
    {
        wellFrames = well;
        collapseFrames = collapse;
        sigilFrames = sigil;
        pullSpeed = pull;
        damage = collapseDamage;
        remnantShare = remnant;
        remnantSeconds = remnantTime;
    }

    public void Open(Vector2 centre, float radius, float seconds)
    {
        remnantRadius = radius * remnantShare;
        PlaceCircle(centre, wellFrames, null, radius, seconds, 0f, PullTick);
    }

    protected override void OnEnemyTick(HealthController enemy, Vector2 centre)
    {
        EnemyStatus.Of(enemy).Pull(centre, pullSpeed, PullTick * 1.5f);
    }

    protected override void OnCircleEnded(Vector2 centre, float radius)
    {
        if (Ball == null || Ball.IsFrozen)
        {
            return;
        }

        AbilityUtil.SpawnSized(collapseFrames, centre, radius * 2f, 18f);
        bool remnant = remnantShare > 0f && radius <= remnantRadius + 0.01f;
        caught.Clear();
        caught.AddRange(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        foreach (HealthController enemy in caught)
        {
            AbilityUtil.Damage(enemy, remnant ? damage * remnantShare : damage, source: Source);
            EnemyStatus.Of(enemy).Mark(EnemyStatus.BaseMark, EnemyStatus.BaseMarkSeconds, Source, sigilFrames);
        }

        if (caught.Count > 0)
        {
            GameFeel.Shake(0.15f);
        }

        if (remnantShare > 0f && !remnant)
        {
            using (AbilityUtil.Attribute(Source))
            {
                PlaceCircle(centre, wellFrames, null, remnantRadius, remnantSeconds, 0f, PullTick);
            }
        }
    }
}
