using UnityEngine;

/// <summary>
/// Fire: hitting a wall hard enough sets off an explosion that damages enemies.
/// Evolution, Molten Walls: each hit also makes that stretch of wall red-hot for a while. Enemies that
/// touch it burn, and bouncing off it again sets off a double-size blast.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Fire Explosion", fileName = "FireExplosion")]
public class FireExplosionAbility : AbilityDefinition
{
    [Header("Fire Explosion")]
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private float baseDamage = 20f;
    [SerializeField] private float damagePerLevel = 6f;
    [Tooltip("Each level past the first makes the blast this much bigger (0.1 = 10%).")]
    [SerializeField] private float sizePerLevel = 0.1f;
    [Tooltip("The ball must hit the wall at least this fast.")]
    [SerializeField] private float minImpactSpeed = 2f;
    [Tooltip("Stops a ball scraping along a wall from setting off a string of blasts.")]
    [SerializeField] private float cooldown = 0.15f;
    [SerializeField] private float lifetime = 0.5f;

    [Header("Evolution: Molten Walls")]
    [SerializeField] private Sprite[] hotWallFrames;
    [Tooltip("Tiles of wall heated either side of the hit, and for how long.")]
    [SerializeField] private int hotReach = 1;
    [SerializeField] private float hotSeconds = 5f;
    [Tooltip("Burn damage per tick (EnemyStatus.BurnTick) to an enemy that touches a hot wall, and how long it burns.")]
    [SerializeField] private float hotDamage = 45f;
    [SerializeField] private float hotBurnSeconds = 1.5f;
    [Tooltip("Blast size and damage when the ball bounces off a wall that's already hot.")]
    [SerializeField] private float hotBlastSize = 2f;
    [SerializeField] private float hotBlastDamage = 2f;

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) + $"\nBlast +{sizePerLevel * 100f * (next - level):0}% size";
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        if (explosionPrefab == null || impactSpeed < minImpactSpeed || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        float size = Size(Mathf.Min(level, MaxLevel));
        float damage = Damage(level);
        // The ball's centre sits off the wall along its normal, so this points back into the room.
        Vector2 into = (owner.Body.position - point).normalized;
        if (IsEvolved(level) && into != Vector2.zero
            && owner.GetOrAdd<HotWalls>().Heat(point, into, hotReach, hotWallFrames, hotSeconds, hotDamage, hotBurnSeconds))
        {
            size *= hotBlastSize;
            damage *= hotBlastDamage;
            GameFeel.Shake(0.2f);
        }

        GameObject explosion = Instantiate(explosionPrefab, point, Quaternion.identity);
        explosion.transform.localScale = explosionPrefab.transform.localScale * size;
        if (explosion.TryGetComponent(out ExplosionDmg blast))
        {
            blast.SetDamage(damage, this);
        }

        // The prefab's trigger is 1.5 across before its scale.
        AbilityUtil.ReportFireBlast(point, explosion.transform.localScale.x * 0.75f);
        Destroy(explosion, lifetime);
    }

    private float Size(int level) => 1f + sizePerLevel * (level - 1);
}
