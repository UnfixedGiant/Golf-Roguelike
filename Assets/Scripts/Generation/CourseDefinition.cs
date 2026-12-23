using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A course's ground and wall art (CourseGenerator paints every hole with these).</summary>
[Serializable]
public class CourseTiles
{
    public Sprite fairwayLight;
    public Sprite fairwayDark;
    public Sprite rough;
    public Sprite puttingGreen;
    public Sprite teeBox;
    [Tooltip("16 sprites indexed by fairway neighbours: N=1, E=2, S=4, W=8 (0 is the out-of-bounds fill).")]
    public Sprite[] wallEdges = new Sprite[16];
    [Tooltip("16 overlays for diagonal-only fairway neighbours: NE=1, SE=2, SW=4, NW=8.")]
    public Sprite[] wallCorners = new Sprite[16];
    public Sprite sand;
    [Tooltip("Water ripple frames (painted tiles, animated).")]
    public Sprite[] waterFrames;
    [Tooltip("Arrow overlay frames, drawn pointing up (+y) and scrolling uphill-to-downhill.")]
    public Sprite[] slopeArrowFrames;
}

/// <summary>A course's obstacle art, so a tree can be a snowy pine on another course.</summary>
[Serializable]
public class CourseObstacleArt
{
    public Sprite tree;
    public Sprite bush;
    [Tooltip("Bumper frames: idle, hit, rebound.")]
    public Sprite[] bumperFrames;
    public Sprite windmillBase;
    public Sprite windmillBlades;
    [Tooltip("Sprinkler head frames pointing right, down, left, up.")]
    public Sprite[] sprinklerFrames;
    public Sprite[] sprayFrames;
    public Sprite[] mowerFrames;
    [Tooltip("Named sprites for everything else (logs, mushrooms, beehives, burrows, creeks, banks, decals, furniture, " +
             "the hole sign). Empty: Resources/CourseArt.")]
    public CourseArt bank;
}

/// <summary>One enemy a course can spawn: its kind (the bands' enemy masks) and prefab.</summary>
[Serializable]
public class CourseEnemy
{
    public EnemyKind kind;
    public GameObject prefab;
}

/// <summary>
/// Everything that makes a course its own (PLAN.md 9a): its name and bay, tiles, obstacle art,
/// enemies, difficulty bands, boss holes, hole cards, and multipliers on top of the bands. Lives in
/// Resources/Courses; CourseGenerator builds every hole of a run from the run's course.
/// A course opens from the start (openFromStart), or when a round (hole 18) is finished on the
/// course whose <see cref="unlocks"/> names it (SaveData keeps the unlocked ids).
/// </summary>
[CreateAssetMenu(fileName = "Course", menuName = "Golf Roguelike/Course")]
public class CourseDefinition : ScriptableObject
{
    [Header("Identity")]
    [Tooltip("Save key (run history, best scores, unlocks): never rename one that has shipped.")]
    public string id = "Forest";
    public string displayName = "Forest";
    [Tooltip("Its bay in the clubhouse: the map's flag with this number.")]
    [Min(1)] public int bay = 1;
    [Min(1)] public int difficulty = 1;
    [Tooltip("Playable from the first run. Other courses open when a round is finished on the course that unlocks them.")]
    public bool openFromStart;
    [Tooltip("The id of the course that finishing hole 18 here unlocks (empty: none).")]
    public string unlocks = "";

    [Header("Art")]
    public CourseTiles tiles = new CourseTiles();
    public CourseObstacleArt obstacleArt = new CourseObstacleArt();
    [Tooltip("A winter course: the bunkers are snowdrifts, and Fire blasts melt them and shatter ice blocks (and logs).")]
    public bool snow;

    [Header("Enemies")]
    [Tooltip("The enemies this course spawns. A band's enemy mask picks from these; specials are rolled in EnemyKind order.")]
    public CourseEnemy[] enemies = new CourseEnemy[0];

    [Header("Holes")]
    [Tooltip("CourseGenerator picks the last band whose fromHole is at or below the current hole.")]
    public LevelSettings[] bands = { new LevelSettings() };
    [Tooltip("A pool of one boss is fixed (the Golf Cart on 9 and 18); a bigger pool deals a boss that is built and not " +
             "yet fought this run, else the hole is an ordinary one.")]
    public BossHole[] bossHoles = new BossHole[0];
    [Tooltip("Each hole's name, set piece and favourites (PLAN.md 9b). Boss holes have none: their arena is their identity.")]
    public HoleCard[] holeCards = new HoleCard[0];

    [Header("Difficulty (on top of the bands)")]
    [Tooltip("Every enemy's HP (not bosses: their HP is in bossHoles).")]
    public float enemyHealth = 1f;
    [Tooltip("Damage the ball takes.")]
    public float enemyDamage = 1f;
    [Tooltip("Added to each band's elite chance.")]
    public float eliteChance;
    [Tooltip("Every gold reward.")]
    public float gold = 1f;
    [Tooltip("Every experience reward.")]
    public float experience = 1f;

    public string Title => displayName.ToUpperInvariant();
    public string DifficultyLabel => $"DIFFICULTY {difficulty}";

    /// <summary>The band for <paramref name="hole"/>: the last whose fromHole is at or below it.</summary>
    public LevelSettings SettingsFor(int hole)
    {
        LevelSettings chosen = bands[0];
        foreach (LevelSettings band in bands)
        {
            if (band.fromHole <= hole)
            {
                chosen = band;
            }
        }

        return chosen;
    }

    /// <summary>The boss fight on <paramref name="hole"/>, or null.</summary>
    public BossHole BossFor(int hole)
    {
        if (bossHoles != null)
        {
            foreach (BossHole boss in bossHoles)
            {
                if (boss != null && boss.hole == hole)
                {
                    return boss;
                }
            }
        }

        return null;
    }

    /// <summary>The hole card for <paramref name="hole"/>, or null.</summary>
    public HoleCard CardFor(int hole)
    {
        if (holeCards != null)
        {
            foreach (HoleCard card in holeCards)
            {
                if (card != null && card.Hole == hole)
                {
                    return card;
                }
            }
        }

        return null;
    }

    /// <summary>The prefab for <paramref name="kind"/>, or null if this course has none.</summary>
    public GameObject Prefab(EnemyKind kind)
    {
        if (enemies != null)
        {
            foreach (CourseEnemy enemy in enemies)
            {
                if (enemy != null && enemy.kind == kind)
                {
                    return enemy.prefab;
                }
            }
        }

        return null;
    }
}

/// <summary>
/// The courses in Resources/Courses, in bay order, and whether the player has unlocked each one.
/// </summary>
public static class Courses
{
    public const string ResourceFolder = "Courses";

    private static CourseDefinition[] all;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        all = null;
    }

    /// <summary>Every course, by bay.</summary>
    public static IReadOnlyList<CourseDefinition> All
    {
        get
        {
            if (all == null)
            {
                all = Resources.LoadAll<CourseDefinition>(ResourceFolder);
                Array.Sort(all, (a, b) => a.bay.CompareTo(b.bay));
            }

            return all;
        }
    }

    /// <summary>The first course (open from the start): the clubhouse is painted with it, and test runs play it.</summary>
    public static CourseDefinition Default
    {
        get
        {
            foreach (CourseDefinition course in All)
            {
                if (course.openFromStart)
                {
                    return course;
                }
            }

            if (All.Count == 0)
            {
                Debug.LogError($"Courses: no CourseDefinition in Resources/{ResourceFolder}.");
                return null;
            }

            return All[0];
        }
    }

    public static CourseDefinition Find(string id)
    {
        foreach (CourseDefinition course in All)
        {
            if (course.id == id)
            {
                return course;
            }
        }

        return null;
    }

    /// <summary>The course that tees off from bay <paramref name="bay"/>, or null if none is built for it yet.</summary>
    public static CourseDefinition ForBay(int bay)
    {
        foreach (CourseDefinition course in All)
        {
            if (course.bay == bay)
            {
                return course;
            }
        }

        return null;
    }

    public static bool IsUnlocked(CourseDefinition course)
    {
        return course != null && (course.openFromStart || SaveData.IsCourseUnlocked(course.id));
    }
}
