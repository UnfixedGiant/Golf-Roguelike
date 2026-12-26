using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Eruption's cracks, added to the ball by EruptionAbility (see GroundCircles): each is only a warning
/// until its time is up, then it erupts. A teleport (a new hole) clears them unerupted.
/// </summary>
public class EruptionVents : GroundCircles
{
    private const float Never = 1000f; // a tick longer than any crack lasts
    private const float BurstFps = 14f;

    private Sprite[] burstFrames;
    private float damage;
    private float burnDamage;
    private float burnSeconds;
    private readonly List<HealthController> caught = new List<HealthController>();

    protected override string CirclesName => "Eruption";
    protected override float FadeTime => 0.05f;

    public void Configure(Sprite[] burst, float blastDamage, float burn, float burnTime)
    {
        burstFrames = burst;
        damage = blastDamage;
        burnDamage = burn;
        burnSeconds = burnTime;
    }

    public void Crack(Vector2 centre, Sprite[] crackFrames, float radius, float seconds)
    {
        PlaceCircle(centre, crackFrames, null, radius, seconds, 0f, Never);
    }

    protected override void OnCircleEnded(Vector2 centre, float radius)
    {
        if (Ball == null || Ball.IsFrozen)
        {
            return;
        }

        AbilityUtil.SpawnSized(burstFrames, centre, radius * 2f, BurstFps);
        AbilityUtil.ReportFireBlast(centre, radius);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        caught.Clear();
        caught.AddRange(AbilityUtil.EnemiesInRadius(centre, radius, null, true));
        foreach (HealthController enemy in caught)
        {
            AbilityUtil.Damage(enemy, damage, source: Source);
            if (burnDamage > 0f && !enemy.IsDead)
            {
                EnemyStatus.Of(enemy).Burn(burnDamage, burnSeconds, Source);
            }
        }

        GameFeel.Shake(0.15f);
    }
}
