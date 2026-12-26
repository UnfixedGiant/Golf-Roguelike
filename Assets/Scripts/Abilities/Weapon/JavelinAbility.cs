using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Weapon: every few seconds a javelin falls where the nearest enemy stands, hurting and slowing what is
/// under it.
/// Evolution, Phalanx: a row of javelins falls across the target, square to the line from the ball.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Javelin", fileName = "Javelin")]
public class JavelinAbility : AbilityDefinition
{
    [Header("Javelin")]
    [Tooltip("The shadow, the fall and the stuck javelin in one strip; it hits when Impact Frame shows.")]
    [SerializeField] private Sprite[] javelinFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float javelinFps = 17f;
    [SerializeField] private int impactFrame = 6;
    [SerializeField] private float baseDamage = 26f;
    [SerializeField] private float damagePerLevel = 11f;
    [SerializeField] private float baseInterval = 3.5f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [Tooltip("Javelins only fall while an enemy is this close.")]
    [SerializeField] private float range = 7f;
    [SerializeField] private float hitRadius = 0.8f;
    [Tooltip("How much speed a hit enemy loses (0.8 = 80%), and for how long.")]
    [SerializeField] private float slow = 0.8f;
    [SerializeField] private float slowSeconds = 1f;

    [Header("Evolution: Phalanx")]
    [Tooltip("Javelins either side of the middle one, a tile apart.")]
    [SerializeField] private int phalanxReach = 2;
    [SerializeField] private float phalanxDamage = 140f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Damage(int level) => IsEvolved(level) ? phalanxDamage : baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => baseInterval - intervalPerLevel * (Mathf.Min(level, MaxLevel) - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest) => Throw(owner, level, nearest);

    public override void SetOff(BallAbilities owner, int level, Vector2 launch)
    {
        HealthController target = AbilityUtil.NearestEnemy(owner.Body.position, range, null, true);
        if (target != null && owner.isActiveAndEnabled)
        {
            Throw(owner, level, target);
        }
    }

    private void Throw(BallAbilities owner, int level, HealthController target)
    {
        Vector2 at = target.transform.position;
        List<Vector2> spots = IsEvolved(level)
            ? ColdSnapAbility.SpotsAlong(at, Vector2.Perpendicular((at - owner.Body.position).normalized), phalanxReach)
            : new List<Vector2> { at };
        owner.StartCoroutine(Fall(owner.Ball, spots, Damage(level)));
    }

    private IEnumerator Fall(Ball ball, List<Vector2> spots, float damage)
    {
        foreach (Vector2 spot in spots)
        {
            SpriteFx.Spawn(javelinFrames, spot, javelinFps, AbilityUtil.FxSortingLayer, 4);
        }

        yield return new WaitForSeconds(impactFrame / javelinFps);
        if (ball != null && ball.IsFrozen && !ball.IsCarried)
        {
            yield break; // sunk or in the water: the fight is over
        }

        HashSet<HealthController> struck = new HashSet<HealthController>();
        foreach (Vector2 spot in spots)
        {
            // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
            targets.Clear();
            targets.AddRange(AbilityUtil.EnemiesInRadius(spot, hitRadius, null, true));
            foreach (HealthController enemy in targets)
            {
                if (struck.Add(enemy))
                {
                    EnemyStatus.Of(enemy).Hobble(slow, slowSeconds);
                    AbilityUtil.Damage(enemy, damage, impactFrames, source: this);
                }
            }
        }

        GameFeel.Shake(0.08f);
    }
}
