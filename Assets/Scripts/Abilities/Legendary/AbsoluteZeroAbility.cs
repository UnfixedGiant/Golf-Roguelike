using UnityEngine;

/// <summary>
/// Legendary Winter: all Winter hits chill, an enemy that stays chilled freezes solid, and frozen enemies take
/// double damage. Bosses can't be frozen: a cold one takes more damage instead. EnemyStatus does the counting.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Absolute Zero", fileName = "AbsoluteZero")]
public class AbsoluteZeroAbility : LegendaryAbility
{
    [Header("Absolute Zero")]
    [SerializeField] private float chillSlow = 0.3f;
    [SerializeField] private float chillSeconds = 2.5f;
    [Tooltip("Seconds an enemy has to stay chilled before it freezes, and how long that lasts.")]
    [SerializeField] private float freezeAfter = 2f;
    [SerializeField] private float freezeSeconds = 2f;
    [SerializeField] private float frozenDamageTaken = 2f;
    [SerializeField] private float coldBossDamageTaken = 1.5f;

    public float FreezeAfter => freezeAfter;
    public float FreezeSeconds => freezeSeconds;
    public float FrozenDamageTaken => frozenDamageTaken;
    public float ColdBossDamageTaken => coldBossDamageTaken;

    public override void OnBlessingHit(BallAbilities owner, int level, HealthController enemy, AbilityDefinition source)
    {
        if (source.Element == BlessingElement.Winter)
        {
            EnemyStatus.Of(enemy).Chill(chillSlow, chillSeconds);
        }
    }
}
