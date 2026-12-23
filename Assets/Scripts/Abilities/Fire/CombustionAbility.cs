using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire: enemies the player kills burst into flames a moment later, burning the enemies around
/// them. A burst can kill too, so packed rooms go up in a chain.
/// Evolution, Wildfire: fire spreads like a contagion. The ball's hits and the bursts set enemies alight,
/// burning enemies set light to anyone near them, and one that dies burning bursts bigger.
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
    [Tooltip("Blast size of an enemy that dies burning, as a multiple of the level 5 blast.")]
    [SerializeField] private float wildfireRadius = 1.4f;
    [Tooltip("Burn damage per tick (EnemyStatus.BurnTick), and how long it lasts.")]
    [SerializeField] private float burnDamage = 12f;
    [SerializeField] private float burnSeconds = 3f;
    [Tooltip("Fire jumps to enemies this close to a burning one, this often.")]
    [SerializeField] private float spreadRadius = 1f;
    [SerializeField] private float spreadEvery = 1f;
    [Tooltip("The fire spreads while an enemy is this close to the ball.")]
    [SerializeField] private float spreadRange = 14f;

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
        float radius = Radius(Mathf.Min(level, MaxLevel));
        if (wildfire && enemy.TryGetComponent(out EnemyStatus status) && status.IsBurning)
        {
            radius *= wildfireRadius;
        }

        owner.StartCoroutine(Burst(enemy.transform.position, Damage(level), radius, wildfire));
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (IsEvolved(level))
        {
            Ignite(enemy);
        }
    }

    public override float TickInterval(int level) => IsEvolved(level) ? spreadEvery : 0f;
    public override float TickRange(int level) => spreadRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        // Every fire there is now spreads one step, whichever blessing lit it.
        List<HealthController> burning = AbilityUtil.EnemiesInRadius(owner.Body.position, spreadRange).FindAll(
            enemy => enemy.TryGetComponent(out EnemyStatus status) && status.IsBurning);
        foreach (HealthController enemy in burning)
        {
            foreach (HealthController near in AbilityUtil.EnemiesInRadius(enemy.transform.position, spreadRadius, enemy, true))
            {
                Ignite(near);
            }
        }
    }

    private void Ignite(HealthController enemy)
    {
        if (enemy != null && !enemy.IsDead)
        {
            EnemyStatus.Of(enemy).Burn(burnDamage, burnSeconds, this);
        }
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

        AbilityUtil.ReportFireBlast(centre, radius);

        // Copied, and kept per burst: a kill here sets off the next burst, which queries again.
        List<HealthController> targets = new List<HealthController>(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        for (int i = 0; i < targets.Count; i++)
        {
            AbilityUtil.Damage(targets[i], damage, source: this);
            if (burns)
            {
                Ignite(targets[i]);
            }
        }

        GameFeel.Shake(shake);
    }
}
