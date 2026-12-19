using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Winter: hitting an enemy sets off a blast of frost that damages and freezes every enemy
/// around it.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Ice Nova", fileName = "IceNova")]
public class IceNovaAbility : AbilityDefinition
{
    [Header("Ice Nova")]
    [SerializeField] private Sprite[] novaFrames;
    [SerializeField] private float novaFps = 18f;
    [SerializeField] private float baseDamage = 16f;
    [SerializeField] private float damagePerLevel = 5f;
    [SerializeField] private float baseRadius = 1.6f;
    [SerializeField] private float radiusPerLevel = 0.2f;
    [SerializeField] private float baseFreeze = 1.2f;
    [SerializeField] private float freezePerLevel = 0.4f;
    [SerializeField] private float cooldown = 0.4f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float FreezeSeconds(int level) => baseFreeze + freezePerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        return Change("Damage", Damage(level), Damage(level + 1)) +
               "\n" + Change("Freeze", FreezeSeconds(level), FreezeSeconds(level + 1), "0.0", " sec") +
               "\n" + Change("Radius", Radius(level), Radius(level + 1), "0.0");
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        float radius = Radius(level);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(point, radius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            EnemyStatus.Of(targets[i]).Freeze(FreezeSeconds(level));
            AbilityUtil.Damage(targets[i], Damage(level));
        }

        if (novaFrames != null && novaFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(novaFrames, point, radius * 2f, novaFps);
        }
    }
}
