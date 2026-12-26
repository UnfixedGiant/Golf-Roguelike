using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One moment that puts pro shop items on sale and relics in chests: the first time a hole is sunk on a course.</summary>
public class UnlockStage
{
    /// <summary>The CourseDefinition id.</summary>
    public string Course;
    /// <summary>9 (its boss) or 18 (the round is finished).</summary>
    public int Hole;
    /// <summary>ShopCatalog ids.</summary>
    public string[] Items;
    public Relic[] Relics;

    public UnlockStage(string course, int hole, Relic[] relics, params string[] items)
    {
        Course = course;
        Hole = hole;
        Relics = relics;
        Items = items;
    }

    private bool Finish => Hole == 18;
    private string CourseName => Courses.Find(Course).displayName;

    /// <summary>Older saves have no stageHole, but going past the hole or finishing a round says the same.</summary>
    public bool IsReached
    {
        get
        {
            SaveData.CourseBest best = SaveData.BestFor(Course);
            return best != null && (best.hasRound || best.stageHole >= Hole || best.furthestHole > Hole);
        }
    }

    /// <summary>How to get there, for the shop ("To unlock: ...").</summary>
    public string Hint => Finish ? $"Finish a round on the {CourseName}" : $"Beat the boss on the {CourseName}'s hole {Hole}";

    /// <summary>The callout when it's reached.</summary>
    public string Title => Finish ? $"{CourseName.ToUpperInvariant()} FINISHED!" : $"{CourseName.ToUpperInvariant()} BOSS BEATEN!";

    /// <summary>"NEW: BLOCK + DROP IN THE SHOP + 2 RELICS IN CHESTS"</summary>
    public string Line
    {
        get
        {
            CourseDefinition next = Finish ? Courses.Find(Courses.Find(Course).unlocks) : null;
            List<string> parts = new List<string>();
            if (next != null)
            {
                parts.Add(next.displayName);
                parts.AddRange(next.elements.Select(element => element + " blessings"));
            }

            if (Items.Length > 0)
            {
                parts.Add(string.Join(" + ", Items.Select(id => ShopCatalog.Find(id).Name)) + " in the shop");
            }

            if (Relics.Length > 0)
            {
                parts.Add($"{Relics.Length} relic{(Relics.Length == 1 ? "" : "s")} in chests");
            }

            return "NEW: " + string.Join(" + ", parts).ToUpperInvariant();
        }
    }
}

/// <summary>
/// What courses open (PLAN.md 15f): beating a course's hole 9 boss and finishing its round put clubs, abilities and
/// upgrades on sale and relics in chests. Achievements only open looks. HoleManager calls HoleSunk, which saves the moment.
/// </summary>
public static class UnlockStages
{
    public static readonly UnlockStage[] All =
    {
        new UnlockStage("Forest", 9, new[] { Relic.Thermos, Relic.SnowballEffect },
                        SpaceItems.ShopId(SpaceItem.Block), SpaceItems.ShopId(SpaceItem.Drop), MetaUpgrades.FrequentShopper),
        new UnlockStage("Forest", 18, new[] { Relic.CurlingStone, Relic.FrozenRope },
                        SpaceItems.ShopId(SpaceItem.DeepBreath), Clubs.ShopId(Club.HockeyStick), MetaUpgrades.ScoutingReport),
        new UnlockStage("Glacier", 9, new[] { Relic.IceBucket }, SpaceItems.ShopId(SpaceItem.Slide), MetaUpgrades.WarmUp),
        new UnlockStage("Glacier", 18, new[] { Relic.ShotgunStart }, MetaUpgrades.HeadStart),
    };

    /// <summary>The stage that puts a pro shop item on sale, or null if it's open from the start.</summary>
    public static UnlockStage For(string shopId) => Array.Find(All, stage => stage.Items.Contains(shopId));

    public static UnlockStage For(Relic relic) => Array.Find(All, stage => stage.Relics.Contains(relic));

    /// <summary>A hole was sunk in a run: the stage it reached for the first time (saved already), or null.</summary>
    public static UnlockStage HoleSunk(int hole)
    {
        CourseDefinition course = RunState.Course;
        UnlockStage stage = BossTest.Active || course == null ? null : Array.Find(All, s => s.Course == course.id && s.Hole == hole);
        if (stage == null || stage.IsReached)
        {
            return null;
        }

        if (hole == 18)
        {
            SaveData.UnlockCourse(course.unlocks); // the callout says it's open, so it is even if the run is never banked
        }

        SaveData.RecordStage(course.id, hole);
        return stage;
    }
}
