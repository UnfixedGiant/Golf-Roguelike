using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire: enemies the player kills burst into flames a moment later, burning the enemies around
/// them. A burst can kill too, so packed rooms go up in a chain. Bloodthirst's counterpart.
/// Evolution, Wildfire: bigger bursts that leave everything they don't kill burning.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Combustion", fileName = "Combustion")]
public class CombustionAbility : AbilityDefinition
{
    [Header("Combustion")]
    [SerializeField] private Sprite[] explosionFrames;
    [SerializeField] private float explosionFps = 18f;
    [Tooltip("Drawn size of the blast as a multiple of its damage radius.")]
    [SerializeField] private float visualScale = 1.2f;
    [SerializeField] private float baseDamage = 14f;
    [SerializeField] private float damagePerLevel = 5f;
    [SerializeField] private float baseRadius = 1.4f;
    [SerializeField] private float radiusPerLevel = 0.12f;
    [Tooltip("Seconds between the kill and the burst, so chains read as a ripple.")]
    [SerializeField] private float delay = 0.12f;
    [SerializeField] private float shake = 0.1f;

    [Header("Evolution: Wildfire")]
    [SerializeField] private float wildfireRadius = 1.4f;
    [Tooltip("Burn damage per tick as a share of the burst damage.")]
    [SerializeField] private float burnShare = 0.4f;
    [SerializeField] private float burnSeconds = 3f;

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Radius", Radius(level), Radius(next), "0.0#");
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (enemy == null || owner.Ball == null || owner.Ball.IsFrozen || !owner.isActiveAndEnabled)
        {
            return;
        }

        bool wildfire = IsEvolved(level);
        float radius = wildfire ? Radius(MaxLevel) * wildfireRadius : Radius(level);
        owner.StartCoroutine(Burst(enemy.transform.position, Damage(level), radius, wildfire));
    }

    private IEnumerator Burst(Vector2 centre, float damage, float radius, bool burns)
    {
        yield return new WaitForSeconds(delay);

        if (explosionFrames != null && explosionFrames.Length > 0)
        {
            // The 16 px blast art is drawn smaller than the damage area (like Fire Explosion's 1.5x),
            // so its pixels stay close to the game's pixel size.
            AbilityUtil.SpawnSized(explosionFrames, centre, radius * visualScale, explosionFps);
        }

        // Copied, and kept per burst: a kill here sets off the next burst, which queries again.
        List<HealthController> targets = new List<HealthController>(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            AbilityUtil.Damage(targets[i], damage, source: this);
            if (burns && targets[i] != null && !targets[i].IsDead)
            {
                EnemyStatus.Of(targets[i]).Burn(damage * burnShare, burnSeconds, this);
            }
        }

        GameFeel.Shake(shake);
    }
}
