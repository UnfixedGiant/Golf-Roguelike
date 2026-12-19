using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: every few seconds during a fight, lightning strikes the enemies nearest the ball.
/// Each bolt also shocks the enemies standing around the one it hits.
/// (It used to strike when the ball came to rest; a timer makes it reliable while rolling.)
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Thunder Strike", fileName = "ThunderStrike")]
public class ThunderStrikeAbility : AbilityDefinition
{
    [Header("Thunder Strike")]
    [SerializeField] private Sprite[] zapFrames;
    [SerializeField] private float baseDamage = 22f;
    [SerializeField] private float damagePerLevel = 5f;
    [Tooltip("Enemies within this range of the ball can be struck.")]
    [SerializeField] private float range = 4.5f;
    [SerializeField] private float baseInterval = 3f;
    [SerializeField] private float intervalPerLevel = 0.25f;
    [Tooltip("Enemies this close to a struck enemy are shocked too.")]
    [SerializeField] private float splashRadius = 1.2f;
    [Tooltip("Shock damage as a share of the bolt's damage (0.5 = half).")]
    [SerializeField] private float splashFraction = 0.5f;
    [SerializeField] private float shake = 0.2f;

    private readonly List<HealthController> targets = new List<HealthController>();
    private readonly List<HealthController> splash = new List<HealthController>();

    // Odd levels after the first add a bolt.
    public int Bolts(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level)
    {
        string text = Change("Damage", Damage(level), Damage(level + 1)) +
                      "\n" + Change("Every", Interval(level), Interval(level + 1), "0.0#", " sec");
        if (Bolts(level + 1) != Bolts(level))
        {
            text = Change("Bolts", Bolts(level), Bolts(level + 1)) + "\n" + text;
        }

        return text;
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(owner.Body.position, range, null, true));
        if (targets.Count == 0)
        {
            return;
        }

        float damage = Damage(level);
        int bolts = Mathf.Min(Bolts(level), targets.Count);
        for (int i = 0; i < bolts; i++)
        {
            HealthController target = targets[i];
            if (target == null || target.IsDead) // an earlier bolt's shock may have killed it
            {
                continue;
            }

            Vector2 hit = target.transform.position;
            Vector2 sky = hit + new Vector2(Random.Range(-0.6f, 0.6f), 4f);
            LightningArc.Spawn(sky, hit, 0.25f);
            AbilityUtil.Damage(target, damage, zapFrames);

            splash.Clear();
            splash.AddRange(AbilityUtil.EnemiesInRadius(hit, splashRadius, target, true));
            for (int s = 0; s < splash.Count; s++)
            {
                LightningArc.Spawn(hit, splash[s].transform.position, 0.15f);
                AbilityUtil.Damage(splash[s], damage * splashFraction, zapFrames);
            }
        }

        GameFeel.Shake(shake);
    }
}
