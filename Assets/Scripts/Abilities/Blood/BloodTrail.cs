using UnityEngine;

/// <summary>
/// Blood Trail's pools, added to the ball by BloodTrailAbility. Enemies standing in the blood take
/// damage, and the ball drinks back a share of it as health: at most once per damage tick (the
/// trail checks enemies ten times a second, so healing on every check gave five times the cap).
/// </summary>
public class BloodTrail : GroundTrail
{
    private HealthController health;
    private float lifesteal;
    private float maxHealPerTick;
    private float drunk;
    private float healEvery;
    private float nextHeal;
    private float killHeal;
    private Sprite[] orbFrames;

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
        healEvery = tickSeconds;
        ConfigureTrail(poolFrames, 0f, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage, tickSeconds, impact);
    }

    /// <summary>Enemies that die in the blood send a drop of blood back to the ball (River of Blood). 0 turns it off.</summary>
    public void SetKillHeal(float heal, Sprite[] frames)
    {
        killHeal = heal;
        orbFrames = frames;
    }

    protected override void OnDamageTick(HealthController enemy, float amount)
    {
        float before = enemy.CurrentHealth;
        base.OnDamageTick(enemy, amount);
        drunk += Mathf.Max(0f, before - Mathf.Max(0f, enemy.CurrentHealth));
        if (killHeal > 0f && enemy.IsDead && health != null)
        {
            BloodOrb.Spawn(enemy.transform.position, transform, health, killHeal, orbFrames);
        }
    }

    protected override void AfterDamageTicks()
    {
        if (Time.time < nextHeal)
        {
            return; // keep what was drunk until the next heal
        }

        nextHeal = Time.time + healEvery;
        float heal = Mathf.Min(drunk * lifesteal, maxHealPerTick);
        drunk = 0f;
        if (heal > 0f && health != null && !health.IsDead && Ball != null && !Ball.IsFrozen)
        {
            health.AddHealth(heal);
        }
    }
}
