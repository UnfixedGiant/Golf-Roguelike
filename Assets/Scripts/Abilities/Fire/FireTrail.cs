using UnityEngine;

/// <summary>
/// Fire Trail's flames, added to the ball by FireTrailAbility: burning ground that hurts enemies
/// standing in it. It doesn't slow like frost, it hurts more.
/// </summary>
public class FireTrail : GroundTrail
{
    private const float FlickerFps = 8f;

    private float burnDamage;
    private float burnSeconds;

    protected override string TrailName => "Fire Trail";

    public void Configure(Sprite[] flameFrames, Sprite[] impact, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float tickDamage, float tickSeconds)
    {
        ConfigureTrail(flameFrames, FlickerFps, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage,
                       tickSeconds, impact);
    }

    /// <summary>Enemies that touch the flames catch fire (Scorched Earth). 0 damage turns it off.</summary>
    public void SetBurn(float damagePerTick, float seconds)
    {
        burnDamage = damagePerTick;
        burnSeconds = seconds;
    }

    protected override void OnEnemyInTrail(HealthController enemy)
    {
        if (burnDamage > 0f)
        {
            EnemyStatus.Of(enemy).Burn(burnDamage, burnSeconds, Source, ImpactFrames);
        }
    }
}
