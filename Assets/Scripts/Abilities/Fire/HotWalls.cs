using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Molten Walls' red-hot stretches of wall, added to the ball by FireExplosionAbility: one circle
/// (see GroundCircles) on each tile's face. An enemy that touches one catches fire.
/// </summary>
public class HotWalls : GroundCircles
{
    private const float Radius = 0.7f;
    private const float WallGap = 0.3f;
    private const float CheckSeconds = 0.1f;

    private float burnDamage;
    private float burnSeconds;

    protected override string CirclesName => "Hot Walls";
    protected override string SortingLayer => "Wall";

    /// <summary>
    /// Heat the wall <paramref name="reach"/> tiles either side of <paramref name="point"/>; <paramref name="into"/>
    /// points into the room. True if it was already hot there.
    /// </summary>
    public bool Heat(Vector2 point, Vector2 into, int reach, Sprite[] glowFrames, float seconds, float damage, float burnFor)
    {
        burnDamage = damage;
        burnSeconds = burnFor;
        bool wasHot = CoolAt(point);
        foreach (Vector2 spot in ColdSnapAbility.SpotsAlong(point + into * WallGap, new Vector2(-into.y, into.x), reach))
        {
            if (AbilityUtil.WallCast(spot, -into * (WallGap * 2f), out RaycastHit2D wall)) // the wall may end before the stretch does
            {
                CoolAt(wall.point);
                PlaceCircle(wall.point, glowFrames, null, Radius, seconds, 0f, CheckSeconds);
            }
        }

        return wasHot;
    }

    private bool CoolAt(Vector2 point)
    {
        bool any = false;
        while (TakeTouching(point, 0f, out _, out _, out _))
        {
            any = true;
        }

        return any;
    }

    protected override void OnEnemyTick(HealthController enemy, Vector2 centre)
    {
        EnemyStatus.Of(enemy).Burn(burnDamage, burnSeconds, Source);
    }
}
