using System.Collections.Generic;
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
    /// <summary>
    /// Where a boss that stands still (The Windsock, The Lighthouse, The Range Master's track) has
    /// its spot: the arena's middle, except in the finale, where two such bosses take a side each.
    /// </summary>
    public Vector2 Anchor;
    public ArenaMap Map;
    /// <summary>Parent for anything the boss leaves on the field (mines, summoned tees, divots, its corpse).</summary>
    public Transform PropRoot;
    public GameObject TeePrefab;
    /// <summary>For the gophers the Gopher Queen's decoy burrows spit out.</summary>
    public GameObject GopherPrefab;
    public Sprite[] SpawnFrames;
    /// <summary>The hole's enemy HP multiplier, for the tees a boss calls in.</summary>
    public float TeeHealthMultiplier = 1f;
    /// <summary>The run's boss HP scale (CourseGenerator.bossHealthScale), for boss parts with their own HP (the cart's caddie).</summary>
    public float BossHealthScale = 1f;
    public ObstaclePlan Obstacles;
    /// <summary>The arena's stone pillars (2x2 'P' blocks), built with the hole; empty if it has none.</summary>
    public List<ArenaPillar> Pillars = new List<ArenaPillar>();
    /// <summary>The Golf Cart's hole-18 version.</summary>
    public bool Hard;
    /// <summary>One of the hole-23 finale's two bosses (the arena is 24x14 and the camera wider).</summary>
    public bool Finale;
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
        return kind == BossKind.GolfCart || kind == BossKind.TeeRex || kind == BossKind.GopherQueen
               || kind == BossKind.Windsock || kind == BossKind.Lighthouse || kind == BossKind.RangeMaster;
    }

    /// <summary>The enemy bosses that stand still and need a spot of their own (BossContext.Anchor).</summary>
    public static bool StandsStill(BossKind kind)
    {
        return kind == BossKind.Windsock || kind == BossKind.Lighthouse || kind == BossKind.RangeMaster;
    }

    /// <summary>Its name, for banners before the boss itself is built.</summary>
    public static string NameOf(BossKind kind, bool hard)
    {
        switch (kind)
        {
            case BossKind.TeeRex:
                return TeeRex.BossName;
            case BossKind.GopherQueen:
                return GopherQueen.BossName;
            case BossKind.Windsock:
                return Windsock.BossName;
            case BossKind.Lighthouse:
                return Lighthouse.BossName;
            case BossKind.RangeMaster:
                return RangeMaster.BossName;
            default:
                return hard ? "THE GOLF CART IS BACK" : GolfCart.CartName;
        }
    }

    /// <summary>The arena (see BossArenas) the boss fights in.</summary>
    public static string ArenaFor(BossKind kind)
    {
        switch (kind)
        {
            case BossKind.GopherQueen:
                return BossArenas.Burrows;
            case BossKind.Lighthouse:
                return BossArenas.Pillars;
            default:
                return BossArenas.Standard;
        }
    }

    /// <summary>
    /// Where the boss appears, given BossRoom's pick (the arena's far third): the Gopher Queen
    /// comes out of a burrow, The Windsock and The Lighthouse stand in the middle, and The Range
    /// Master starts on the right of its circular track. (Their "middle" is BossContext.Anchor.)
    /// </summary>
    public static Vector2 SpawnPoint(BossContext context, Vector2 suggested)
    {
        if (context.Kind == BossKind.RangeMaster)
        {
            return RangeMaster.SpawnPoint(context.Anchor);
        }

        if (context.Kind == BossKind.Windsock || context.Kind == BossKind.Lighthouse)
        {
            return context.Anchor;
        }

        if (context.Kind != BossKind.GopherQueen || context.Map == null || context.Map.Burrows.Count == 0)
        {
            return suggested;
        }

        Vector2 best = suggested;
        float bestDistance = float.MaxValue;
        foreach (Vector2Int cell in context.Map.Burrows)
        {
            Vector2 spot = new Vector2(context.Arena.xMin + cell.x + 0.5f, context.Arena.yMin + cell.y + 0.5f);
            float distance = (spot - suggested).sqrMagnitude;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = spot;
            }
        }

        return best;
    }

    /// <summary>
    /// The fight camera. By default (BossRoom's) it's zoomed in like an ordinary hole (320x180, 6x at
    /// 1080p) and follows the ball, leaning a little towards the arena's middle, inside the hole's
    /// bounds. Seeing what's flying at the ball matters more than seeing the boss, so the player
    /// stays near the boss to keep it in view.
    /// - The Range Master's track runs up near the top wall, under the HUD (boss bar, minimap and
    ///   scorecard), so its view may go past the hole's edge (the walls tilemap is painted 10 tiles
    ///   out): near the top wall the ball stays clear of the HUD instead of the view stopping at the edge.
    /// - The finale's 24x14 arena holds two bosses, so it's one zoom step wider (480x270, 4x), leaning
    ///   towards a point 2 tiles right of the arena's middle and half a tile up (clear of the
    ///   scorecard under the minimap and the two boss bars), also free of the hole's bounds.
    /// </summary>
    public static void Framing(BossContext context, ref Vector2Int resolution, ref Vector2 focus, ref float weight, ref bool confined)
    {
        if (context.Finale)
        {
            resolution = new Vector2Int(480, 270);
            focus = context.Arena.center + new Vector2(2f, 0.5f);
            weight = 0.4f;
            confined = false;
        }
        else if (context.Kind == BossKind.RangeMaster)
        {
            confined = false;
        }
    }

    public static BossBase Create(BossContext context, Vector2 position)
    {
        switch (context.Kind)
        {
            case BossKind.TeeRex:
                return TeeRex.Create(context, position);
            case BossKind.GopherQueen:
                return GopherQueen.Create(context, position);
            case BossKind.Windsock:
                return Windsock.Create(context, position);
            case BossKind.Lighthouse:
                return Lighthouse.Create(context, position);
            case BossKind.RangeMaster:
                return RangeMaster.Create(context, position);
            default:
                return GolfCart.Create(context, position);
        }
    }
}
