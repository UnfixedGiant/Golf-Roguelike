using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// The clubhouse trophy case: a glass cabinet standing on the top wall (art "TrophyCase" in
/// Resources/HudArt) with a brass plate showing how many achievements are earned. Rolling onto its
/// mat opens the full list on the shared ChoiceScreen: earned achievements with what they unlocked,
/// locked ones as "???" with their hint and progress, in pages of 18. Opening it clears the NEW marks. Built by
/// Clubhouse from the map's 'A' cell. ShowUnlocks is the results screen's follow-up panel.
/// </summary>
public static class TrophyCase
{
    // Placement on the art, in world units from the sprite's pivot (see trophy_case() in generate_art.py).
    private static readonly Vector2 HeaderCentre = new Vector2(0f, 2.5f);
    private static readonly Vector2 HeaderSize = new Vector2(4.2f, 0.42f);
    private static readonly Vector2 PlateCentre = new Vector2(0f, 0.88f);
    private static readonly Vector2 PlateSize = new Vector2(1.6f, 0.3f);

    // The full screen: three columns of entries.
    private const float PanelWidth = 1780f;
    private const int Columns = 3;
    private const int PageRows = 6;
    private const int PageSize = Columns * PageRows;
    private const float PagerHeight = 56f;
    private const float PagerButtonWidth = 300f;
    private const float ColumnGap = 28f;
    private const float RowHeight = 88f;
    private const float Socket = 80f;
    private const int FullSizeRows = 7; // more rows than this shrink to fit the same height
    private const float IconScale = 5f; // 12x12 icons fill 60 px of the 80 px socket

    private static readonly Color SocketBack = new Color32(0x31, 0x2a, 0x2f, 0xff);
    private static readonly Color LockedIcon = new Color(1f, 1f, 1f, 0.35f);

    /// <summary>
    /// The case on the wall above <paramref name="matCell"/> (its mat covers that cell). Returns the
    /// door that fires when the ball rolls onto the mat.
    /// </summary>
    public static ShopDoor Build(Transform parent, Vector2Int matCell, Ball ball, TMP_FontAsset font)
    {
        float x = matCell.x + 0.5f;
        float wallEdge = matCell.y + 1f;

        GameObject go = new GameObject("Trophy Case");
        go.transform.SetParent(parent, false);
        go.transform.position = new Vector2(x, wallEdge);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = HudArt.Default != null ? HudArt.Default.Find("TrophyCase") : null;
        ObstacleUtil.SortOnGround(sr, 2);

        WorldLabel.Create(go.transform, "TROPHIES", HeaderCentre, HeaderSize, sr, font, WorldLabel.Ink);
        WorldLabel.Create(go.transform, $"{Achievements.EarnedCount}/{Achievements.All.Length}", PlateCentre, PlateSize, sr, font,
                          WorldLabel.Ink);

        ShopDoor door = go.AddComponent<ShopDoor>();
        door.Setup(ball, new Rect(x - 0.8f, wallEdge - 1f, 1.6f, 1f));
        return door;
    }

    // ------------------------------------------------------------------ full screen

    /// <summary>Every achievement, earned or not. Esc, Enter or the button closes it; afterwards nothing is NEW.</summary>
    public static IEnumerator ShowScreen()
    {
        ChoiceScreen screen = ChoiceScreen.Shared;
        string title = $"TROPHY CASE  {Achievements.EarnedCount}/{Achievements.All.Length}";
        yield return screen.ShowPanel(title, "", PanelWidth,
                                      (body, width) => Pages(screen, body, width), "CLOSE", true, 0.4f);
        SaveData.MarkAchievementsSeen();
        yield return screen.Hide();
    }

    /// <summary>The whole list a page at a time, with the pager under it. Opens on the first page with something NEW.</summary>
    private static float Pages(ChoiceScreen screen, RectTransform body, float width)
    {
        TrophyPager pager = body.gameObject.AddComponent<TrophyPager>();
        float height = 0f;
        for (int i = 0; i < Achievements.All.Length; i += PageSize)
        {
            Achievement[] list = Achievements.All.Skip(i).Take(PageSize).ToArray();
            RectTransform page = Box(body, 0f, 0f, width, 0f);
            page.name = "Page";
            height = Mathf.Max(height, Grid(screen, page, width, list, Columns, true));
            pager.Pages.Add(page.gameObject);
            pager.HasNew.Add(list.Any(achievement => achievement.IsNew));
        }

        if (pager.Pages.Count == 1)
        {
            return height;
        }

        float y = height + 20f;
        PagerButton(screen, body, 0f, y, "< [A] BACK", () => pager.Turn(-1));
        PagerButton(screen, body, width - PagerButtonWidth, y, "NEXT [D] >", () => pager.Turn(1));
        pager.Label = screen.Text(Box(body, PagerButtonWidth, y, width - PagerButtonWidth * 2f, PagerHeight), 34f, ChoiceScreen.Steel,
                                  TextAlignmentOptions.Center, false);
        pager.Show(Mathf.Max(0, pager.HasNew.IndexOf(true)));
        return y + PagerHeight;
    }

    private static void PagerButton(ChoiceScreen screen, RectTransform body, float x, float y, string text, UnityAction turn)
    {
        RectTransform rect = Box(body, x, y, PagerButtonWidth, PagerHeight);
        rect.name = text;
        Image back = rect.gameObject.AddComponent<Image>();
        back.color = SocketBack;
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = back;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // the arrow keys turn pages
        button.onClick.AddListener(turn);
        screen.Text(rect, 34f, Color.white, TextAlignmentOptions.Center, false).text = text;
    }

    /// <summary>
    /// The results screen's follow-up: what this run earned and what that unlocked. The panel stays
    /// up afterwards (the caller fades out and reloads, or hides it).
    /// </summary>
    public static IEnumerator ShowUnlocks(ChoiceScreen screen, IReadOnlyList<Achievement> earned, string buttonLabel)
    {
        int columns = earned.Count > 5 ? 2 : 1;
        float width = columns == 1 ? 1000f : 1600f;
        string subtitle = HasUnlocks(earned) ? "NEW FOR YOUR NEXT RUN" : "";
        return screen.ShowPanel(earned.Count == 1 ? "TROPHY EARNED!" : $"{earned.Count} TROPHIES EARNED!", subtitle, width,
                                (body, inner) => Grid(screen, body, inner, earned, columns, false), buttonLabel, false, 0.4f);
    }

    private static bool HasUnlocks(IReadOnlyList<Achievement> earned)
    {
        foreach (Achievement achievement in earned)
        {
            if (achievement.Unlocks.Length > 0) return true;
        }

        return false;
    }

    private static float Grid(ChoiceScreen screen, RectTransform body, float width, IReadOnlyList<Achievement> list, int columns,
                              bool showNew)
    {
        float columnWidth = (width - ColumnGap * (columns - 1)) / columns;
        int rows = Mathf.CeilToInt(list.Count / (float)columns);
        float k = Mathf.Min(1f, FullSizeRows / (float)Mathf.Max(1, rows));
        for (int i = 0; i < list.Count; i++)
        {
            // Fill down each column first, so the list reads top to bottom like the catalogue.
            int column = i / rows;
            int row = i % rows;
            Entry(screen, body, column * (columnWidth + ColumnGap), row * RowHeight * k, columnWidth, list[i], showNew, k);
        }

        return (rows * RowHeight - (RowHeight - Socket)) * k;
    }

    /// <summary>One achievement. <paramref name="k"/> scales it down when the case is full (1 = full size).</summary>
    private static void Entry(ChoiceScreen screen, RectTransform body, float x, float y, float width, Achievement achievement,
                              bool showNew, float k)
    {
        float socket = Socket * k;
        float iconScale = IconScale * k;
        bool earned = achievement.IsEarned;
        Unlock? first = achievement.Unlocks.Length > 0 ? achievement.Unlocks[0] : (Unlock?)null;

        // Socket: what it unlocks (or a cup) once earned, a padlock until then.
        Image back = ChoiceScreen.Layer(Box(body, x, y, socket, socket), "Socket", null, SocketBack);
        back.raycastTarget = false;
        HudArt art = HudArt.Default;
        Sprite icon = earned
            ? (first.HasValue && first.Value.Icon != null ? first.Value.Icon : art != null ? art.Find("Trophy_Cup") : null)
            : art != null ? art.Find("Trophy_Lock") : null;
        if (icon != null)
        {
            RectTransform iconRect = Box(body, x + (socket - icon.rect.width * iconScale) / 2f,
                                         y + (socket - icon.rect.height * iconScale) / 2f,
                                         icon.rect.width * iconScale, icon.rect.height * iconScale);
            Image image = ChoiceScreen.Layer(iconRect, "Icon", icon, earned ? Color.white : LockedIcon);
            image.raycastTarget = false;
        }

        if (earned && first.HasValue && art != null)
        {
            Sprite cup = art.Find("Trophy_Cup");
            if (cup != null && first.Value.Icon != null)
            {
                // A small cup in the corner says "earned" whatever the unlock's icon looks like.
                Image badge = ChoiceScreen.Layer(Box(body, x + socket - 30f * k, y + socket - 30f * k, 36f * k, 36f * k), "Cup", cup, Color.white);
                badge.raycastTarget = false;
            }
        }

        float textX = x + socket + 16f;
        float textW = width - socket - 16f;
        string name = earned ? achievement.Name.ToUpperInvariant() : "???";
        if (showNew && achievement.IsNew)
        {
            name += $"  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Good)}>NEW</color>";
        }

        Label(screen, body, textX, y, textW, 32f * k, name, 30f * k, earned ? ChoiceScreen.Gold : ChoiceScreen.Muted);

        string hint = achievement.Hint.ToUpperInvariant();
        if (!earned && achievement.Count != null)
        {
            int count = Mathf.Min(achievement.Count(Achievements.Progress(false)), achievement.Goal);
            hint += $"  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Steel)}>{count}/{achievement.Goal}</color>";
        }

        Label(screen, body, textX, y + 32f * k, textW, 26f * k, hint, 22f * k, earned ? ChoiceScreen.Ice : ChoiceScreen.Steel);

        if (first.HasValue)
        {
            List<string> parts = new List<string>();
            foreach (Unlock unlock in achievement.Unlocks)
            {
                parts.Add($"{unlock.Name.ToUpperInvariant()} ({unlock.KindLabel})");
            }

            string line = (earned ? "UNLOCKED: " : "UNLOCKS: ") + string.Join(" + ", parts);
            Label(screen, body, textX, y + 58f * k, textW, 26f * k, line, 22f * k, earned ? first.Value.Accent : ChoiceScreen.Muted);
        }
    }

    private static RectTransform Box(RectTransform body, float x, float y, float w, float h)
    {
        RectTransform rect = ChoiceScreen.NewRect("Box", body);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static void Label(ChoiceScreen screen, RectTransform body, float x, float y, float w, float h, string text, float size,
                              Color colour)
    {
        TextMeshProUGUI label = screen.Text(Box(body, x, y, w, h), size, colour, TextAlignmentOptions.MidlineLeft, false);
        label.text = text;
        label.enableAutoSizing = true; // long unlock lines shrink rather than spill into the next column
        label.fontSizeMin = size * 0.6f;
        label.fontSizeMax = size;
    }
}

/// <summary>Turns the trophy case's pages: A/D, the arrow keys or its buttons, round and round.</summary>
public class TrophyPager : MonoBehaviour
{
    public readonly List<GameObject> Pages = new List<GameObject>();
    public readonly List<bool> HasNew = new List<bool>();
    public TextMeshProUGUI Label;

    private int current;

    public void Turn(int by) => Show((current + by + Pages.Count) % Pages.Count);

    public void Show(int page)
    {
        current = page;
        for (int i = 0; i < Pages.Count; i++)
        {
            Pages[i].SetActive(i == page);
        }

        HasNew[page] = false; // seen now
        Label.text = $"PAGE {page + 1}/{Pages.Count}";
        int next = HasNew.IndexOf(true);
        if (next >= 0)
        {
            Label.text += $"  <color=#{ColorUtility.ToHtmlStringRGB(ChoiceScreen.Good)}>NEW ON PAGE {next + 1}</color>";
        }
    }

    private void Update()
    {
        if (Pages.Count < 2)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
        {
            Turn(1);
        }
        else if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
        {
            Turn(-1);
        }
    }
}
