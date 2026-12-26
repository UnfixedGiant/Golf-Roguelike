using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Holy: a hard wall hit throws rays of light back into the room, fanned around the wall's normal.
/// Evolution, Rose Window: more and heavier rays, each bouncing off the first wall it meets.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Stained Glass", fileName = "StainedGlass")]
public class StainedGlassAbility : AbilityDefinition
{
    private const float WallGap = 0.1f; // rays start this far off the wall
    private const float Fps = 14f;

    [Header("Stained Glass")]
    [Tooltip("A beam pointing right, pivot on its left end: stretched to each ray's length.")]
    [SerializeField] private Sprite[] rayFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 14f;
    [SerializeField] private float damagePerLevel = 5f;
    [Tooltip("Rays at level 1; every second level adds one.")]
    [SerializeField] private int baseRays = 3;
    [Tooltip("Degrees between the outermost rays.")]
    [SerializeField] private float fan = 120f;
    [SerializeField] private float length = 6f;
    [SerializeField] private float halfWidth = 0.25f;
    [Tooltip("The ball must hit the wall at least this fast.")]
    [SerializeField] private float minImpactSpeed = 4.5f;
    [SerializeField] private float cooldown = 1f;

    [Header("Evolution: Rose Window")]
    [SerializeField] private int roseRays = 7;
    [SerializeField] private float roseDamage = 70f;
    [SerializeField] private float roseFan = 150f;

    public int Rays(int level) => baseRays + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next));
        return Rays(next) != Rays(level) ? Change("Rays", Rays(level), Rays(next)) + "\n" + text : text;
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        // The ball's centre sits off the wall along its normal, so this points back into the room.
        Vector2 into = (owner.Body.position - point).normalized;
        if (impactSpeed < minImpactSpeed || into == Vector2.zero || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        bool rose = IsEvolved(level);
        int rays = rose ? roseRays : Rays(level);
        float spread = rose ? roseFan : fan;
        HashSet<HealthController> struck = new HashSet<HealthController>(); // once per wall hit
        for (int i = 0; i < rays; i++)
        {
            Vector2 way = Quaternion.Euler(0f, 0f, spread * (i / (rays - 1f) - 0.5f)) * into;
            Vector2 from = point + into * WallGap;
            float damage = rose ? roseDamage : Damage(level);
            if (Ray(from, way, damage, struck, out RaycastHit2D wall) && rose)
            {
                Ray(wall.point + wall.normal * WallGap, Vector2.Reflect(way, wall.normal), damage, struck, out _);
            }
        }
    }

    /// <summary>One ray, up to the first wall. True if a wall stopped it.</summary>
    private bool Ray(Vector2 from, Vector2 way, float damage, HashSet<HealthController> struck, out RaycastHit2D wall)
    {
        bool blocked = AbilityUtil.WallCast(from, way * length, out wall);
        Vector2 to = blocked ? wall.point : from + way * length;

        SpriteFx ray = SpriteFx.Spawn(rayFrames, from, Fps, AbilityUtil.FxSortingLayer, 4);
        if (ray != null)
        {
            ray.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg);
            ray.transform.localScale = new Vector3((to - from).magnitude / rayFrames[0].bounds.size.x, BlessingProjectile.ArtScale, 1f);
        }

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        foreach (HealthController enemy in new List<HealthController>(AbilityUtil.EnemiesOnLine(from, to, halfWidth, from)))
        {
            if (struck.Add(enemy))
            {
                AbilityUtil.Damage(enemy, damage, impactFrames, source: this);
            }
        }

        return blocked;
    }
}
