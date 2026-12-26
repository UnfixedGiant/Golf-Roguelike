using UnityEngine;

/// <summary>
/// Void: every few seconds during a fight a slow dark orb homes in on an enemy and marks it.
/// Evolution, Devourer: the orb passes through enemy after enemy, growing bigger and stronger with each.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Dark Matter", fileName = "DarkMatter")]
public class DarkMatterAbility : AbilityDefinition
{
    [Header("Dark Matter")]
    [SerializeField] private Sprite[] orbFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private Sprite[] sigilFrames;
    [SerializeField] private float baseDamage = 24f;
    [SerializeField] private float damagePerLevel = 14f;
    [SerializeField] private float baseInterval = 2.8f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [Tooltip("Orbs are only thrown while an enemy is this close.")]
    [SerializeField] private float range = 7f;
    [SerializeField] private float speed = 4f;
    [SerializeField] private float turnDegreesPerSecond = 220f;
    [SerializeField] private float lifetime = 3f;
    [SerializeField] private float hitRadius = 0.35f;

    [Header("Evolution: Devourer")]
    [SerializeField] private float devourerDamage = 60f;
    [SerializeField] private int devourerTargets = 6;
    [Tooltip("Size and damage gained with each enemy, as a share of what it started with.")]
    [SerializeField] private float devourerGrowth = 0.2f;
    [SerializeField] private float devourerLifetime = 6f;
    [SerializeField] private float devourerInterval = 3f;

    public float Damage(int level) => IsEvolved(level) ? devourerDamage : baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => baseInterval - intervalPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0#", " sec");
    }

    public override float TickInterval(int level) => IsEvolved(level) ? devourerInterval : Interval(level);
    public override float TickRange(int level) => range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        bool devourer = IsEvolved(level);
        Vector2 origin = owner.Body.position;
        Vector2 way = ((Vector2)nearest.transform.position - origin).normalized;
        HomingProjectile orb = BlessingProjectile.Spawn<HomingProjectile>(origin + way * 0.3f, orbFrames, 8f);
        orb.Damage = Damage(level);
        orb.HitRadius = hitRadius;
        orb.Lifetime = devourer ? devourerLifetime : lifetime;
        orb.Pierce = devourer ? devourerTargets : 1;
        orb.Owner = owner.Ball;
        orb.ImpactFrames = impactFrames;
        if (devourer)
        {
            orb.SeeksFresh = true;
            orb.RehitDelay = float.PositiveInfinity;
        }

        Vector3 size = orb.transform.localScale;
        float damage = orb.Damage;
        int eaten = 0;
        orb.HitEffect = enemy =>
        {
            EnemyStatus.Of(enemy).Mark(EnemyStatus.BaseMark, EnemyStatus.BaseMarkSeconds, this, sigilFrames);
            if (devourer)
            {
                float grown = 1f + devourerGrowth * ++eaten;
                orb.Damage = damage * grown;
                orb.HitRadius = hitRadius * grown;
                orb.transform.localScale = size * grown;
            }
        };
        orb.Launch(way, speed, turnDegreesPerSecond, nearest);
    }
}
