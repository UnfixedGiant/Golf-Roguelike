using UnityEngine;

/// <summary>
/// Legendary Fire: all Fire damage sets enemies burning. While it's owned no burn goes out, and its own stack
/// (EnemyStatus.Burn).
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Eternal Flame", fileName = "EternalFlame")]
public class EternalFlameAbility : LegendaryAbility
{
    public const int MaxStacks = 5;

    [Header("Eternal Flame")]
    [Tooltip("Damage every half second, for each stack.")]
    [SerializeField] private float burnDamage = 5f;

    public override void OnBlessingHit(BallAbilities owner, int level, HealthController enemy, AbilityDefinition source)
    {
        if (source.Element == BlessingElement.Fire)
        {
            EnemyStatus.Of(enemy).Burn(burnDamage, Mathf.Infinity, this);
        }
    }
}
