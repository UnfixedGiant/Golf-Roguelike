using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holy: every few seconds during a fight, a pillar of light comes down on the toughest enemy near
/// the ball (the one with the most health left), and the light heals the ball a little.
/// Thunder Strike's counterpart: fewer, heavier blows aimed at the biggest threat.
/// Evolution, Judgement: a huge gavel slams down where the ball comes to rest (or is hit again), and the
/// further the shot rolled, the bigger the slam.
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
    [SerializeField] private Sprite[] gavelFrames;
    [Tooltip("Slam damage and radius after the shortest and the longest shot.")]
    [SerializeField] private Vector2 gavelDamage = new Vector2(90f, 230f);
    [SerializeField] private Vector2 gavelRadius = new Vector2(1.5f, 3.5f);
    [Tooltip("Tiles the ball must roll for the biggest slam (a full shot rolls about 21).")]
    [SerializeField] private float gavelFullRoll = 18f;

    private readonly List<HealthController> targets = new List<HealthController>();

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

    public override float TickInterval(int level) => IsEvolved(level) ? 0f : Interval(level);
    public override float TickRange(int level) => range;

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        if (IsEvolved(level))
        {
            Gavel gavel = owner.GetOrAdd<Gavel>();
            gavel.Frames = gavelFrames;
            gavel.DamageRange = gavelDamage;
            gavel.RadiusRange = gavelRadius;
            gavel.FullRoll = gavelFullRoll;
            gavel.Heal = Heal(level);
            gavel.Source = this;
        }
    }

    public override void OnBallStopped(BallAbilities owner, int level) => Slam(owner, level);
    public override void OnShot(BallAbilities owner, int level, Vector2 launch) => Slam(owner, level);

    private void Slam(BallAbilities owner, int level)
    {
        if (IsEvolved(level) && owner.isActiveAndEnabled)
        {
            owner.GetOrAdd<Gavel>().Slam();
        }
    }

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(owner.Body.position, TickRange(level), null, true));
        if (targets.Count == 0)
        {
            return;
        }

        // Toughest first: the most health left.
        targets.Sort((a, b) => b.CurrentHealth.CompareTo(a.CurrentHealth));

        float damage = Damage(level);
        int pillars = Mathf.Min(Pillars(level), targets.Count);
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
        }

        if (landed && owner.Health != null && !owner.Health.IsDead && owner.Ball != null && !owner.Ball.IsFrozen)
        {
            owner.Health.AddHealth(Heal(level));
        }

        GameFeel.Shake(shake);
    }
}
