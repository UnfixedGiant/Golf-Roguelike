using UnityEngine;

/// <summary>
/// Winter: every few seconds during a fight a ring of ice shards bursts out of the ball. Shards
/// pierce, and chill every enemy they cut.
/// Evolution, Hailshot: the shards hover round the ball as a crown, and every shot fires them ahead in a
/// cone along the aim line.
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

    [Header("Evolution: Hailshot")]
    [SerializeField] private int crownShards = 12;
    [SerializeField] private float crownRadius = 0.75f;
    [SerializeField] private float crownDegreesPerSecond = 90f;
    [Tooltip("Seconds each fired shard takes to grow back.")]
    [SerializeField] private float regrowSeconds = 0.12f;
    [SerializeField] private float coneDegrees = 50f;
    [SerializeField] private float hailDamage = 30f;
    [Tooltip("Faster than a full shot (14), so the hail lands ahead of the ball.")]
    [SerializeField] private float hailSpeed = 20f;
    [SerializeField] private float hailRange = 9f;

    public int Shards(int level) => baseShards + shardsPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        return Change("Shards", Shards(level), Shards(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => IsEvolved(level) ? 0f : Interval(level);
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        // Line the ring up so one shard flies straight at the nearest enemy.
        int count = Shards(level);
        Volley(owner.Body.position, (Vector2)nearest.transform.position - owner.Body.position, count, 360f / count,
               Damage(level), speed, range);
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        if (IsEvolved(level))
        {
            owner.GetOrAdd<HailCrown>().Configure(shardFrames, crownShards, crownRadius, crownDegreesPerSecond, regrowSeconds);
        }
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        int count = IsEvolved(level) ? owner.GetOrAdd<HailCrown>().Fire() : 0;
        if (count > 0)
        {
            float step = coneDegrees / crownShards;
            Vector2 first = Quaternion.Euler(0f, 0f, -step * (count - 1) * 0.5f) * launch;
            Volley(owner.Body.position, first, count, step, hailDamage, hailSpeed, hailRange);
        }
    }

    /// <summary>Shards from <paramref name="origin"/>, the first along <paramref name="aim"/> and the rest a step further round each.</summary>
    private void Volley(Vector2 origin, Vector2 aim, int count, float stepDegrees, float damage, float shardSpeed, float shardRange)
    {
        float start = aim.sqrMagnitude > 0.0001f ? Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg : 0f;
        for (int i = 0; i < count; i++)
        {
            float angle = (start + i * stepDegrees) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(origin + dir * 0.3f, shardFrames);
            shard.Damage = damage;
            shard.HitRadius = 0.25f;
            shard.Lifetime = shardRange / shardSpeed;
            shard.Pierce = pierce;
            shard.ImpactFrames = impactFrames;
            shard.HitEffect = enemy => EnemyStatus.Of(enemy).Chill(chillSlow, chillSeconds);
            shard.Launch(dir * shardSpeed);
        }

        GameFeel.Shake(0.06f);
    }
}
