using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire: the ball's hits set the enemy alight.
/// Evolution, Flashpoint: hitting an enemy that is already burning also sets off a blast on it, which
/// shares the fire with everything it catches.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Searing Strike", fileName = "SearingStrike")]
public class SearingStrikeAbility : AbilityDefinition
{
    [Header("Searing Strike")]
    [Tooltip("Burn damage per tick (EnemyStatus.BurnTick), and how long it lasts.")]
    [SerializeField] private float baseDamage = 6f;
    [SerializeField] private float damagePerLevel = 3f;
    [SerializeField] private float burnSeconds = 3f;

    [Header("Evolution: Flashpoint")]
    [SerializeField] private Sprite[] blastFrames;
    [SerializeField] private float blastFps = 18f;
    [SerializeField] private float blastRadius = 1.8f;
    [SerializeField] private float blastDamage = 60f;
    [SerializeField] private float cooldown = 0.5f;

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Burn", Damage(level), Damage(next), "0.#", " a tick");
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (enemy == null)
        {
            return;
        }

        bool burning = enemy.TryGetComponent(out EnemyStatus status) && status.IsBurning;
        float burn = Damage(Mathf.Min(level, MaxLevel));
        Ignite(enemy, burn);
        if (!burning || !IsEvolved(level) || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        Vector2 centre = enemy.transform.position;
        AbilityUtil.SpawnSized(blastFrames, centre, blastRadius * 1.2f, blastFps);
        AbilityUtil.ReportFireBlast(centre, blastRadius);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        foreach (HealthController target in new List<HealthController>(AbilityUtil.EnemiesInRadius(centre, blastRadius, null, true)))
        {
            AbilityUtil.Damage(target, blastDamage, source: this);
            Ignite(target, burn);
        }

        GameFeel.Shake(0.12f);
    }

    private void Ignite(HealthController enemy, float burn)
    {
        if (enemy != null && !enemy.IsDead)
        {
            EnemyStatus.Of(enemy).Burn(burn, burnSeconds, this);
        }
    }
}
