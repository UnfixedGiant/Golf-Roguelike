using UnityEngine;

/// <summary>
/// Blizzard's snowstorms, added to the ball by BlizzardAbility (see GroundCircles): enemies inside
/// are chilled hard and take damage on every tick.
/// </summary>
public class BlizzardZone : GroundCircles
{
    private float slow;
    private float chillSeconds;

    protected override string CirclesName => "Blizzard";

    public void Place(Vector2 position, Sprite[] stormFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickSeconds, float slowAmount, float chill)
    {
        slow = slowAmount;
        chillSeconds = chill;
        PlaceCircle(position, stormFrames, impact, circleRadius, duration, tickDamage, tickSeconds);
    }

    protected override void OnEnemyTick(HealthController enemy, Vector2 centre)
    {
        EnemyStatus.Of(enemy).Chill(slow, chillSeconds);
    }
}
