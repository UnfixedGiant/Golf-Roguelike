using UnityEngine;

/// <summary>
/// Sanctuary's circles of light, added to the ball by SanctuaryAbility (see GroundCircles). They
/// burn the enemies inside, and heal the ball while it is in one during a fight. The ball heals at
/// most once per tick, however many circles it is in.
/// </summary>
public class SanctuaryZone : GroundCircles
{
    /// <summary>Circles only heal while an enemy is within this range of them.</summary>
    private const float HealEnemyRange = 8f;

    private float heal;
    private float nextHeal;

    protected override string CirclesName => "Sanctuary";

    public void Place(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickHeal, float tickSeconds)
    {
        heal = tickHeal;
        PlaceCircle(position, circleFrames, impact, circleRadius, duration, tickDamage, tickSeconds);
    }

    protected override void AfterTick(Vector2 centre, float radius)
    {
        // Heals only during a fight, so circles left behind between rooms aren't free healing.
        if (Health != null && Ball != null && !Ball.IsFrozen && Time.time >= nextHeal &&
            ((Vector2)transform.position - centre).sqrMagnitude <= radius * radius &&
            AbilityUtil.NearestEnemy(centre, HealEnemyRange) != null)
        {
            nextHeal = Time.time + Tick * 0.9f;
            Health.AddHealth(heal);
        }
    }
}
