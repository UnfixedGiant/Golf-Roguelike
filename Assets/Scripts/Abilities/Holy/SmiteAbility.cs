using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holy: every few seconds during a fight, a pillar of light comes down on the toughest enemy near
/// the ball (the one with the most health left), and the light heals the ball a little.
/// Thunder Strike's counterpart: fewer, heavier blows aimed at the biggest threat.
/// Evolution, Judgement: a pillar on every enemy in a wider range, and each one's light sears the
/// enemies around it.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Smite", fileName = "Smite")]
public class SmiteAbility : AbilityDefinition
{
    [Header("Smite")]
    [Tooltip("The pillar of light, drawn standing on the enemy.")]
    [SerializeField] private Sprite[] beamFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float beamFps = 16f;
    [SerializeField] private float impactSize = 1.4f;
    [SerializeField] private float baseDamage = 28f;
    [SerializeField] private float damagePerLevel = 7f;
    [Tooltip("Enemies within this range of the ball can be smitten.")]
    [SerializeField] private float range = 5f;
    [SerializeField] private float baseInterval = 3.6f;
    [SerializeField] private float intervalPerLevel = 0.25f;
    [Tooltip("HP the ball regains each time Smite lands.")]
    [SerializeField] private float baseHeal = 2f;
    [SerializeField] private float healPerLevel = 0.5f;
    [SerializeField] private float shake = 0.15f;

    [Header("Evolution: Judgement")]
    [SerializeField] private float judgementRangeBonus = 1.5f;
    [SerializeField] private int maxJudgementPillars = 3;
    [SerializeField] private float searRadius = 1.3f;
    [Tooltip("Sear damage as a share of the pillar's.")]
    [SerializeField] private float searShare = 0.25f;

    private readonly List<HealthController> targets = new List<HealthController>();
    private readonly List<HealthController> seared = new List<HealthController>();

    // Odd levels after the first add a pillar (on the next toughest enemy).
    public int Pillars(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));
    public float Heal(int level) => baseHeal + healPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next)) +
                      "\n" + Change("Every", Interval(level), Interval(next), "0.0#", " sec");
        if (Pillars(next) != Pillars(level))
        {
            text = Change("Pillars", Pillars(level), Pillars(next)) + "\n" + text;
        }

        return text;
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => IsEvolved(level) ? range + judgementRangeBonus : range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        targets.Clear();
        bool judgement = IsEvolved(level);
        targets.AddRange(AbilityUtil.EnemiesInRadius(owner.Body.position, TickRange(level), null, true));
        if (targets.Count == 0)
        {
            return;
        }

        // Toughest first: the most health left.
        targets.Sort((a, b) => b.CurrentHealth.CompareTo(a.CurrentHealth));

        float damage = Damage(level);
        int pillars = Mathf.Min(judgement ? maxJudgementPillars : Pillars(level), targets.Count);
        bool landed = false;
        for (int i = 0; i < pillars; i++)
        {
            HealthController target = targets[i];
            if (target == null || target.IsDead)
            {
                continue;
            }

            Vector2 hit = target.transform.position;
            SpriteFx.Spawn(beamFrames, hit, beamFps, AbilityUtil.FxSortingLayer, 6);
            if (impactFrames != null && impactFrames.Length > 0)
            {
                AbilityUtil.SpawnSized(impactFrames, hit, impactSize, 18f);
            }

            landed |= AbilityUtil.Damage(target, damage);
            if (judgement)
            {
                seared.Clear();
                seared.AddRange(AbilityUtil.EnemiesInRadius(hit, searRadius, target, true));
                for (int s = 0; s < seared.Count; s++)
                {
                    AbilityUtil.Damage(seared[s], damage * searShare, impactFrames);
                }
            }
        }

        if (landed && owner.Health != null && !owner.Health.IsDead && owner.Ball != null && !owner.Ball.IsFrozen)
        {
            owner.Health.AddHealth(Heal(level));
        }

        GameFeel.Shake(shake);
    }
}
