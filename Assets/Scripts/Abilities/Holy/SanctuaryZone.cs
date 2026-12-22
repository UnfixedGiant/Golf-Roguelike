using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sanctuary's circles of light, added to the ball by SanctuaryAbility (see GroundCircles). They
/// burn the enemies inside, and heal the ball while it is in one during a fight. The ball heals at
/// most once per tick, however many circles it is in. Evolved (Sacred Geometry), the last three circles
/// stay until the room or boss is beaten, joined by beams that hurt enemies crossing them; three make a
/// triangle that heals the ball anywhere inside.
/// </summary>
public class SanctuaryZone : GroundCircles
{
    /// <summary>Circles only heal while an enemy is within this range of them.</summary>
    private const float HealEnemyRange = 8f;
    private const int Corners = 3;
    private const float MinSpacing = 1.5f;
    private const float BeamHalfWidth = 0.2f;
    private const float BeamWidth = 3f / 16f;
    private static readonly Color BeamColour = new Color32(0xfb, 0xf2, 0x36, 0xb4);

    private float heal;
    private float nextHeal;
    private bool joined;
    private float beamDamage;
    private float beamTick;
    private float triangleHeal;
    private float nextBeamTick;
    private Sprite[] beamImpact;
    private readonly LineRenderer[] beams = new LineRenderer[Corners]; // beam i joins circles i and i + 1
    private readonly HashSet<HealthController> crossing = new HashSet<HealthController>();

    protected override string CirclesName => "Sanctuary";

    public void Place(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickHeal, float tickSeconds)
    {
        if (joined && LiveCircles > 0 && (CentreOf(LiveCircles - 1) - position).magnitude < MinSpacing)
        {
            return; // too close to the last one to make a shape
        }

        heal = tickHeal;
        beamImpact = impact;
        PlaceCircle(position, circleFrames, impact, circleRadius, joined ? Mathf.Infinity : duration, tickDamage, tickSeconds);
    }

    /// <summary>Keep the last three circles, and join them with beams (Sacred Geometry).</summary>
    public void SetJoined(float damage, float tickSeconds, float healInside)
    {
        beamDamage = damage;
        beamTick = tickSeconds;
        triangleHeal = healInside;
        if (joined)
        {
            return;
        }

        joined = true;
        MaxCircles = Corners;
        for (int i = 0; i < beams.Length; i++)
        {
            beams[i] = new GameObject("Light Beam").AddComponent<LineRenderer>();
            beams[i].sharedMaterial = LightningArc.LineMaterial;
            beams[i].widthMultiplier = BeamWidth;
            beams[i].startColor = beams[i].endColor = BeamColour;
            beams[i].sortingLayerName = "Ground"; // with the circles, under the ball and enemies
            beams[i].sortingOrder = 5;
        }
    }

    private void OnEnable()
    {
        RoomController.OnRoomCleared += HandleRoomCleared;
        BossRoom.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        RoomController.OnRoomCleared -= HandleRoomCleared;
        BossRoom.OnBossDefeated -= HandleBossDefeated;
    }

    private void HandleRoomCleared(RoomController room) => ClearJoined();
    private void HandleBossDefeated(BossRoom room) => ClearJoined();

    private void ClearJoined()
    {
        if (joined)
        {
            Clear();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (LineRenderer beam in beams)
        {
            if (beam != null)
            {
                Destroy(beam.gameObject);
            }
        }
    }

    protected override void Update()
    {
        base.Update();
        for (int i = 0; joined && i < beams.Length; i++)
        {
            beams[i].enabled = HasBeam(i);
            if (beams[i].enabled)
            {
                beams[i].SetPosition(0, CentreOf(i));
                beams[i].SetPosition(1, CentreOf((i + 1) % Corners));
            }
        }
    }

    /// <summary>Is there a beam from circle <paramref name="i"/> to the next? The third closes the triangle; walls block them.</summary>
    private bool HasBeam(int i)
    {
        return (LiveCircles == Corners || i + 1 < LiveCircles)
               && AbilityUtil.HasLineOfSight(CentreOf(i), CentreOf((i + 1) % Corners));
    }

    protected override void FixedUpdate()
    {
        base.FixedUpdate();
        if (!joined || Time.time < nextBeamTick)
        {
            return;
        }

        nextBeamTick = Time.time + beamTick;
        crossing.Clear(); // a set: beams meet at the circles, and an enemy there is still only hurt once
        for (int i = 0; i < Corners; i++)
        {
            if (HasBeam(i))
            {
                crossing.UnionWith(AbilityUtil.EnemiesOnLine(CentreOf(i), CentreOf((i + 1) % Corners), BeamHalfWidth, CentreOf(i)));
            }
        }

        foreach (HealthController enemy in new List<HealthController>(crossing))
        {
            AbilityUtil.Damage(enemy, beamDamage, beamImpact, source: Source);
        }

        if (InTriangle(transform.position))
        {
            TryHeal(triangleHeal, transform.position);
        }
    }

    private bool InTriangle(Vector2 p)
    {
        if (LiveCircles < Corners || !joined)
        {
            return false;
        }

        // On the same side of all three edges.
        Vector2 a = CentreOf(0), b = CentreOf(1), c = CentreOf(2);
        float ab = Cross(b - a, p - a), bc = Cross(c - b, p - b), ca = Cross(a - c, p - c);
        return (ab > 0f && bc > 0f && ca > 0f) || (ab < 0f && bc < 0f && ca < 0f);
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    protected override void AfterTick(Vector2 centre, float radius)
    {
        if (((Vector2)transform.position - centre).sqrMagnitude <= radius * radius)
        {
            TryHeal(InTriangle(transform.position) ? triangleHeal : heal, centre);
        }
    }

    /// <summary>Heals only during a fight, so circles left behind between rooms aren't free healing.</summary>
    private void TryHeal(float amount, Vector2 near)
    {
        if (Health != null && Ball != null && !Ball.IsFrozen && Time.time >= nextHeal &&
            AbilityUtil.NearestEnemy(near, HealEnemyRange) != null)
        {
            nextHeal = Time.time + Tick * 0.9f;
            Health.AddHealth(amount);
        }
    }
}
