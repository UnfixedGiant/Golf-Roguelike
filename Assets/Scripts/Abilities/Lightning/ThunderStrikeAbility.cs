using System.Collections.Generic;
using UnityEngine;

/// <summary>Lightning: when the ball comes to rest, lightning strikes the nearest enemies.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Thunder Strike", fileName = "ThunderStrike")]
public class ThunderStrikeAbility : AbilityDefinition
{
    [Header("Thunder Strike")]
    [SerializeField] private Sprite[] zapFrames;
    [SerializeField] private float baseDamage = 12f;
    [SerializeField] private float damagePerLevel = 3f;
    [SerializeField] private float baseRange = 3f;
    [SerializeField] private float rangePerLevel = 0.4f;
    [Tooltip("A ball nudged to a stop twice in quick succession only strikes once.")]
    [SerializeField] private float cooldown = 0.75f;
    [SerializeField] private float shake = 0.2f;

    private readonly List<HealthController> targets = new List<HealthController>();

    // Odd levels after the first add a bolt; every level adds damage and range.
    public int Bolts(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Range(int level) => baseRange + rangePerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        string text = Change("Damage", Damage(level), Damage(level + 1)) +
                      "\n" + Change("Range", Range(level), Range(level + 1), "0.0");
        if (Bolts(level + 1) != Bolts(level))
        {
            text = Change("Bolts", Bolts(level), Bolts(level + 1)) + "\n" + text;
        }

        return text;
    }

    public override void OnBallStopped(BallAbilities owner, int level)
    {
        Vector2 centre = owner.Body.position;
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(centre, Range(level)));
        if (targets.Count == 0 || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        int bolts = Mathf.Min(Bolts(level), targets.Count);
        for (int i = 0; i < bolts; i++)
        {
            HealthController target = targets[i];
            Vector2 hit = target.transform.position;
            Vector2 sky = hit + new Vector2(Random.Range(-0.6f, 0.6f), 4f);
            LightningArc.Spawn(sky, hit, 0.25f);
            AbilityUtil.Damage(target, Damage(level), zapFrames);
        }

        GameFeel.Shake(shake);
    }
}
