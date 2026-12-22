using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: every few seconds during a fight a slow orb of lightning drifts out of the ball
/// towards the enemies, zapping everything near it as it goes.
/// Evolution, Static Mines: the orbs stick to the floor in the enemies' way, go off when one comes near,
/// and set each other off.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Ball Lightning", fileName = "BallLightning")]
public class BallLightningAbility : AbilityDefinition
{
    [Header("Ball Lightning")]
    [SerializeField] private Sprite[] orbFrames;
    [SerializeField] private Sprite[] zapFrames;
    [Tooltip("Damage per zap at level 1.")]
    [SerializeField] private float baseDamage = 9f;
    [SerializeField] private float damagePerLevel = 2.5f;
    [SerializeField] private float baseInterval = 3.5f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [SerializeField] private float baseLifetime = 3f;
    [SerializeField] private float lifetimePerLevel = 0.3f;
    [Tooltip("Orbs are only released while an enemy is this close.")]
    [SerializeField] private float triggerRange = 7f;
    [SerializeField] private float zapRadius = 2.2f;
    [SerializeField] private float zapInterval = 0.4f;
    [SerializeField] private float driftSpeed = 3f;
    [SerializeField] private float turnDegreesPerSecond = 140f;

    [Header("Evolution: Static Mines")]
    [Tooltip("Mines laid each time, each in the way of a different enemy.")]
    [SerializeField] private int minesPerDrop = 3;
    [SerializeField] private int maxMines = 12;
    [SerializeField] private float mineSeconds = 15f;
    [SerializeField] private float mineDamage = 50f;
    [SerializeField] private float mineTriggerRadius = 0.8f;
    [SerializeField] private float mineBlastRadius = 1.6f;
    [Tooltip("A mine sets off the others this close to it.")]
    [SerializeField] private float mineChainRange = 4f;

    // Odd levels after the first let each zap hit one more enemy.
    public int Targets(int level) => 2 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));
    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage",Damage(level), Damage(next), "0.#") +
                      "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
        if (Targets(next) != Targets(level))
        {
            text = Change("Targets", Targets(level), Targets(next)) + "\n" + text;
        }

        return text;
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 origin = owner.Body.position;
        if (IsEvolved(level))
        {
            LayMines(origin);
            return;
        }

        Vector2 dir = (Vector2)nearest.transform.position - origin;
        dir = dir.sqrMagnitude < 0.0001f ? Vector2.right : dir.normalized;
        BallLightningProjectile orb = BlessingProjectile.Spawn<BallLightningProjectile>(origin + dir * 0.3f, orbFrames, 10f);
        orb.Lifetime = Lifetime(level);
        orb.Spin = 0f;
        orb.ZapRadius = zapRadius;
        orb.ZapDamage = Damage(level);
        orb.ZapInterval = zapInterval;
        orb.ZapTargets = Targets(level);
        orb.ZapFrames = zapFrames;
        orb.Launch(dir, driftSpeed, turnDegreesPerSecond);
    }

    /// <summary>Mines go where enemies are about to walk: part of the way from each of the nearest ones to the ball.</summary>
    private void LayMines(Vector2 ball)
    {
        List<HealthController> targets = AbilityUtil.EnemiesInRadius(ball, triggerRange, null, true);
        for (int i = 0; i < minesPerDrop && StaticMine.Count < maxMines && targets.Count > 0; i++)
        {
            Vector2 at = Vector2.Lerp(targets[i % targets.Count].transform.position, ball, Random.Range(0.25f, 0.75f));
            StaticMine mine = BlessingProjectile.Spawn<StaticMine>(at, orbFrames, 10f);
            mine.Lifetime = mineSeconds;
            mine.BlastDamage = mineDamage;
            mine.TriggerRadius = mineTriggerRadius;
            mine.BlastRadius = mineBlastRadius;
            mine.ChainRange = mineChainRange;
            mine.BlastFrames = zapFrames;
        }
    }
}
