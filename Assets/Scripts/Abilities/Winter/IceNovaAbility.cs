using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Winter: hitting an enemy sets off a blast of frost that damages and freezes every enemy
/// around it.
/// Evolution, Deep Freeze: what the blast freezes becomes a block of ice the ball can shoot like a puck. It
/// slides, bowls over other enemies, and shatters into shards on a wall.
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

    [Header("Evolution: Deep Freeze")]
    [SerializeField] private Sprite blockSprite;
    [Tooltip("Seconds a block stays frozen: long enough to line up the shot at it.")]
    [SerializeField] private float blockSeconds = 5f;
    [Tooltip("The block slides at this multiple of the ball's speed, but at least at Min Slide Speed.")]
    [SerializeField] private float slideSpeed = 1.25f;
    [SerializeField] private float minSlideSpeed = 9f;
    [SerializeField] private float slideSeconds = 1.2f;
    [Tooltip("Damage to each enemy the block bowls over, and to the one inside when it shatters.")]
    [SerializeField] private float blockDamage = 160f;
    [SerializeField] private Sprite[] shardFrames;
    [SerializeField] private Sprite[] shardImpactFrames;
    [SerializeField] private int shatterShards = 6;
    [SerializeField] private float shardDamage = 40f;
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
        bool deep = IsEvolved(level);
        if (deep && enemy.TryGetComponent(out EnemyStatus struck) && struck.IsIced)
        {
            Slide(enemy, struck, owner.Body.velocity);
            return;
        }

        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        float radius = Radius(Mathf.Min(level, MaxLevel));
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(point, radius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            HealthController target = targets[i];
            EnemyStatus.Of(target).Freeze(deep ? blockSeconds : FreezeSeconds(level));
            AbilityUtil.Damage(target, Damage(level));
            if (deep && !target.IsDead && !target.TryGetComponent(out BossBase _))
            {
                IceBlock.Encase(target, blockSprite);
            }
        }

        if (novaFrames != null && novaFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(novaFrames, point, radius * 2f, novaFps);
        }
    }

    /// <summary>
    /// The ball hit a frozen enemy: its block slides off the way the ball was going, through other enemies,
    /// until a wall shatters it. One that can't slide (planted, a boss, or killed by the hit) shatters here.
    /// </summary>
    private void Slide(HealthController enemy, EnemyStatus status, Vector2 ballVelocity)
    {
        float speed = Mathf.Max(minSlideSpeed, ballVelocity.magnitude * slideSpeed);
        if (EnemyShove.Push(enemy, ballVelocity, speed * slideSeconds, slideSeconds, blockDamage, this, shardImpactFrames,
                            true, Shatter))
        {
            status.Freeze(slideSeconds + 0.2f);
            return;
        }

        AbilityUtil.Damage(enemy, blockDamage);
        Shatter(enemy);
    }

    /// <summary>The block breaks into a ring of shards that pierce on into the enemies around it.</summary>
    private void Shatter(HealthController enemy)
    {
        Vector2 at = enemy.transform.position;
        if (!enemy.IsDead) // one that died frozen still counts as frozen (Frostbite)
        {
            EnemyStatus.Of(enemy).Thaw();
        }

        AbilityUtil.SpawnSized(shardImpactFrames, at, 1.6f, 16f);
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < shatterShards; i++)
        {
            float angle = (offset + i * 360f / shatterShards) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(at + dir * 0.2f, shardFrames);
            shard.Source = this;
            shard.Damage = shardDamage;
            shard.HitRadius = 0.25f;
            shard.Lifetime = shardRange / shardSpeed;
            shard.Pierce = 2;
            shard.ImpactFrames = shardImpactFrames;
            shard.Launch(dir * shardSpeed);
        }
    }
}
