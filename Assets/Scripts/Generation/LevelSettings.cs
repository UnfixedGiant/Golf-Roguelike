using System;
using UnityEngine;

/// <summary>Enemy types a difficulty band may spawn in its locked rooms.</summary>
[Flags]
public enum EnemyKind
{
    None = 0,
    /// <summary>Not in rooms: only the Golf Cart's caddie calls these in (Frost Tees on the Glacier).</summary>
    Tee = 1 << 0,
    WindFlag = 1 << 1,
    LaserFlag = 1 << 2,
    Gopher = 1 << 3,
    BallMachine = 1 << 4,
    /// <summary>Support enemy that shelters the others from blessings (at most one per wave).</summary>
    UmbrellaCaddie = 1 << 5,
    /// <summary>Spawns as a pair, which counts as one special.</summary>
    Goose = 1 << 6,
    /// <summary>Blocks the ball from the front (at most one per wave).</summary>
    RakeKnight = 1 << 7,
    /// <summary>Carries off a ball that sits still (at most one per wave).</summary>
    Magpie = 1 << 8,
    /// <summary>Drives laps of the room behind its blades (at most one per wave).</summary>
    RoboMower = 1 << 9,
    /// <summary>Times the fight: a stroke for slow play (at most one per wave, route rooms only).</summary>
    Marshal = 1 << 10,

    // Glacier Links (PLAN.md 15b).
    /// <summary>A tee whose dash lays a streak of ice. Unlike the Forest's tees, it does spawn in rooms.</summary>
    FrostTee = 1 << 12,
    /// <summary>Planted: lobs snowballs that frost the ball.</summary>
    Snowman = 1 << 13,
    /// <summary>Slides on its belly, bouncing off walls, then stands up dizzy.</summary>
    Penguin = 1 << 14,
    /// <summary>Support enemy: sweeps ice lanes and slides curling stones (at most one per wave).</summary>
    CurlingSweeper = 1 << 15,
    /// <summary>Floats round the ball frosting it and icing the floor, and blinks out of the way of a fast ball.</summary>
    IceWisp = 1 << 16,
    /// <summary>Pounds a ring of frost with one gap, and lobs ice blocks that stay (at most one per wave).</summary>
    Yeti = 1 << 17,
}

/// <summary>
/// Generation settings for one difficulty band of holes (all sizes in tiles; 1 tile = 1 world unit).
/// CourseGenerator picks the last band whose fromHole is at or below the current hole.
/// </summary>
[Serializable]
public class LevelSettings
{
    [Tooltip("First hole number this band is used for.")]
    public int fromHole = 1;

    [Header("Map")]
    public int width = 44;
    public int height = 32;

    [Header("Binary Space Partitioning")]
    [Tooltip("A region is only split if both halves would be at least this big.")]
    public int minLeafSize = 11;
    [Tooltip("How many times the map is split. Up to 2^depth rooms.")]
    public int maxDepth = 3;
    [Tooltip("Chance a region at depth 2+ stops splitting early, making a bigger room.")]
    [Range(0f, 1f)] public float earlyStopChance = 0.12f;

    [Header("Rooms")]
    public int minRoomSize = 7;
    public int maxRoomWidth = 15;
    public int maxRoomHeight = 11;
    [Tooltip("Corridor (fairway) width; at least 3 keeps the ball from getting stuck.")]
    public int corridorWidth = 3;

    [Header("Encounters")]
    [Tooltip("Chance each room (other than the tee and green rooms) locks with enemies inside.")]
    [Range(0f, 1f)] public float encounterChance = 0.6f;
    [Tooltip("Enemies per wave.")]
    public int minEnemiesPerRoom = 1;
    public int maxEnemiesPerRoom = 2;
    public int minWaves = 1;
    public int maxWaves = 1;
    [Tooltip("Most locked rooms the shortest route may pass through. Keeps long holes from " +
             "turning into back-to-back fights (side rooms don't count).")]
    public int maxRouteEncounters = 2;
    [Tooltip("Enemy types this band's rooms mix together (tees don't spawn in rooms).")]
    public EnemyKind enemies = EnemyKind.Gopher;
    [Tooltip("Extra factor on every enemy's HP, on top of CourseGenerator's per-hole growth " +
             "(tougher enemies cost more shots, so raise parPerEnemy with it).")]
    public float enemyHealthMultiplier = 1f;
    [Tooltip("Damage the ball takes on these holes is multiplied by this (enemies, the boss and hazards hit harder later on).")]
    public float enemyDamageMultiplier = 1f;

    [Header("Enemy Skill")]
    [Tooltip("Scales enemy telegraphs: tee and flag wind-ups, the gopher's shake, the ball machine's lamp.")]
    public float telegraphMultiplier = 1f;
    [Tooltip("Seconds ahead of the ball that tee dashes, ball machine volleys and laser aim lines aim.")]
    public float aimLead = 0.25f;
    [Tooltip("Dashes in a row per tee attack (re-aiming between them).")]
    public int teeDashes = 1;
    [Tooltip("A ball at least this fast bowls through enemies without taking contact damage.")]
    public float bowlThroughSpeed = 7f;
    [Tooltip("Seconds the ball is invincible after being hit.")]
    public float ballInvincibility = 1f;
    [Tooltip("One enemy in each spawn group lands beside where the ball will stop, after a longer telegraph.")]
    public bool ambushes;

    [Header("Elites")]
    [Tooltip("Chance a wave has an elite (EliteEnemy: 2.5x HP, 3x XP, a trait, drops a chest); rolled again for " +
             "each further one up to maxElitesPerWave.")]
    [Range(0f, 1f)] public float eliteChance;
    [Tooltip("Most elites in one wave.")]
    public int maxElitesPerWave = 1;

    [Header("Obstacles")]
    [Tooltip("Obstacle types this band may place (see ObstaclePlanner).")]
    public ObstacleKind obstacles = ObstacleKind.Sand | ObstacleKind.Tree | ObstacleKind.Bush | ObstacleKind.Bumper;
    [Tooltip("Chance a room without enemies becomes a hazard room (min-max HazardFeatures obstacles) instead of a fairway room.")]
    [Range(0f, 1f)] public float hazardRoomChance = 0.3f;
    public int minHazardFeatures = 2;
    public int maxHazardFeatures = 3;
    [Tooltip("Chance a plain fairway room gets one obstacle.")]
    [Range(0f, 1f)] public float fairwayObstacleChance = 0.5f;
    [Tooltip("Fewest pieces of cover (trees, bushes and rotten logs first; mushrooms and bumpers less often) in a " +
             "locked combat room, to dodge enemies behind. Small rooms get fewer: one piece per " +
             "ObstaclePlanner.TilesPerCover tiles inside the room, at least one.")]
    public int minCombatDecor = 2;
    [Tooltip("Most pieces of cover in a locked combat room (rolled between min and max, then capped by the room's size).")]
    public int maxCombatDecor = 3;

    [Header("Par")]
    [Tooltip("Par = parBase + parPerRoom * (rooms on the route - 1) + parPerEnemy * (enemies in the " +
             "locked rooms on the route), rounded. A side room adds its own enemies when it locks. No cap.")]
    public int parBase = 2;
    [Tooltip("Par per room the route passes through after the tee room (getting through a room costs a shot or so).")]
    public float parPerRoom = 1f;
    [Tooltip("Par per enemy in locked rooms (fighting costs shots; fewer later on, as the build grows).")]
    public float parPerEnemy = 1.5f;

    /// <summary>Par for a route through <paramref name="routeRooms"/> rooms (tee and green included) with <paramref name="routeEnemies"/> enemies.</summary>
    public int ParFor(int routeRooms, int routeEnemies)
    {
        float par = parBase + parPerRoom * Mathf.Max(0, routeRooms - 1) + parPerEnemy * routeEnemies;
        return Mathf.Max(2, Mathf.RoundToInt(par));
    }
}

/// <summary>
/// A hole whose green is a boss arena (see BossRoom). The route there is generated as usual with
/// that hole's band, then the arena takes the green room's place. The boss is dealt from
/// <see cref="pool"/>: only bosses that are built (BossCatalog.IsBuilt), and not yet fought this run
/// while any such is left.
/// </summary>
[Serializable]
public class BossHole
{
    public int hole = 9;
    [Tooltip("The bosses this hole can deal (one is picked per run, one not fought yet if there is one).")]
    public BossKind[] pool = { BossKind.GolfCart };
    [Tooltip("The course boss's harder version (the Golf Cart, the Snowplow).")]
    public bool hard;
    [Tooltip("2 for a two-boss fight (hole 24): two enemy bosses at once in a 24x14 arena (the pool's boss not met this " +
             "run plus a rematch with one that was). Health is then each boss's, and experience is shared out.")]
    public int bosses = 1;
    [Tooltip("The ball hits for its speed x 13 (a full shot is about 130-180), blessings for 5-20.")]
    public float health = 1800f;
    [Tooltip("Par added for the fight (it costs shots like any locked room).")]
    public int extraPar = 8;
    [Tooltip("Gold for beating it (before favors like Sponsor Deal).")]
    public int gold = 12;
    public float experience = 150f;
    [Tooltip("Most locked rooms on the way to the arena (the band's own cap if lower).")]
    public int maxRouteEncounters = 1;
}
