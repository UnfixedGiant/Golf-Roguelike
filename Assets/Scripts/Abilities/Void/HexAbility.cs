using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Void: every few seconds it marks the toughest enemy near the ball, so everything hurts it more. It deals
/// no damage itself: the run stats credit it with the extra its marks add.
/// Evolution, Doom: two marks at a time, and a marked enemy's mark jumps to the nearest enemy when it dies.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Hex", fileName = "Hex")]
public class HexAbility : AbilityDefinition
{
    [Header("Hex")]
    [SerializeField] private Sprite[] castFrames;
    [SerializeField] private Sprite[] sigilFrames;
    [SerializeField] private float baseInterval = 5f;
    [SerializeField] private float intervalPerLevel = 0.5f;
    [Tooltip("Extra damage a marked enemy takes (0.25 = +25%).")]
    [SerializeField] private float baseBonus = 0.25f;
    [SerializeField] private float bonusPerLevel = 0.0625f;
    [SerializeField] private float markSeconds = 4f;
    [SerializeField] private float range = 6f;
    [SerializeField] private float castSize = 1.4f;

    [Header("Evolution: Doom")]
    [SerializeField] private int doomTargets = 2;
    [Tooltip("How far a dead enemy's mark can jump.")]
    [SerializeField] private float jumpRange = 6f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Interval(int level) => baseInterval - intervalPerLevel * (Mathf.Min(level, MaxLevel) - 1);
    public float Bonus(int level) => baseBonus + bonusPerLevel * (Mathf.Min(level, MaxLevel) - 1);

    /// <summary>Rare and Epic cards make the mark stronger.</summary>
    public override string BonusNoun => "mark";

    protected override string UpgradeText(int level, int next)
    {
        return Change("Mark", Bonus(level) * 100f, Bonus(next) * 100f, "0", "%") +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(owner.Body.position, range, null, true));
        targets.Sort((a, b) => b.CurrentHealth.CompareTo(a.CurrentHealth)); // toughest first
        int count = Mathf.Min(IsEvolved(level) ? doomTargets : 1, targets.Count);
        for (int i = 0; i < count; i++)
        {
            Cast(targets[i], level);
        }
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (!IsEvolved(level) || enemy == null || !enemy.TryGetComponent(out EnemyStatus status) || status.MarkedBy != this)
        {
            return;
        }

        Vector2 from = enemy.transform.position;
        // Nearest first, passing over any it has already marked.
        HealthController next = AbilityUtil.EnemiesInRadius(from, jumpRange, enemy, true)
            .Find(e => !e.TryGetComponent(out EnemyStatus other) || other.MarkedBy != this);
        if (next != null)
        {
            Cast(next, level);
        }
    }

    private void Cast(HealthController target, int level)
    {
        AbilityUtil.SpawnSized(castFrames, target.transform.position, castSize, 18f);
        EnemyStatus.Of(target).Mark(Bonus(level) * RunState.BlessingDamageMultiplier(this), markSeconds, this, sigilFrames);
    }
}
