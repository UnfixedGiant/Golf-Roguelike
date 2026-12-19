using UnityEngine;

/// <summary>
/// Blood Trail's pools, added to the ball by BloodTrailAbility. Enemies standing in the blood take
/// damage, and the ball drinks back a share of it as health, up to a cap per damage tick.
/// </summary>
public class BloodTrail : GroundTrail
{
    private HealthController health;
    private float lifesteal;
    private float maxHealPerTick;
    private float drunk;

    protected override string TrailName => "Blood Trail";

    protected override void Awake()
    {
        base.Awake();
        health = GetComponent<HealthController>();
    }

    public void Configure(Sprite[] poolFrames, Sprite[] impact, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float tickDamage, float tickSeconds, float share, float healCap)
    {
        lifesteal = share;
        maxHealPerTick = healCap;
        ConfigureTrail(poolFrames, 0f, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage, tickSeconds, impact);
    }

    protected override void OnDamageTick(HealthController enemy, float amount)
    {
        float before = enemy.CurrentHealth;
        base.OnDamageTick(enemy, amount);
        drunk += Mathf.Max(0f, before - Mathf.Max(0f, enemy.CurrentHealth));
    }

    protected override void AfterDamageTicks()
    {
        float heal = Mathf.Min(drunk * lifesteal, maxHealPerTick);
        drunk = 0f;
        if (heal > 0f && health != null && !health.IsDead && Ball != null && !Ball.IsFrozen)
        {
            health.AddHealth(heal);
        }
    }
}
