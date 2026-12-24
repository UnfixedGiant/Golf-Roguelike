using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Void: a hard wall hit can blink the ball on along its new path, at full speed, hurting enemies where it
/// comes out. The way out is always open floor: in the same room, or somewhere in plain sight.
/// Evolution, Rift Walker: it always blinks, and leaves a tear behind that hurts enemies.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Wormhole", fileName = "Wormhole")]
public class WormholeAbility : AbilityDefinition
{
    private const float ShortestBlink = 1f;

    [Header("Wormhole")]
    [SerializeField] private Sprite[] portalFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("The ball must hit the wall at least this fast.")]
    [SerializeField] private float minImpactSpeed = 4.5f;
    [SerializeField, Range(0f, 1f)] private float baseChance = 0.25f;
    [SerializeField, Range(0f, 1f)] private float chancePerLevel = 0.0625f;
    [Tooltip("How far it blinks, in tiles (less if the way out isn't clear).")]
    [SerializeField] private float baseDistance = 2f;
    [SerializeField] private float distancePerLevel = 0.5f;
    [Tooltip("Damage to enemies where the ball comes out.")]
    [SerializeField] private float baseDamage = 15f;
    [SerializeField] private float damagePerLevel = 6.25f;
    [SerializeField] private float exitRadius = 1.2f;
    [SerializeField] private float cooldown = 2f;

    [Header("Evolution: Rift Walker")]
    [SerializeField] private Sprite[] tearFrames;
    [Tooltip("Damage where the ball comes out.")]
    [SerializeField] private float riftDamage = 90f;
    [SerializeField] private float tearRadius = 1.5f;
    [SerializeField] private float tearSeconds = 2f;
    [SerializeField] private float tearDps = 60f;

    private readonly List<HealthController> targets = new List<HealthController>();

    private int Steps(int level) => Mathf.Min(level, MaxLevel) - 1;
    public float Chance(int level) => IsEvolved(level) ? 1f : baseChance + chancePerLevel * Steps(level);
    public float Distance(int level) => baseDistance + distancePerLevel * Steps(level);
    public float Damage(int level) => IsEvolved(level) ? riftDamage : baseDamage + damagePerLevel * Steps(level);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Chance", Chance(level) * 100f, Chance(next) * 100f, "0", "%") +
               "\n" + Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Distance", Distance(level), Distance(next), "0.0");
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        Vector2 velocity = owner.Body.velocity; // already bounced
        if (impactSpeed < minImpactSpeed || velocity.sqrMagnitude < 1f || Random.value >= Chance(level))
        {
            return;
        }

        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        Vector2 from = owner.Body.position;
        LevelLayout layout = FindAnyObjectByType<CourseGenerator>()?.Layout;
        Vector2 way = velocity.normalized;
        for (float distance = Distance(level); distance >= ShortestBlink; distance -= 0.5f)
        {
            Vector2 exit = from + way * distance;
            if ((SameRoom(layout, from, exit) || AbilityUtil.HasLineOfSight(from, exit)) && owner.Ball.TryBlink(exit))
            {
                ComeOut(owner, level, from, exit);
                return;
            }
        }
    }

    private void ComeOut(BallAbilities owner, int level, Vector2 from, Vector2 exit)
    {
        AbilityUtil.SpawnSized(portalFrames, from, 1.4f, 18f);
        AbilityUtil.SpawnSized(portalFrames, exit, exitRadius * 2f, 18f);
        if (IsEvolved(level))
        {
            owner.GetOrAdd<RiftTears>().Open(from, tearFrames, impactFrames, tearRadius, tearSeconds, tearDps);
        }

        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(exit, exitRadius, null, true));
        foreach (HealthController target in targets)
        {
            AbilityUtil.Damage(target, Damage(level), impactFrames);
        }

        GameFeel.Shake(0.1f);
    }

    /// <summary>Both on floor in the same room, whatever stands between them (trees, bumpers, windmills).</summary>
    private static bool SameRoom(LevelLayout layout, Vector2 from, Vector2 to)
    {
        if (layout == null)
        {
            return false;
        }

        Vector2Int end = Vector2Int.FloorToInt(to);
        int room = layout.RoomAt(Vector2Int.FloorToInt(from));
        return room >= 0 && layout.IsFloor(end) && layout.RoomAt(end) == room;
    }
}
