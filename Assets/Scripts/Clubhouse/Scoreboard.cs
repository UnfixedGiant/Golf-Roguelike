using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The clubhouse scoreboard, near the course bays: a board standing on the top wall (art
/// "Scoreboard" in Resources/HudArt) that shows each open course's best score and the last run in
/// world-space chalk. Rolling onto its mat opens the full scoreboard (best scores and fastest rounds per
/// course, and the recent runs from SaveData) on the shared ChoiceScreen. Built by Clubhouse from the map's 'R' cell.
/// </summary>
public static class Scoreboard
{
    /// <summary>Holes in a main round; later holes are bonus holes (HoleManager.mainHoles).</summary>
    private const int MainHoles = 18;
    private const int RecentRuns = 8;

    // Placement on the art, in world units from the sprite's pivot (see scoreboard() in generate_art.py).
    private static readonly Vector2 HeaderCentre = new Vector2(0f, 2.5f);
    private static readonly Vector2 HeaderSize = new Vector2(4.2f, 0.42f);
    private static readonly Vector2 BoardTop = new Vector2(0f, 2.15f);
    private static readonly Vector2 LineSize = new Vector2(4.2f, 0.36f);
    private const float LineStep = 0.42f;

    private static readonly Color Chalk = ChoiceScreen.Ice;

    /// <summary>
    /// The board on the wall above <paramref name="matCell"/> (its mat covers that cell). Returns the
    /// door that fires when the ball rolls onto the mat.
    /// </summary>
    public static ShopDoor Build(Transform parent, Vector2Int matCell, Ball ball, IReadOnlyList<CourseDefinition> courses, TMP_FontAsset font)
    {
        float x = matCell.x + 0.5f;
        float wallEdge = matCell.y + 1f;

        GameObject go = new GameObject("Scoreboard");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector2(x, wallEdge);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = HudArt.Default != null ? HudArt.Default.Find("Scoreboard") : null;
        ObstacleUtil.SortOnGround(sr, 2);

        WorldLabel.Create(go.transform, "SCOREBOARD", HeaderCentre, HeaderSize, sr, font, WorldLabel.Ink);
        List<string> lines = BoardLines(courses);
        for (int i = 0; i < lines.Count; i++)
        {
            TextMeshPro line = WorldLabel.Create(go.transform, lines[i], BoardTop + Vector2.down * (LineStep * (i + 0.5f)), LineSize, sr,
                                                 font, Chalk);
            line.alignment = TextAlignmentOptions.Left;
            line.fontSizeMax = 3f; // every line the same size, whatever its length
        }

        ShopDoor door = go.AddComponent<ShopDoor>();
        door.Setup(ball, new Rect(x - 0.8f, wallEdge - 1f, 1.6f, 1f));
        return door;
    }

    /// <summary>One line per open course (its best), then the last run.</summary>
    private static List<string> BoardLines(IReadOnlyList<CourseDefinition> courses)
    {
        List<string> lines = new List<string>();
        foreach (CourseDefinition course in courses)
        {
            if (Courses.IsUnlocked(course) && lines.Count < 2)
            {
                lines.Add($"{course.Title}  BEST {BestText(SaveData.BestFor(course.id))}");
            }
        }

        IReadOnlyList<SaveData.RunRecord> history = SaveData.History;
        lines.Add(history.Count > 0 ? $"LAST  {Result(history[0])}  {ScoreText(history[0])}" : "NO RUNS YET");
        return lines;
    }

    // ------------------------------------------------------------------ full screen

    /// <summary>
    /// The full scoreboard: best scores (one row per bay; a bay whose course is locked or not built yet
    /// reads ???), then the most recent runs. Esc, Enter or the button closes it.
    /// </summary>
    public static IEnumerator ShowScreen(IReadOnlyList<CourseDefinition> courses)
    {
        ChoiceScreen screen = ChoiceScreen.Shared;
        yield return screen.ShowPanel("SCOREBOARD", "", 1500f, (body, width) => BuildScreen(screen, body, width, courses), "CLOSE",
                                      true, 0.43f);
        yield return screen.Hide();
    }

    private static float BuildScreen(ChoiceScreen screen, RectTransform body, float width, IReadOnlyList<CourseDefinition> courses)
    {
        float y = 0f;
        Label(screen, body, 0f, y, width, 40f, "BEST SCORES", 32f, ChoiceScreen.Gold, TextAlignmentOptions.MidlineLeft);
        y += 46f;

        float[] bestColumns = { 0f, 380f, 660f, 940f, 1220f };
        Row(screen, body, y, bestColumns, new[] { "COURSE", "BEST ROUND", "FASTEST", "FURTHEST", "RUNS" }, ChoiceScreen.Muted, 26f);
        y += 36f;
        foreach (CourseDefinition course in courses)
        {
            bool locked = !Courses.IsUnlocked(course);
            SaveData.CourseBest best = locked ? null : SaveData.BestFor(course.id);
            string[] cells =
            {
                locked ? "???" : course.Title,
                locked ? "LOCKED" : best != null && best.hasRound ? ToPar(best.bestToPar) : "-",
                best != null && best.fastestRound > 0f ? TimeText(best.fastestRound) : "-",
                best != null && best.furthestHole > 0 ? HoleText(best.furthestHole) : "-",
                locked ? "-" : RunsOn(course.id).ToString(),
            };
            Row(screen, body, y, bestColumns, cells, locked ? ChoiceScreen.Muted : Color.white, 30f);
            y += 40f;
        }

        y += 24f;
        Label(screen, body, 0f, y, width, 40f, "RECENT RUNS", 32f, ChoiceScreen.Gold, TextAlignmentOptions.MidlineLeft);
        y += 46f;

        float[] runColumns = { 0f, 300f, 540f, 760f, 960f, 1160f };
        Row(screen, body, y, runColumns, new[] { "COURSE", "RESULT", "SCORE", "GOLD", "KILLS", "TRICKS" }, ChoiceScreen.Muted, 26f);
        y += 36f;

        IReadOnlyList<SaveData.RunRecord> history = SaveData.History;
        if (history.Count == 0)
        {
            Label(screen, body, 0f, y, width, 40f, "NO RUNS YET: SINK A FLAG TO TEE OFF", 30f, ChoiceScreen.Muted,
                  TextAlignmentOptions.MidlineLeft);
            return y + 40f;
        }

        for (int i = 0; i < history.Count && i < RecentRuns; i++)
        {
            SaveData.RunRecord run = history[i];
            string[] cells =
            {
                CourseTitle(run.course),
                Result(run),
                ScoreText(run),
                run.gold.ToString(),
                run.kills.ToString(),
                run.tricks.ToString(),
            };
            Row(screen, body, y, runColumns, cells, i == 0 ? Color.white : ChoiceScreen.Ice, 30f);
            y += 40f;
        }

        return y;
    }

    // ------------------------------------------------------------------ text

    private static string BestText(SaveData.CourseBest best)
    {
        if (best == null) return "-";
        if (best.hasRound) return ToPar(best.bestToPar);
        return best.furthestHole > 0 ? HoleText(best.furthestHole) : "-";
    }

    /// <summary>A run's course as it's shown now (an id with no course asset shows as itself).</summary>
    private static string CourseTitle(string id)
    {
        CourseDefinition course = Courses.Find(id);
        return course != null ? course.Title : (id ?? "").ToUpperInvariant();
    }

    /// <summary>"42:07" (minutes and seconds; hours roll into the minutes).</summary>
    private static string TimeText(float seconds)
    {
        int total = Mathf.RoundToInt(seconds);
        return $"{total / 60}:{total % 60:00}";
    }

    private static string ScoreText(SaveData.RunRecord run) => run.holes > 0 ? ToPar(run.ToPar) : "-";

    private static string ToPar(int toPar) => toPar == 0 ? "E" : toPar > 0 ? $"+{toPar}" : toPar.ToString();

    private static string HoleText(int hole) => hole > MainHoles ? $"BONUS {hole - MainHoles}" : $"HOLE {hole}";

    private static string Result(SaveData.RunRecord run)
    {
        switch (run.Ending)
        {
            case RunState.Ending.Finished: return "ROUND DONE";
            case RunState.Ending.BonusFinished: return "BONUS DONE";
            case RunState.Ending.KnockedOut: return "KO " + HoleText(run.endHole);
            default: return "QUIT " + HoleText(run.endHole);
        }
    }

    private static int RunsOn(string course)
    {
        int count = 0;
        foreach (SaveData.RunRecord run in SaveData.History)
        {
            if (run.course == course)
            {
                count++;
            }
        }

        return count;
    }

    private static void Row(ChoiceScreen screen, RectTransform body, float y, float[] columns, string[] cells, Color colour, float size)
    {
        for (int i = 0; i < cells.Length && i < columns.Length; i++)
        {
            float next = i + 1 < columns.Length ? columns[i + 1] : columns[i] + 300f;
            Label(screen, body, columns[i], y, next - columns[i] - 12f, 36f, cells[i], size, colour, TextAlignmentOptions.MidlineLeft);
        }
    }

    private static void Label(ChoiceScreen screen, RectTransform body, float x, float y, float w, float h, string text, float size,
                              Color colour, TextAlignmentOptions alignment)
    {
        RectTransform rect = ChoiceScreen.NewRect("Cell", body);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        screen.Text(rect, size, colour, alignment, false).text = text;
    }
}
