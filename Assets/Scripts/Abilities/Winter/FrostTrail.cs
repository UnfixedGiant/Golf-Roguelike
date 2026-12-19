using UnityEngine;

/// <summary>
/// Frost Trail's patches, added to the ball by FrostTrailAbility: enemies standing in the frost
/// are chilled (slowed) and take damage.
/// </summary>
public class FrostTrail : GroundTrail
{
    private float slow;
    private float chillSeconds;

    protected override string TrailName => "Frost Trail";

    public void Configure(Sprite[] patchFrames, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float slowAmount, float chill, float tickDamage, float tickSeconds)
    {
        slow = slowAmount;
        chillSeconds = chill;
        ConfigureTrail(patchFrames, 0f, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage, tickSeconds);
    }

    protected override void OnEnemyInTrail(HealthController enemy)
    {
        EnemyStatus.Of(enemy).Chill(slow, chillSeconds);
    }
}
