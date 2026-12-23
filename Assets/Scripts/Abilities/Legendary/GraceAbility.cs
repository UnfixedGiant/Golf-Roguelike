using UnityEngine;

/// <summary>Legendary Holy: healing past full HP becomes a shield, and the ball hits harder while it holds (GraceShield).</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Grace", fileName = "Grace")]
public class GraceAbility : LegendaryAbility
{
    [Header("Grace")]
    [SerializeField] private float maxShield = 40f;
    [Tooltip("What the ball's hits are multiplied by while the shield holds.")]
    [SerializeField] private float shieldedDamage = 1.5f;

    public override void OnLevelChanged(BallAbilities owner, int level) => owner.GetOrAdd<GraceShield>().MaxShield = maxShield;

    public override float BallHitMultiplier(BallAbilities owner, int level, HealthController enemy)
    {
        return owner.Health.Shield > 0f ? shieldedDamage : 1f;
    }
}
