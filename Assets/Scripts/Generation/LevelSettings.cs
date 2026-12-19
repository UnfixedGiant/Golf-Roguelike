using System;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Enemy types a difficulty band may spawn in its locked rooms.</summary>
[Flags]
public enum EnemyKind
{
    None = 0,
    Tee = 1 << 0,
    WindFlag = 1 << 1,
    LaserFlag = 1 << 2,
    Gopher = 1 << 3,
    BallMachine = 1 << 4,
    /// <summary>Support enemy that shelters the others from blessings (at most one per wave).</summary>
    UmbrellaCaddie = 1 << 5,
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
    [Tooltip("Enemy types this band spawns. Every type but the tee is a 'special', rolled per enemy " +
             "(specialChance); the rest are tees.")]
    public EnemyKind enemies = EnemyKind.Tee;
    [Tooltip("Chance each enemy is a special (flag, gopher, ball machine) instead of a tee.")]
    [FormerlySerializedAs("flagChance")]
    [Range(0f, 1f)] public float specialChance = 0.3f;
    [Tooltip("Most specials in one wave (tees keep every wave moving).")]
    [FormerlySerializedAs("maxFlagsPerWave")]
    public int maxSpecialsPerWave = 1;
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

    [Header("Obstacles")]
    [Tooltip("Obstacle types this band may place (see ObstaclePlanner).")]
    public ObstacleKind obstacles = ObstacleKind.Sand | ObstacleKind.Tree | ObstacleKind.Bush | ObstacleKind.Bumper;
    [Tooltip("Chance a room without enemies becomes a hazard room (2-3 obstacles) instead of a fairway room.")]
    [Range(0f, 1f)] public float hazardRoomChance = 0.3f;
    public int minHazardFeatures = 2;
    public int maxHazardFeatures = 3;
    [Tooltip("Chance a plain fairway room gets one obstacle.")]
    [Range(0f, 1f)] public float fairwayObstacleChance = 0.5f;
    [Tooltip("Chance a locked combat room gets one piece of cover (tree, bush or bumper).")]
    [Range(0f, 1f)] public float combatDecorChance = 0.5f;

    [Header("Par")]
    [Tooltip("Par = parBase + parPerRoom * (rooms on the route - 1), clamped to 2..maxPar, " +
             "then + parPerEnemy for every enemy in a locked room on the route.")]
    public int parBase = 2;
    public float parPerRoom = 1f;
    public int maxPar = 9;
    [Tooltip("Extra par per enemy in encounter rooms on the route (fighting costs shots). " +
             "Play-testing measured roughly 0.7-0.9 shots per enemy.")]
    public float parPerEnemy = 0.7f;
}

/// <summary>
/// A hole whose green is a boss arena (see BossRoom). The route there is generated as usual with
/// that hole's band, then the arena takes the green room's place. The boss is dealt from
/// <see cref="pool"/>: only bosses that are built (BossCatalog.IsBuilt) and not yet fought this run.
/// If none is left, the hole is an ordinary one.
/// </summary>
[Serializable]
public class BossHole
{
    public int hole = 9;
    [Tooltip("The bosses this hole can deal (one is picked per run, never one already fought).")]
    public BossKind[] pool = { BossKind.GolfCart };
    [Tooltip("The harder Golf Cart: faster, more mines, rams from the start.")]
    public bool hard;
    [Tooltip("2 for the hole-23 finale: two enemy bosses at once in a 24x14 arena (the pool's boss not met this " +
             "run plus a rematch with one that was). Health is then each boss's, and experience is shared out.")]
    public int bosses = 1;
    [Tooltip("The ball hits for its speed x 20 (a full shot is about 200-280), blessings for 5-20.")]
    public float health = 1800f;
    [Tooltip("Par added for the fight (it costs shots like any locked room).")]
    public int extraPar = 8;
    [Tooltip("Gold for beating it (before favors like Sponsor Deal).")]
    public int gold = 12;
    public float experience = 150f;
    [Tooltip("Most locked rooms on the way to the arena (the band's own cap if lower).")]
    public int maxRouteEncounters = 1;
}
