using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Frost Orbit's ice crystals, added to the ball by FrostOrbitAbility: they chill what they touch.
/// Evolved (Diamond Dust), they freeze it, each enemy at most once every few seconds.
/// </summary>
public class FrostOrbit : OrbitRing
{
    private float slow;
    private float chillSeconds;
    private float freezeSeconds;
    private float freezeCooldown;
    private readonly Dictionary<HealthController, float> canFreezeAt = new Dictionary<HealthController, float>();

    protected override string RingName => "Frost Orbit";

    public void SetChill(float slowAmount, float seconds)
    {
        slow = slowAmount;
        chillSeconds = seconds;
    }

    /// <summary>Touched enemies freeze for <paramref name="seconds"/>, then can't again for <paramref name="cooldown"/>. 0 turns it off.</summary>
    public void SetFreeze(float seconds, float cooldown)
    {
        freezeSeconds = seconds;
        freezeCooldown = cooldown;
    }

    protected override void OnTouch(HealthController enemy)
    {
        EnemyStatus status = EnemyStatus.Of(enemy);
        status.Chill(slow, chillSeconds);
        if (freezeSeconds > 0f && (!canFreezeAt.TryGetValue(enemy, out float at) || Time.time >= at))
        {
            status.Freeze(freezeSeconds);
            canFreezeAt[enemy] = Time.time + freezeSeconds + freezeCooldown;
        }
    }
}
