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
    private float finaleDamage;
    private Sprite[] finaleFrames;
    private readonly System.Collections.Generic.List<HealthController> finaleHits = new System.Collections.Generic.List<HealthController>();

    protected override string CirclesName => "Sanctuary";

    public void Place(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickHeal, float tickSeconds)
    {
        heal = tickHeal;
        PlaceCircle(position, circleFrames, impact, circleRadius, duration, tickDamage, tickSeconds);
    }

    /// <summary>Each circle ends in a burst of holy light (Hallowed Ground). 0 damage turns it off.</summary>
    public void SetFinale(float damage, Sprite[] burstFrames)
    {
        finaleDamage = damage;
        finaleFrames = burstFrames;
    }

    protected override void OnCircleEnded(Vector2 centre, float radius)
    {
        if (finaleDamage <= 0f || Ball == null || Ball.IsFrozen)
        {
            return;
        }

        if (finaleFrames != null && finaleFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(finaleFrames, centre, radius * 2f, 18f);
        }

        finaleHits.Clear();
        finaleHits.AddRange(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        for (int i = 0; i < finaleHits.Count; i++)
        {
            AbilityUtil.Damage(finaleHits[i], finaleDamage, source: Source);
        }

        if (finaleHits.Count > 0)
        {
            GameFeel.Shake(0.12f);
        }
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
