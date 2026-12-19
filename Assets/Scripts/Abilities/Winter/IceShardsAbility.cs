using UnityEngine;

/// <summary>
/// Winter: every few seconds during a fight a ring of ice shards bursts out of the ball. Shards
/// pierce, and chill every enemy they cut.
/// Evolution, Glacier Burst: more shards that ricochet off walls and freeze what they cut.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Ice Shards", fileName = "IceShards")]
public class IceShardsAbility : AbilityDefinition
{
    [Header("Ice Shards")]
    [SerializeField] private Sprite[] shardFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private int baseShards = 6;
    [SerializeField] private int shardsPerLevel = 1;
    [SerializeField] private float baseDamage = 10f;
    [SerializeField] private float damagePerLevel = 3f;
    [SerializeField] private float baseInterval = 2.8f;
    [SerializeField] private float intervalPerLevel = 0.2f;
    [Tooltip("The burst only goes off while an enemy is this close.")]
    [SerializeField] private float triggerRange = 5f;
    [Tooltip("How far a shard flies.")]
    [SerializeField] private float range = 4.5f;
    [SerializeField] private float speed = 10f;
    [Tooltip("Enemies each shard cuts through before it breaks.")]
    [SerializeField] private int pierce = 2;
    [Tooltip("How much speed a cut enemy loses (0.4 = 40%), and for how long.")]
    [SerializeField] private float chillSlow = 0.4f;
    [SerializeField] private float chillSeconds = 1.5f;

    [Header("Evolution: Glacier Burst")]
    [SerializeField] private int extraShards = 2;
    [SerializeField] private int ricochets = 1;
    [SerializeField] private float freezeSeconds = 0.6f;

    public int Shards(int level) => baseShards + shardsPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        return Change("Shards", Shards(level), Shards(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 origin = owner.Body.position;
        // Line the ring up so one shard flies straight at the nearest enemy.
        Vector2 aim = (Vector2)nearest.transform.position - origin;
        float start = aim.sqrMagnitude > 0.0001f ? Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg : 0f;

        bool glacier = IsEvolved(level);
        float slow = chillSlow;
        float seconds = chillSeconds;
        float freeze = freezeSeconds;
        System.Action<HealthController> chill = glacier
            ? (System.Action<HealthController>)(enemy => EnemyStatus.Of(enemy).Freeze(freeze))
            : enemy => EnemyStatus.Of(enemy).Chill(slow, seconds);

        int count = Shards(level) + (glacier ? extraShards : 0);
        for (int i = 0; i < count; i++)
        {
            float angle = (start + i * 360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(origin + dir * 0.3f, shardFrames);
            shard.Damage = Damage(level);
            shard.HitRadius = 0.25f;
            shard.Lifetime = range / speed;
            shard.Pierce = pierce;
            shard.Bounces = glacier ? ricochets : 0;
            shard.ImpactFrames = impactFrames;
            shard.HitEffect = chill;
            shard.Launch(dir * speed);
        }

        GameFeel.Shake(0.06f);
    }
}
