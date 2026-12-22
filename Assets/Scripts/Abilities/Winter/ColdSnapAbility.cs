using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Winter: a hard wall hit shakes icicles loose along that wall. Their shadows show first, then they
/// drop, damaging and chilling whatever stands under them. Fire Explosion's counterpart: a wide strip
/// along the wall instead of one blast.
/// Evolution, Avalanche: a wave of snow rolls out from the wall instead, freezing what it hits.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Cold Snap", fileName = "ColdSnap")]
public class ColdSnapAbility : AbilityDefinition
{
    private const float WallGap = 0.8f; // the strip's centre line, out from the wall's face
    private const float Spacing = 1f;

    [Header("Cold Snap")]
    [Tooltip("The shadow, the fall and the shatter in one strip; it hits when Impact Frame shows.")]
    [SerializeField] private Sprite[] icicleFrames;
    [SerializeField] private float icicleFps = 15f;
    [SerializeField] private int impactFrame = 6;
    [SerializeField] private float baseDamage = 15f;
    [SerializeField] private float damagePerLevel = 7.5f;
    [Tooltip("Tiles covered either side of the hit; every second level adds one.")]
    [SerializeField] private int baseReach = 2;
    [SerializeField] private float hitRadius = 0.9f;
    [SerializeField] private float chillSlow = 0.35f;
    [SerializeField] private float chillSeconds = 1.5f;
    [Tooltip("The ball must hit the wall at least this fast.")]
    [SerializeField] private float minImpactSpeed = 4.5f;
    [SerializeField] private float cooldown = 1f;

    [Header("Evolution: Avalanche")]
    [SerializeField] private Sprite[] snowFrames;
    [SerializeField] private float snowFps = 14f;
    [SerializeField] private float avalancheDamage = 110f;
    [SerializeField] private float freezeSeconds = 1f;
    [Tooltip("How far the wave rolls, in tiles.")]
    [SerializeField] private int avalancheTiles = 5;
    [Tooltip("Seconds the wave takes to roll one tile.")]
    [SerializeField] private float secondsPerTile = 0.09f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public int Reach(int level) => baseReach + (Mathf.Min(level, MaxLevel) - 1) / 2;

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next), "0.#");
        return Reach(next) != Reach(level) ? text + "\n" + Change("Reach", Reach(level), Reach(next), "0", " tiles") : text;
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        // The ball's centre sits off the wall along its normal, so this points back into the room.
        Vector2 into = (owner.Body.position - point).normalized;
        if (impactSpeed < minImpactSpeed || into == Vector2.zero || !owner.isActiveAndEnabled || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        List<Vector2> spots = SpotsAlong(point + into * WallGap, new Vector2(-into.y, into.x), Reach(level));
        owner.StartCoroutine(IsEvolved(level) ? Avalanche(spots, into) : Icicles(spots, Damage(level)));
    }

    /// <summary>A spot every tile along the wall, both ways from the hit, up to the first thing solid.</summary>
    private static List<Vector2> SpotsAlong(Vector2 centre, Vector2 along, int reach)
    {
        List<Vector2> spots = new List<Vector2> { centre };
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 1; i <= reach; i++)
            {
                Vector2 spot = centre + along * (side * i * Spacing);
                if (!AbilityUtil.HasLineOfSight(centre, spot))
                {
                    break;
                }

                spots.Add(spot);
            }
        }

        return spots;
    }

    private IEnumerator Icicles(List<Vector2> spots, float damage)
    {
        foreach (Vector2 spot in spots)
        {
            SpriteFx.Spawn(icicleFrames, spot, icicleFps, AbilityUtil.FxSortingLayer, 4);
        }

        yield return new WaitForSeconds(impactFrame / icicleFps);
        HashSet<HealthController> struck = new HashSet<HealthController>();
        foreach (Vector2 spot in spots)
        {
            Strike(spot, damage, false, struck);
        }

        GameFeel.Shake(0.12f);
    }

    private IEnumerator Avalanche(List<Vector2> front, Vector2 into)
    {
        HashSet<HealthController> struck = new HashSet<HealthController>();
        GameFeel.Shake(0.2f);
        for (int tile = 0; tile < avalancheTiles; tile++)
        {
            foreach (Vector2 spot in front)
            {
                SpriteFx.Spawn(snowFrames, spot, snowFps, AbilityUtil.FxSortingLayer, 4, Random.value < 0.5f);
                Strike(spot, avalancheDamage, true, struck);
            }

            yield return new WaitForSeconds(secondsPerTile);
            // Each part of the front rolls on until something solid stops it.
            front.RemoveAll(spot => !AbilityUtil.HasLineOfSight(spot, spot + into * Spacing));
            for (int i = 0; i < front.Count; i++)
            {
                front[i] += into * Spacing;
            }
        }
    }

    /// <summary>Hit everything at one spot that this volley hasn't hit yet (neighbouring spots overlap).</summary>
    private void Strike(Vector2 spot, float damage, bool freeze, HashSet<HealthController> struck)
    {
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(spot, hitRadius, null, true));
        foreach (HealthController target in targets)
        {
            if (!struck.Add(target))
            {
                continue;
            }

            if (freeze)
            {
                EnemyStatus.Of(target).Freeze(freezeSeconds);
            }
            else
            {
                EnemyStatus.Of(target).Chill(chillSlow, chillSeconds);
            }

            AbilityUtil.Damage(target, damage, source: this);
        }
    }
}
