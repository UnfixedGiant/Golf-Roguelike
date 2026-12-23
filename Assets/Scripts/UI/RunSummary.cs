using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The end-of-run results screen, built into a ChoiceScreen panel (ShowPanel), in three columns:
///  - a golf scorecard (front nine, back nine, and the bonus holes if played), each hole's strokes
///    marked like a real card (a circle round a birdie, two for an eagle or better, a square round a
///    bogey, two for worse; boss holes numbered in orange), then the run's stats underneath
///  - the final build: blessings with their level pips, favors with their stacks
///  - damage per blessing, plus the ball's own hits, as a bar chart (largest first; each bar has its
///    blessing's icon and name, so the element colours never carry identity alone), then the relics
/// Reads RunState; the marks and buttons come from Resources/HudArt.
/// </summary>
public static class RunSummary
{
    public struct Info
    {
        public string Title;
        public string Subtitle;
        public int MainHoles;
        public int BonusHoles;
        /// <summary>The bonus holes were chosen (or reached): show their row.</summary>
        public bool PlayedBonus;
        /// <summary>The hole the ball was knocked out on (0 = it wasn't), and that hole's par.</summary>
        public int KnockoutHole;
        public int KnockoutPar;
        public bool NewBest;
        public BallAbilities Blessings;
        public ExperienceController Experience;
        /// <summary>Icon for the ball's own hits in the damage chart.</summary>
        public Sprite BallIcon;
    }

    private const float PanelWidth = 1780f;
    private const float LeftWidth = 800f;
    private const float MidWidth = 380f;
    private const float Gap = 52f;

    private const float LabelWidth = 104f;
    private const float CellWidth = 64f;
    private const float TotalWidth = 96f;
    private const float HoleRow = 30f;
    private const float ParRow = 34f;
    private const float ScoreRow = 60f;
    private const float MarkScale = 4f; // the 15x15 marks fill the score row

    private static readonly Color Orange = ChoiceScreen.Orange;
    private static readonly Color TableBack = new Color32(0x31, 0x2a, 0x2f, 0xff);
    private static readonly Color BarTrack = new Color32(0x31, 0x2a, 0x2f, 0xff);

    public static IEnumerator Show(ChoiceScreen screen, Info info, string buttonLabel)
    {
        return screen.ShowPanel(info.Title, info.Subtitle, PanelWidth, (body, width) => Build(screen, body, width, info),
                                buttonLabel, false, 0.4f);
    }

    private static float Build(ChoiceScreen screen, RectTransform body, float width, Info info)
    {
        float rightX = LeftWidth + Gap + MidWidth + Gap;
        float left = Scorecard(screen, body, info);
        float mid = BuildColumn(screen, body, LeftWidth + Gap, info);
        float right = DamageColumn(screen, body, rightX, width - rightX, info);
        right = RelicGrid(screen, body, rightX, width - rightX, right); // under the damage: the build column has no room left in a full build
        return Mathf.Max(left, Mathf.Max(mid, right));
    }

    // ------------------------------------------------------------------ scorecard

    private static float Scorecard(ChoiceScreen screen, RectTransform body, Info info)
    {
        Dictionary<int, RunState.HoleScore> scores = new Dictionary<int, RunState.HoleScore>();
        foreach (RunState.HoleScore score in RunState.Holes)
        {
            scores[score.Hole] = score;
        }

        float y = 0f;
        y = Table(screen, body, y, 1, Mathf.Min(9, info.MainHoles), "OUT", scores, info) + 16f;
        if (info.MainHoles > 9)
        {
            y = Table(screen, body, y, 10, info.MainHoles, "IN", scores, info) + 16f;
        }

        if (info.PlayedBonus && info.BonusHoles > 0)
        {
            y = Table(screen, body, y, info.MainHoles + 1, info.MainHoles + info.BonusHoles, "BNS", scores, info) + 16f;
        }

        y += 8f;
        return Stats(screen, body, y, info);
    }

    /// <summary>One block of the card: HOLE / PAR / SCORE rows for holes first..last plus a total column.</summary>
    private static float Table(ChoiceScreen screen, RectTransform body, float top, int first, int last, string totalLabel,
                               Dictionary<int, RunState.HoleScore> scores, Info info)
    {
        int count = last - first + 1;
        float width = LabelWidth + CellWidth * count + TotalWidth;
        float height = HoleRow + ParRow + ScoreRow;
        Image back = ChoiceScreen.Layer(Box(body, 0f, top, width, height), "Table", null, TableBack);
        back.raycastTarget = false;

        float yHole = top, yPar = top + HoleRow, yScore = top + HoleRow + ParRow;
        Label(screen, body, 12f, yHole, LabelWidth, HoleRow, "HOLE", 24f, ChoiceScreen.Muted, TextAlignmentOptions.MidlineLeft);
        Label(screen, body, 12f, yPar, LabelWidth, ParRow, "PAR", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
        Label(screen, body, 12f, yScore, LabelWidth, ScoreRow, "SCORE", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);

        int strokes = 0, par = 0, played = 0;
        for (int hole = first; hole <= last; hole++)
        {
            float x = LabelWidth + CellWidth * (hole - first);
            bool sunk = scores.TryGetValue(hole, out RunState.HoleScore score);
            bool knockedOut = !sunk && hole == info.KnockoutHole;
            string number = hole > info.MainHoles ? (hole - info.MainHoles).ToString() : hole.ToString();
            Label(screen, body, x, yHole, CellWidth, HoleRow, number, 24f, sunk && score.Boss ? Orange : ChoiceScreen.Muted,
                  TextAlignmentOptions.Center);

            if (sunk)
            {
                strokes += score.Strokes;
                par += score.Par;
                played++;
                Label(screen, body, x, yPar, CellWidth, ParRow, score.Par.ToString(), 28f, ChoiceScreen.Ice, TextAlignmentOptions.Center);
                Color colour = ScoreColour(score.Strokes, score.Par);
                string mark = MarkFor(score.Strokes, score.Par);
                if (mark != null && HudArt.Default != null)
                {
                    Sprite sprite = HudArt.Default.Find(mark);
                    if (sprite != null)
                    {
                        float size = sprite.rect.width * MarkScale;
                        Image ring = ChoiceScreen.Layer(Box(body, x + (CellWidth - size) / 2f, yScore + (ScoreRow - size) / 2f, size, size),
                                                        "Mark", sprite, colour);
                        ring.raycastTarget = false;
                    }
                }

                Label(screen, body, x, yScore, CellWidth, ScoreRow, score.Strokes.ToString(), 34f, colour, TextAlignmentOptions.Center);
            }
            else if (knockedOut)
            {
                if (info.KnockoutPar > 0)
                {
                    Label(screen, body, x, yPar, CellWidth, ParRow, info.KnockoutPar.ToString(), 28f, ChoiceScreen.Ice,
                          TextAlignmentOptions.Center);
                }

                Label(screen, body, x, yScore, CellWidth, ScoreRow, "KO", 28f, ChoiceScreen.Bad, TextAlignmentOptions.Center);
            }
            else
            {
                Label(screen, body, x, yScore, CellWidth, ScoreRow, "-", 28f, ChoiceScreen.Muted, TextAlignmentOptions.Center);
            }
        }

        float totalX = LabelWidth + CellWidth * count;
        Label(screen, body, totalX, yHole, TotalWidth, HoleRow, totalLabel, 24f, ChoiceScreen.Muted, TextAlignmentOptions.Center);
        if (played > 0)
        {
            Label(screen, body, totalX, yPar, TotalWidth, ParRow, par.ToString(), 28f, ChoiceScreen.Ice, TextAlignmentOptions.Center);
            Label(screen, body, totalX, yScore, TotalWidth, ScoreRow, strokes.ToString(), 34f, Color.white, TextAlignmentOptions.Center);
        }

        return top + height;
    }

    /// <summary>The mark drawn round a hole's strokes, as on a real scorecard (none for par).</summary>
    private static string MarkFor(int strokes, int par)
    {
        int diff = strokes - par;
        if (strokes == 1 || diff <= -2) return "Score_DoubleCircle";
        if (diff == -1) return "Score_Circle";
        if (diff == 1) return "Score_Square";
        if (diff >= 2) return "Score_DoubleSquare";
        return null;
    }

    private static Color ScoreColour(int strokes, int par)
    {
        int diff = strokes - par;
        if (strokes == 1 || diff <= -2) return ChoiceScreen.Gold;
        if (diff == -1) return ChoiceScreen.Good;
        if (diff == 0) return Color.white;
        return diff == 1 ? ChoiceScreen.Cream : ChoiceScreen.Bad;
    }

    private static float Stats(ChoiceScreen screen, RectTransform body, float top, Info info)
    {
        List<KeyValuePair<string, string>> stats = new List<KeyValuePair<string, string>>
        {
            Pair("STROKES", RunState.HolesPlayed > 0 ? $"{RunState.TotalStrokes}/{RunState.TotalPar}" : "-"),
            Pair("KILLS", RunState.Kills.ToString()),
            Pair("ROOMS", RunState.RoomsCleared.ToString()),
            Pair("LEVEL", info.Experience != null ? info.Experience.CurrentLevel.ToString() : "-"),
            Pair("GOLD", RunState.GoldSpent > 0 ? $"{RunState.Gold} ({RunState.GoldSpent} SPENT)" : RunState.Gold.ToString()),
            Pair("BANKED", SaveData.Gold.ToString()),
            Pair("TRICK SHOTS", RunState.TrickShots.ToString()),
            Pair(info.NewBest ? "ROUND  NEW BEST!" : "ROUND", RunState.RoundComplete ? HoleManager.ToParPhrase(RunState.RoundToPar) : "-"),
        };

        const int columns = 4;
        float cell = LeftWidth / columns;
        const float rowHeight = 70f;
        for (int i = 0; i < stats.Count; i++)
        {
            float x = cell * (i % columns);
            float y = top + rowHeight * (i / columns);
            Label(screen, body, x, y, cell, 28f, stats[i].Key, 24f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
            Color colour = i == stats.Count - 1 && info.NewBest ? ChoiceScreen.Gold : Color.white;
            TextMeshProUGUI value = Label(screen, body, x, y + 28f, cell - 20f, 38f, stats[i].Value, 34f, colour,
                                          TextAlignmentOptions.MidlineLeft);
            value.enableAutoSizing = true;
            value.fontSizeMin = 22f;
            value.fontSizeMax = 34f;
        }

        return top + rowHeight * Mathf.CeilToInt(stats.Count / (float)columns);
    }

    // ------------------------------------------------------------------ build

    private static float BuildColumn(ChoiceScreen screen, RectTransform body, float left, Info info)
    {
        float y = 0f;
        Label(screen, body, left, y, MidWidth, 36f, "BLESSINGS", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
        y += 44f;

        CardStyle style = CardStyle.Default;
        List<AbilityDefinition> owned = new List<AbilityDefinition>(info.Blessings != null ? info.Blessings.Owned : new AbilityDefinition[0]);
        if (RunState.Legendary != null)
        {
            owned.Add(RunState.Legendary);
        }

        if (owned.Count == 0)
        {
            Label(screen, body, left, y, MidWidth, 40f, "NONE", 28f, ChoiceScreen.Muted, TextAlignmentOptions.MidlineLeft);
            y += 52f;
        }
        else
        {
            foreach (AbilityDefinition blessing in owned)
            {
                Color accent = AbilityDefinition.ElementColor(blessing.Element);
                int level = info.Blessings.GetLevel(blessing);
                Icon(body, left, y, 48f, blessing.IconAt(level));
                Label(screen, body, left + 62f, y - 2f, MidWidth - 62f, 32f, blessing.NameAt(level).ToUpperInvariant(), 28f, accent,
                      TextAlignmentOptions.MidlineLeft);
                if (blessing.IsEvolved(level) || blessing.IsLegendary)
                {
                    // A gold line where the pips would be.
                    Label(screen, body, left + 62f, y + 28f, MidWidth - 62f, 24f, blessing.IsLegendary ? "LEGENDARY" : "EVOLVED", 22f, ChoiceScreen.Gold,
                          TextAlignmentOptions.MidlineLeft);
                }

                for (int i = 0; i < blessing.MaxLevel && !blessing.IsEvolved(level) && !blessing.IsLegendary && style != null && style.pipFull != null; i++)
                {
                    bool full = i < level;
                    Image pip = ChoiceScreen.Layer(Box(body, left + 62f + i * 22f, y + 32f, 16f, 16f), "Pip",
                                                   full ? style.pipFull : style.pipEmpty, full ? accent : Color.white);
                    pip.raycastTarget = false;
                }

                y += 66f;
            }
        }

        y += 12f;
        Label(screen, body, left, y, MidWidth, 36f, "FAVORS", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
        y += 44f;

        const float favorCell = 76f;
        int perRow = Mathf.Max(1, Mathf.FloorToInt(MidWidth / favorCell));
        int shown = 0;
        foreach (FavorType type in Enum.GetValues(typeof(FavorType)))
        {
            int stacks = RunState.FavorStacks(type);
            if (stacks <= 0)
            {
                continue;
            }

            float x = left + favorCell * (shown % perRow);
            float row = y + favorCell * (shown / perRow);
            Icon(body, x, row, 48f, CardStyle.FindIcon("Icon_" + type));
            Label(screen, body, x + 24f, row + 34f, 44f, 30f, $"x{stacks}", 26f, Favors.Accent(type), TextAlignmentOptions.MidlineRight);
            shown++;
        }

        if (shown == 0)
        {
            Label(screen, body, left, y, MidWidth, 40f, "NONE", 28f, ChoiceScreen.Muted, TextAlignmentOptions.MidlineLeft);
            return y + 40f;
        }

        return y + favorCell * Mathf.CeilToInt(shown / (float)perRow);
    }

    // ------------------------------------------------------------------ damage chart

    private static float DamageColumn(ChoiceScreen screen, RectTransform body, float left, float width, Info info)
    {
        float y = 0f;
        Label(screen, body, left, y, width, 36f, "DAMAGE DEALT", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
        y += 44f;

        // Blessings by damage, then the ball's own hits in its place in the order.
        List<KeyValuePair<AbilityDefinition, float>> rows = new List<KeyValuePair<AbilityDefinition, float>>();
        foreach (KeyValuePair<AbilityDefinition, float> entry in RunState.BlessingDamage)
        {
            if (entry.Value >= 0.5f)
            {
                rows.Add(entry);
            }
        }

        if (RunState.BallDamage >= 0.5f)
        {
            rows.Add(new KeyValuePair<AbilityDefinition, float>(null, RunState.BallDamage));
        }

        rows.Sort((a, b) => b.Value.CompareTo(a.Value));
        if (rows.Count == 0)
        {
            Label(screen, body, left, y, width, 40f, "NONE", 28f, ChoiceScreen.Muted, TextAlignmentOptions.MidlineLeft);
            return y + 40f;
        }

        float max = rows[0].Value;
        const float iconSize = 40f, rowHeight = 64f, barHeight = 14f, valueWidth = 110f;
        float barLeft = left + iconSize + 14f;
        float barSpan = width - (barLeft - left) - valueWidth;
        foreach (KeyValuePair<AbilityDefinition, float> row in rows)
        {
            AbilityDefinition blessing = row.Key;
            Color colour = blessing != null ? AbilityDefinition.ElementColor(blessing.Element) : ChoiceScreen.Good;
            int level = blessing != null && info.Blessings != null ? info.Blessings.GetLevel(blessing) : 0;
            string name = blessing != null ? blessing.NameAt(level).ToUpperInvariant() : "BALL HITS";
            Icon(body, left, y + 6f, iconSize, blessing != null ? blessing.IconAt(level) : info.BallIcon);
            Label(screen, body, barLeft, y, barSpan, 30f, name, 24f, Color.white, TextAlignmentOptions.MidlineLeft);

            Image track = ChoiceScreen.Layer(Box(body, barLeft, y + 34f, barSpan, barHeight), "Track", null, BarTrack);
            track.raycastTarget = false;
            float length = Mathf.Max(4f, Mathf.Round(barSpan * row.Value / max / 2f) * 2f); // whole 2 px steps
            Image bar = ChoiceScreen.Layer(Box(body, barLeft, y + 34f, length, barHeight), "Bar", null, colour);
            bar.raycastTarget = false;

            Label(screen, body, barLeft + barSpan, y + 18f, valueWidth, 34f, Mathf.RoundToInt(row.Value).ToString("N0"), 30f,
                  Color.white, TextAlignmentOptions.MidlineRight);
            y += rowHeight;
        }

        return y;
    }

    private static float RelicGrid(ChoiceScreen screen, RectTransform body, float left, float width, float y)
    {
        if (RunState.Relics.Count == 0)
        {
            return y;
        }

        y += 12f;
        Label(screen, body, left, y, width, 36f, "RELICS", 28f, ChoiceScreen.Ice, TextAlignmentOptions.MidlineLeft);
        y += 44f;

        // Smaller once there are many: the column has to fit the screen.
        float cell = RunState.Relics.Count > 14 ? 40f : 54f;
        int perRow = Mathf.FloorToInt(width / cell);
        for (int i = 0; i < RunState.Relics.Count; i++)
        {
            Icon(body, left + cell * (i % perRow), y + cell * (i / perRow), cell - 6f, Relics.Icon(RunState.Relics[i]));
        }

        return y + cell * Mathf.CeilToInt(RunState.Relics.Count / (float)perRow);
    }

    // ------------------------------------------------------------------ helpers

    private static KeyValuePair<string, string> Pair(string label, string value) => new KeyValuePair<string, string>(label, value);

    /// <summary>A rect at (x, y) from the body's top-left, w x h.</summary>
    private static RectTransform Box(RectTransform parent, float x, float y, float w, float h)
    {
        RectTransform rect = ChoiceScreen.NewRect("Box", parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static TextMeshProUGUI Label(ChoiceScreen screen, RectTransform parent, float x, float y, float w, float h, string text,
                                         float size, Color colour, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = screen.Text(Box(parent, x, y, w, h), size, colour, alignment, false);
        label.text = text;
        return label;
    }

    private static void Icon(RectTransform parent, float x, float y, float size, Sprite sprite)
    {
        if (sprite == null)
        {
            return;
        }

        Image image = ChoiceScreen.Layer(Box(parent, x, y, size, size), "Icon", sprite, Color.white);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }
}
