using UnityEngine;

/// <summary>
/// Pilgrim's Path's light, added to the ball by PilgrimsPathAbility (see GroundTrail). Evolved (Promised
/// Land), rolling back over older light during a fight heals the ball, up to a limit each shot.
/// </summary>
public class PilgrimTrail : GroundTrail
{
    private const float FlickerFps = 6f;
    private const float HealAge = 1f; // seconds before a patch can heal, so the ball's fresh trail doesn't
    private const float HealEvery = 0.5f;
    private const float HealEnemyRange = 8f; // no free healing between fights, as with Sanctuary

    private float heal;
    private float healPerShot;
    private float healSpeed;
    private float healed;
    private float nextHeal;
    private HealthController health;

    protected override string TrailName => "Pilgrim's Path";

    public void Configure(Sprite[] lightFrames, Sprite[] impact, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float tickDamage, float tickSeconds, float healAmount, float healLimit)
    {
        health = GetComponent<HealthController>();
        heal = healAmount;
        healPerShot = healLimit;
        healSpeed = dropSpeed;
        ConfigureTrail(lightFrames, FlickerFps, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage,
                       tickSeconds, impact);
    }

    public void NewShot() => healed = 0f;

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (heal <= 0f || healed >= healPerShot || Time.time < nextHeal || Ball.IsFrozen || health.IsDead
            || Ball.Body.velocity.sqrMagnitude < healSpeed * healSpeed
            || !Covers(Ball.Body.position, HealAge)
            || AbilityUtil.NearestEnemy(Ball.Body.position, HealEnemyRange) == null)
        {
            return;
        }

        nextHeal = Time.time + HealEvery;
        float before = health.CurrentHealth;
        health.AddHealth(Mathf.Min(heal, healPerShot - healed));
        healed += health.CurrentHealth - before;
    }
}
