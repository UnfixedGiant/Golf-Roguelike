using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Winter: hitting an enemy sets off a blast of frost that damages and freezes every enemy
/// around it.
/// Evolution, Absolute Zero: bigger novas, and every enemy one kills shatters into a ring of ice shards.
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

    [Header("Evolution: Absolute Zero")]
    [SerializeField] private float zeroRadius = 1.35f;
    [SerializeField] private Sprite[] shardFrames;
    [SerializeField] private Sprite[] shardImpactFrames;
    [SerializeField] private int shatterShards = 6;
    [Tooltip("Shard damage as a share of the nova's.")]
    [SerializeField] private float shardShare = 0.75f;
    [SerializeField] private float shardRange = 3.5f;
    [SerializeField] private float shardSpeed = 10f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float FreezeSeconds(int level) => baseFreeze + freezePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Freeze", FreezeSeconds(level), FreezeSeconds(next), "0.0", " sec") +
               "\n" + Change("Radius", Radius(level), Radius(next), "0.0");
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        bool zero = IsEvolved(level);
        float radius = zero ? Radius(MaxLevel) * zeroRadius : Radius(level);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(point, radius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            HealthController target = targets[i];
            Vector2 at = target.transform.position;
            EnemyStatus.Of(target).Freeze(FreezeSeconds(level));
            AbilityUtil.Damage(target, Damage(level));
            if (zero && target.IsDead)
            {
                Shatter(at, Damage(level) * shardShare);
            }
        }

        if (novaFrames != null && novaFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(novaFrames, point, radius * 2f, novaFps);
        }
    }

    /// <summary>A frozen kill bursts into a ring of shards that pierce on into the enemies around it.</summary>
    private void Shatter(Vector2 at, float damage)
    {
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < shatterShards; i++)
        {
            float angle = (offset + i * 360f / shatterShards) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(at + dir * 0.2f, shardFrames);
            shard.Source = this;
            shard.Damage = damage;
            shard.HitRadius = 0.25f;
            shard.Lifetime = shardRange / shardSpeed;
            shard.Pierce = 2;
            shard.ImpactFrames = shardImpactFrames;
            shard.Launch(dir * shardSpeed);
        }
    }
}
