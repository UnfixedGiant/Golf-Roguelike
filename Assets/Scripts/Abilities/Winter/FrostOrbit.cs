using UnityEngine;

/// <summary>
/// Frost Orbit's ice crystals, added to the ball by FrostOrbitAbility: they chill what they touch.
/// Evolved (Crystal Bulwark), each one can also catch an enemy shot and fire it back as ice shards; it
/// breaks doing so, and grows back a little later.
/// </summary>
public class FrostOrbit : OrbitRing, IShotShield
{
    private const int ShardsPerShot = 3;
    private const float ShardFan = 14f;
    private const float ShardSpeed = 14f;
    private const float ShardSeconds = 1f;

    private float slow;
    private float chillSeconds;
    private float reach;
    private float shardDamage;
    private Sprite[] shardFrames;
    private Sprite[] shardImpact;

    protected override string RingName => "Frost Orbit";

    public Vector2 Centre => transform.position;
    public float Reach => Active && Ready > 0 ? reach : 0f;

    private void OnEnable() => ShotShields.Add(this);
    private void OnDisable() => ShotShields.Remove(this);

    public void SetChill(float slowAmount, float seconds)
    {
        slow = slowAmount;
        chillSeconds = seconds;
    }

    /// <summary>Catch enemy shots within <paramref name="catchRadius"/>. A used crystal grows back in <paramref name="regrow"/> seconds.</summary>
    public void SetBulwark(float catchRadius, float regrow, float damage, Sprite[] shards, Sprite[] impact)
    {
        reach = catchRadius;
        RegrowSeconds = regrow;
        shardDamage = damage;
        shardFrames = shards;
        shardImpact = impact;
    }

    public void Reflect(Vector2 at, Vector2 back, Sprite[] shotFrames)
    {
        Spend(1);
        SpriteFx.Spawn(shardImpact, at, 20f, AbilityUtil.FxSortingLayer, 5);
        for (int i = 0; i < ShardsPerShot; i++)
        {
            Vector2 way = Quaternion.Euler(0f, 0f, (i - (ShardsPerShot - 1) * 0.5f) * ShardFan) * back;
            StraightProjectile shard = BlessingProjectile.Spawn<StraightProjectile>(at, shardFrames);
            shard.Source = Source;
            shard.Damage = shardDamage;
            shard.Lifetime = ShardSeconds;
            shard.Pierce = 1;
            shard.ImpactFrames = shardImpact;
            shard.HitEffect = OnTouch;
            shard.Launch(way * ShardSpeed);
        }
    }

    protected override void OnTouch(HealthController enemy)
    {
        EnemyStatus.Of(enemy).Chill(slow, chillSeconds);
    }
}
