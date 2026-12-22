using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire Trail's flames, added to the ball by FireTrailAbility: burning ground that hurts enemies
/// standing in it. It doesn't slow like frost, it hurts more. Evolved (Powder Trail), it lays black powder
/// instead, which <see cref="Ignite"/> burns back along the ball's path, blowing up as it goes.
/// </summary>
public class FireTrail : GroundTrail
{
    private const float FlickerFps = 8f;

    private Sprite[] blastFrames;
    private float blastDamage;
    private float blastRadius;
    private int patchesPerBlast;
    private float secondsPerPatch;
    private readonly List<HealthController> targets = new List<HealthController>();

    protected override string TrailName => "Fire Trail";

    public void Configure(Sprite[] flameFrames, Sprite[] impact, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float tickDamage, float tickSeconds)
    {
        ConfigureTrail(flameFrames, FlickerFps, dropSpeed, dropSpacing, patchRadius, patchLifetime, tickDamage,
                       tickSeconds, impact);
    }

    /// <summary>Lay powder that does nothing until it's lit. The trail stays, up to <paramref name="limit"/> patches.</summary>
    public void ConfigurePowder(Sprite[] powderFrames, Sprite[] explosionFrames, float dropSpeed, float dropSpacing, int limit,
                                float damage, float radius, int everyPatches, float patchSeconds)
    {
        Clear(); // the flames already down
        blastFrames = explosionFrames;
        blastDamage = damage;
        blastRadius = radius;
        patchesPerBlast = everyPatches;
        secondsPerPatch = patchSeconds;
        MaxPatches = limit;
        ConfigureTrail(powderFrames, 0f, dropSpeed, dropSpacing, 0f, Mathf.Infinity, 0f, 1f);
    }

    /// <summary>Light the powder where the ball is now: it burns back to where the trail started.</summary>
    public void Ignite() => StartCoroutine(BurnBack(secondsPerPatch, HandleBurnt));

    private void HandleBurnt(Vector2 at, int index)
    {
        if (index % patchesPerBlast != 0)
        {
            return;
        }

        AbilityUtil.SpawnSized(blastFrames, at, blastRadius * 2f, 18f);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(at, blastRadius, null, true));
        foreach (HealthController target in targets)
        {
            AbilityUtil.Damage(target, blastDamage, source: Source);
        }

        GameFeel.Shake(0.06f);
    }
}
