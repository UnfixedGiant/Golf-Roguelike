using UnityEngine;

/// <summary>
/// Weapon: the ball's hit sprays steel shards out behind the enemy, on along the ball's travel.
/// Evolution, Claymore: the shards fly all round and bounce off a wall.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Shrapnel", fileName = "Shrapnel")]
public class ShrapnelAbility : AbilityDefinition
{
    [Header("Shrapnel")]
    [SerializeField] private Sprite[] shardFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 10f;
    [SerializeField] private float damagePerLevel = 4f;
    [SerializeField] private float coneDegrees = 60f;
    [SerializeField] private float speed = 11f;
    [Tooltip("How far a shard flies.")]
    [SerializeField] private float range = 3.5f;
    [SerializeField] private float cooldown = 0.3f;

    [Header("Evolution: Claymore")]
    [SerializeField] private int claymoreShards = 10;
    [SerializeField] private float claymoreDamage = 45f;
    [SerializeField] private int claymoreBounces = 1;
    [SerializeField] private float claymoreRange = 5f;

    // Odd levels after the first add a shard.
    public int Shards(int level) => IsEvolved(level) ? claymoreShards : 3 + (level - 1) / 2;
    public float Damage(int level) => IsEvolved(level) ? claymoreDamage : baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next));
        return Shards(next) != Shards(level) ? Change("Shards", Shards(level), Shards(next)) + "\n" + text : text;
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        Vector2 along = owner.Body.velocity;
        if (along.sqrMagnitude < 0.0001f) // a lob that landed on it
        {
            along = (Vector2)enemy.transform.position - owner.Body.position;
        }

        Spray(enemy.transform.position, along, level, enemy);
    }

    public override void SetOff(BallAbilities owner, int level, Vector2 launch) => Spray(owner.Body.position, launch, level, null);

    private void Spray(Vector2 from, Vector2 along, int level, HealthController skip)
    {
        bool claymore = IsEvolved(level);
        float middle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
        int count = Shards(level);
        for (int i = 0; i < count; i++)
        {
            float angle = middle + (claymore ? i * 360f / count : coneDegrees * (i / (count - 1f) - 0.5f));
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(from, shardFrames);
            shard.Damage = Damage(level);
            shard.HitRadius = 0.25f;
            shard.Lifetime = (claymore ? claymoreRange : range) / speed;
            shard.Pierce = 1;
            shard.Bounces = claymore ? claymoreBounces : 0;
            shard.ImpactFrames = impactFrames;
            if (skip != null)
            {
                shard.Skip(skip);
            }

            shard.Launch(Geometry.Direction(angle * Mathf.Deg2Rad) * speed);
        }
    }
}
