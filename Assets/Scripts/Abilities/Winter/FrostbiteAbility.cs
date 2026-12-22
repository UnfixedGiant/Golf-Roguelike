using System.Collections;
using UnityEngine;

/// <summary>
/// Winter: the ball's hits chill, and a chilled or frozen enemy that dies shatters into a ring of ice
/// shards that chill what they cut. Any chill or freeze counts, so it pairs with every other Winter
/// blessing. Combustion's counterpart.
/// Evolution, Shatter: the shards freeze, and an enemy that dies frozen shatters twice.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Frostbite", fileName = "Frostbite")]
public class FrostbiteAbility : AbilityDefinition
{
    [Header("Frostbite")]
    [SerializeField] private Sprite[] shardFrames;
    [Tooltip("Where a shard lands, and drawn bigger where the enemy shatters.")]
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float burstSize = 1.8f;
    [SerializeField] private int baseShards = 4;
    [SerializeField] private int shardsPerLevel = 1;
    [SerializeField] private float baseDamage = 8f;
    [SerializeField] private float damagePerLevel = 3f;
    [Tooltip("How far a shard flies.")]
    [SerializeField] private float range = 3.5f;
    [SerializeField] private float speed = 10f;
    [Tooltip("How much speed a chilled enemy loses (0.35 = 35%), and for how long.")]
    [SerializeField] private float chillSlow = 0.35f;
    [SerializeField] private float chillSeconds = 1.5f;
    [Tooltip("The ball's own chill lasts longer: it has to outlive the wait for the next shot.")]
    [SerializeField] private float hitChillSeconds = 4f;

    [Header("Evolution: Shatter")]
    [SerializeField] private float freezeSeconds = 0.8f;
    [SerializeField] private float secondBurstDelay = 0.15f;

    public int Shards(int level) => baseShards + shardsPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Shards", Shards(level), Shards(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next));
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!enemy.IsDead)
        {
            EnemyStatus.Of(enemy).Chill(chillSlow, hitChillSeconds);
        }
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (enemy == null || !enemy.TryGetComponent(out EnemyStatus status) || !status.IsCold ||
            owner.Ball == null || owner.Ball.IsFrozen || !owner.isActiveAndEnabled)
        {
            return;
        }

        Vector2 at = enemy.transform.position;
        float offset = Random.Range(0f, 360f);
        Burst(at, level, offset);
        if (IsEvolved(level) && status.IsIced)
        {
            owner.StartCoroutine(SecondBurst(at, level, offset + 180f / Shards(level)));
        }
    }

    private IEnumerator SecondBurst(Vector2 at, int level, float offset)
    {
        yield return new WaitForSeconds(secondBurstDelay);
        Burst(at, level, offset);
    }

    private void Burst(Vector2 at, int level, float offset)
    {
        bool shatter = IsEvolved(level);
        AbilityUtil.SpawnSized(impactFrames, at, burstSize, 16f);
        int count = Shards(level);
        for (int i = 0; i < count; i++)
        {
            float angle = (offset + i * 360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(at + dir * 0.2f, shardFrames);
            shard.Source = this;
            shard.Damage = Damage(level);
            shard.HitRadius = 0.25f;
            shard.Lifetime = range / speed;
            shard.Pierce = 1;
            shard.ImpactFrames = impactFrames;
            shard.HitEffect = enemy =>
            {
                if (shatter)
                {
                    EnemyStatus.Of(enemy).Freeze(freezeSeconds);
                }
                else
                {
                    EnemyStatus.Of(enemy).Chill(chillSlow, chillSeconds);
                }
            };
            shard.Launch(dir * speed);
        }

        GameFeel.Shake(0.06f);
    }
}
