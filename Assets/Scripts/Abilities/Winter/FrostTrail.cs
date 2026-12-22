using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Frost Trail's patches, added to the ball by FrostTrailAbility: enemies standing in the frost
/// are chilled (slowed) and take damage. Evolved (Black Ice), the patches are real ice: enemies skid
/// across it and are hurt by whatever they crash into, and the ball rolls further on ice it laid earlier.
/// </summary>
public class FrostTrail : GroundTrail
{
    private const float SkidEvery = 1.2f;
    private const float SkidVeer = 60f;
    /// <summary>The ball always sits on the patch it just dropped: only older ice is slippery to it.</summary>
    private const float SetSeconds = 0.75f;

    private float slow;
    private float chillSeconds;
    private float ballDrag = 1f;
    private float skidDistance;
    private float skidSeconds;
    private float crashDamage;
    private Sprite[] crashFrames;
    private readonly Dictionary<HealthController, float> nextSkid = new Dictionary<HealthController, float>();

    protected override string TrailName => "Frost Trail";

    public void Configure(Sprite[] patchFrames, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float slowAmount, float chill, float tickDamage, float tickSeconds)
    {
        slow = slowAmount;
        chillSeconds = chill;
        ConfigureTrail(patchFrames, 0f, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage, tickSeconds);
    }

    /// <summary>Turn the frost to ice. <paramref name="drag"/> multiplies the ball's rolling drag on it.</summary>
    public void SetIce(float drag, float distance, float seconds, float damage, Sprite[] impact)
    {
        Clear(); // the frost already down
        ballDrag = drag;
        skidDistance = distance;
        skidSeconds = seconds;
        crashDamage = damage;
        crashFrames = impact;
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (ballDrag < 1f)
        {
            Ball.IceDragMultiplier = Covers(Ball.Body.position, SetSeconds) ? ballDrag : 1f;
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (Ball != null)
        {
            Ball.IceDragMultiplier = 1f;
        }
    }

    protected override void OnEnemyInTrail(HealthController enemy)
    {
        EnemyStatus status = EnemyStatus.Of(enemy);
        status.Chill(slow, chillSeconds);
        if (skidDistance <= 0f || (nextSkid.TryGetValue(enemy, out float at) && Time.time < at))
        {
            return;
        }

        // On the way it was going, but veering off; one standing still was heading for the ball.
        Vector2 way = enemy.TryGetComponent(out Rigidbody2D body) ? body.velocity : Vector2.zero;
        if (way.sqrMagnitude < 0.25f)
        {
            way = Ball.Body.position - (Vector2)enemy.transform.position;
        }

        way = Quaternion.Euler(0f, 0f, Random.Range(-SkidVeer, SkidVeer)) * way;
        nextSkid[enemy] = Time.time + SkidEvery;
        if (EnemyShove.Push(enemy, way, skidDistance, skidSeconds, crashDamage, Source, crashFrames))
        {
            status.Hobble(1f, skidSeconds); // it can't steer
        }
    }
}
