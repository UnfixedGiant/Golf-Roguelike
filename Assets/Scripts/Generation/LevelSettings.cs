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
    [Tooltip("Every enemy's HP is multiplied by this (tougher enemies cost more shots, so raise parPerEnemy with it).")]
    public float enemyHealthMultiplier = 1f;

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
