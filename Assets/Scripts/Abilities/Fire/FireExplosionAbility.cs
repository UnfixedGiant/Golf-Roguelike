using UnityEngine;

/// <summary>Fire: hitting a wall hard enough sets off an explosion that damages enemies.</summary>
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

        GameObject explosion = Instantiate(explosionPrefab, point, Quaternion.identity);
        explosion.transform.localScale = explosionPrefab.transform.localScale * (1f + sizePerLevel * (level - 1));
        if (explosion.TryGetComponent(out ExplosionDmg damage))
        {
            damage.SetDamage(Damage(level));
        }

        Destroy(explosion, lifetime);
    }
}
