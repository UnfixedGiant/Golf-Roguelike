using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Frost Trail's patches, added to the ball by FrostTrailAbility: enemies standing in the frost
/// are chilled (slowed) and take damage.
/// </summary>
public class FrostTrail : GroundTrail
{
    private float slow;
    private float chillSeconds;
    private float freezeAfter;
    private float freezeSeconds;
    // Permafrost: when each enemy stepped into the frost (reset when it steps out or freezes).
    private readonly Dictionary<HealthController, float> inFrostSince = new Dictionary<HealthController, float>();
    private readonly Dictionary<HealthController, float> lastSeen = new Dictionary<HealthController, float>();

    protected override string TrailName => "Frost Trail";

    public void Configure(Sprite[] patchFrames, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float slowAmount, float chill, float tickDamage, float tickSeconds)
    {
        slow = slowAmount;
        chillSeconds = chill;
        ConfigureTrail(patchFrames, 0f, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage, tickSeconds);
    }

    /// <summary>
    /// Enemies that stay in the frost for <paramref name="standSeconds"/> freeze solid for
    /// <paramref name="seconds"/> (Permafrost). 0 turns it off.
    /// </summary>
    public void SetPermafrost(float standSeconds, float seconds)
    {
        freezeAfter = standSeconds;
        freezeSeconds = seconds;
    }

    protected override void OnEnemyInTrail(HealthController enemy)
    {
        EnemyStatus status = EnemyStatus.Of(enemy);
        status.Chill(slow, chillSeconds);
        if (freezeAfter <= 0f || status.IsFrozen)
        {
            return;
        }

        float now = Time.time;
        bool stayed = lastSeen.TryGetValue(enemy, out float seen) && now - seen < 0.3f;
        lastSeen[enemy] = now;
        if (!stayed || !inFrostSince.ContainsKey(enemy))
        {
            inFrostSince[enemy] = now;
            return;
        }

        if (now - inFrostSince[enemy] >= freezeAfter)
        {
            status.Freeze(freezeSeconds);
            // A thawed enemy must stand in the frost a while longer before it freezes again.
            inFrostSince[enemy] = now + freezeSeconds;
        }
    }
}
