using UnityEngine;

/// <summary>Every boss in the game. Holes pick theirs from a pool (CourseGenerator.bossHoles).</summary>
public enum BossKind
{
    GolfCart = 0,
    TeeRex = 1,
    GopherQueen = 2,
    Windsock = 3,
    Lighthouse = 4,
    RangeMaster = 5,
}

/// <summary>What a boss needs to know about its fight, filled in by CourseGenerator and BossRoom.</summary>
public class BossContext
{
    public BossKind Kind;
    public RectInt Arena;
    public ArenaMap Map;
    /// <summary>Parent for anything the boss leaves on the field (mines, summoned tees, divots, its corpse).</summary>
    public Transform PropRoot;
    public GameObject TeePrefab;
    public Sprite[] SpawnFrames;
    /// <summary>The hole's enemy HP multiplier, for the tees a boss calls in.</summary>
    public float TeeHealthMultiplier = 1f;
    public ObstaclePlan Obstacles;
    /// <summary>The Golf Cart's hole-18 version.</summary>
    public bool Hard;
    public float Health = 1000f;
    public float Experience = 100f;
}

/// <summary>
/// Which bosses exist yet, which arena each fights in, and how to build one. A hole's pool only
/// deals bosses that are built, so the Phase 8c roster can grow one boss at a time.
/// </summary>
public static class BossCatalog
{
    public static bool IsBuilt(BossKind kind)
    {
        return kind == BossKind.GolfCart || kind == BossKind.TeeRex;
    }

    /// <summary>The arena (see BossArenas) the boss fights in.</summary>
    public static string ArenaFor(BossKind kind)
    {
        return BossArenas.Standard;
    }

    public static BossBase Create(BossContext context, Vector2 position)
    {
        switch (context.Kind)
        {
            case BossKind.TeeRex:
                return TeeRex.Create(context, position);
            default:
                return GolfCart.Create(context, position);
        }
    }
}
