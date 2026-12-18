using System.Collections.Generic;
using UnityEngine;

/// <summary>Winter: hitting an enemy freezes every enemy around it in place.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Ice Nova", fileName = "IceNova")]
public class IceNovaAbility : AbilityDefinition
{
    [Header("Ice Nova")]
    [SerializeField] private Sprite[] novaFrames;
    [SerializeField] private float novaFps = 18f;
    [SerializeField] private float baseRadius = 1.4f;
    [SerializeField] private float radiusPerLevel = 0.2f;
    [SerializeField] private float baseFreeze = 1.2f;
    [SerializeField] private float freezePerLevel = 0.4f;
    [SerializeField] private float cooldown = 0.3f;

    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float FreezeSeconds(int level) => baseFreeze + freezePerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        return Change("Freeze", FreezeSeconds(level), FreezeSeconds(level + 1), "0.0", " sec") +
               "\n" + Change("Radius", Radius(level), Radius(level + 1), "0.0");
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        float radius = Radius(level);
        List<HealthController> targets = AbilityUtil.EnemiesInRadius(point, radius);
        for (int i = 0; i < targets.Count; i++)
        {
            EnemyStatus.Of(targets[i]).Freeze(FreezeSeconds(level));
        }

        if (novaFrames != null && novaFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(novaFrames, point, radius * 2f, novaFps);
        }
    }
}
