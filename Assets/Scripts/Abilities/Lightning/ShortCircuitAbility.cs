using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: a slain enemy sends bolts to the enemies nearest it.
/// Evolution, Blackout: more and heavier bolts that stun.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Short Circuit", fileName = "ShortCircuit")]
public class ShortCircuitAbility : AbilityDefinition
{
    [Header("Short Circuit")]
    [SerializeField] private Sprite[] zapFrames;
    [SerializeField] private float baseDamage = 14f;
    [SerializeField] private float damagePerLevel = 5f;
    [Tooltip("Bolts at level 1; every second level adds one.")]
    [SerializeField] private int baseBolts = 2;
    [SerializeField] private float range = 4f;
    [Tooltip("Seconds between the kill and the bolts, so chains read as a ripple.")]
    [SerializeField] private float delay = 0.1f;

    [Header("Evolution: Blackout")]
    [SerializeField] private int blackoutBolts = 6;
    [SerializeField] private float blackoutDamage = 60f;
    [SerializeField] private float stunSeconds = 0.8f;

    public int Bolts(int level) => baseBolts + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next));
        return Bolts(next) != Bolts(level) ? Change("Bolts", Bolts(level), Bolts(next)) + "\n" + text : text;
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (enemy != null && owner.Ball != null && !owner.Ball.IsFrozen && owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(Discharge(enemy.transform.position, level));
        }
    }

    private IEnumerator Discharge(Vector2 from, int level)
    {
        yield return new WaitForSeconds(delay);

        bool blackout = IsEvolved(level);
        // Copied: a kill here sets off the next discharge, which queries again.
        List<HealthController> targets = new List<HealthController>(AbilityUtil.EnemiesInRadius(from, range, null, true));
        int bolts = Mathf.Min(blackout ? blackoutBolts : Bolts(level), targets.Count);
        for (int i = 0; i < bolts; i++)
        {
            HealthController target = targets[i];
            if (target == null || target.IsDead)
            {
                continue;
            }

            LightningArc.Spawn(from, target.transform.position);
            if (blackout)
            {
                EnemyStatus.Of(target).Daze(stunSeconds);
            }

            AbilityUtil.Damage(target, blackout ? blackoutDamage : Damage(level), zapFrames, source: this);
        }
    }
}
