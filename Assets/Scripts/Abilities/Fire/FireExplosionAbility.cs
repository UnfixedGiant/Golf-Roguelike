using System.Collections;
using UnityEngine;

/// <summary>
/// Fire: hitting a wall hard enough sets off an explosion that damages enemies.
/// Evolution, Inferno: bigger blasts that set enemies burning, and a line of aftershocks that
/// ripples out from the wall into the room.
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

    [Header("Evolution: Inferno")]
    [Tooltip("Blast size as a multiple of the level 5 blast.")]
    [SerializeField] private float infernoSize = 1.35f;
    [SerializeField] private int aftershocks = 3;
    [Tooltip("Distance between aftershocks, out from the wall.")]
    [SerializeField] private float aftershockSpacing = 1.1f;
    [SerializeField] private float aftershockDelay = 0.12f;
    [Tooltip("Aftershock damage and size as a share of the main blast.")]
    [SerializeField] private float aftershockShare = 0.9f;
    [Tooltip("Burn damage per tick as a share of the blast damage.")]
    [SerializeField] private float burnShare = 0.2f;
    [SerializeField] private float burnSeconds = 3f;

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

        if (!IsEvolved(level))
        {
            Blast(point, Size(level), Damage(level), false);
            return;
        }

        float size = Size(MaxLevel) * infernoSize;
        float damage = Damage(level);
        Blast(point, size, damage, true);

        // The ball's centre sits off the wall along its normal, so this points back into the room.
        Vector2 into = owner.Body.position - point;
        if (into.sqrMagnitude < 0.0001f)
        {
            into = -owner.Body.velocity;
        }

        if (owner.isActiveAndEnabled && into.sqrMagnitude > 0.0001f)
        {
            owner.StartCoroutine(Aftershocks(point, into.normalized, size * aftershockShare, damage * aftershockShare));
        }
    }

    private float Size(int level) => 1f + sizePerLevel * (level - 1);

    private void Blast(Vector2 point, float size, float damage, bool burns)
    {
        GameObject explosion = Instantiate(explosionPrefab, point, Quaternion.identity);
        explosion.transform.localScale = explosionPrefab.transform.localScale * size;
        if (explosion.TryGetComponent(out ExplosionDmg blast))
        {
            blast.SetDamage(damage, this);
            if (burns)
            {
                float burn = damage * burnShare;
                blast.HitEffect = enemy => EnemyStatus.Of(enemy).Burn(burn, burnSeconds, this);
            }
        }

        Destroy(explosion, lifetime);
    }

    private IEnumerator Aftershocks(Vector2 wall, Vector2 into, float size, float damage)
    {
        for (int i = 1; i <= aftershocks; i++)
        {
            yield return new WaitForSeconds(aftershockDelay);
            Vector2 at = wall + into * (aftershockSpacing * i);
            if (!AbilityUtil.HasLineOfSight(wall, at))
            {
                yield break; // the room ends here
            }

            Blast(at, size, damage, true);
            GameFeel.Shake(0.08f);
        }
    }
}
