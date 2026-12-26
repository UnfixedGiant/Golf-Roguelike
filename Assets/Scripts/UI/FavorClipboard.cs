using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UiKit;

/// <summary>
/// The look of a favor hand on the ChoiceScreen: a scorecard on a clipboard with one line per favor, each with its
/// key, icon, name, what it does, the value before and after, and a tick box per stack. Picking a line rings it in
/// pencil, banishing one crosses it out (ChoiceCard.Flat). ChoiceScreen runs the picking, keys and buttons.
/// Everything is placed in art pixels of the board (Clip_Board in Resources/HudArt), counted from its top-left.
/// </summary>
public static class FavorClipboard
{
    private const float Px = 6f; // screen px per art px
    private const float BoardTop = 22f, BoardW = 218f, BoardH = 122f;
    private const float LinesX = 9f, LinesY = 32f, LinesW = 200f, LinesH = 80f; // the paper under the green strip
    private const float MaxLineH = 26f;
    // The columns: key | icon | name and text | value | tick boxes.
    private static readonly float[] Rules = { 13f, 34f, 110f, 155f };

    public const float LineWidth = LinesW * Px;

    public static readonly Color Soft = new Color32(0x85, 0x76, 0x6e, 0xff);
    public static readonly Color Red = new Color32(0xac, 0x32, 0x32, 0xff);
    private static readonly Color Ink = new Color32(0x3a, 0x30, 0x44, 0xff);
    private static readonly Color RareInk = new Color32(0x35, 0x66, 0xc9, 0xff);
    private static readonly Color EpicInk = new Color32(0xa3, 0x40, 0x8c, 0xff);
    private static readonly Color LineColour = new Color32(0xb9, 0xa4, 0x88, 0xff);
    private static readonly Color RuleColour = new Color32(0xdc, 0xc9, 0xa6, 0xff);
    private static readonly Color Highlight = new Color32(0xff, 0xf8, 0xd8, 0x00); // ChoiceCard fades it in

    /// <summary>A line's height when <paramref name="count"/> of them share the paper.</summary>
    public static float LineHeight(int count) => Mathf.Min(MaxLineH, Mathf.Floor(LinesH / Mathf.Max(1, count))) * Px;

    /// <summary>The board, with <paramref name="strip"/>'s left, middle and right texts. Returns the column the lines go in.</summary>
    public static RectTransform Build(RectTransform content, TMP_FontAsset font, string[] strip)
    {
        Image board = ChoiceScreen.Layer(content, "Clipboard", HudArt.Default.Find("Clip_Board"), Color.white);
        RectTransform rect = board.rectTransform;
        // On a screen lower than 1080 (wide ones) it shrinks to stay clear of the buttons.
        float fit = Mathf.Min(1f, content.rect.height / 1080f);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(BoardW, BoardH) * Px;
        rect.anchoredPosition = new Vector2(0f, -BoardTop * Px * fit);
        rect.localScale = Vector3.one * fit;

        Write(rect, font, strip[0], 48f, Color.white, TextAlignmentOptions.MidlineLeft, 14f, 19f, 190f, 11f);
        Write(rect, font, strip[1], 32f, ChoiceScreen.Ice, TextAlignmentOptions.Center, 9f, 19f, 200f, 11f);
        Write(rect, font, strip[2], 48f, ChoiceScreen.Gold, TextAlignmentOptions.MidlineRight, 14f, 19f, 190f, 11f);

        RectTransform lines = Box(rect, LinesX, LinesY, LinesW, LinesH);
        lines.name = "Lines";
        VerticalLayoutGroup layout = lines.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        return lines;
    }

    public static void DrawLine(ChoiceCard card, TMP_FontAsset font, ChoiceScreen.Card data, int number, float height)
    {
        RectTransform line = card.Visual;
        float h = height / Px, middle = Mathf.Floor(h / 2f);
        Color ink = data.Rarity == CardRarity.Epic ? EpicInk : data.Rarity == CardRarity.Rare ? RareInk : Ink;

        card.Flat = true;
        card.Glow = Fill(line, 0f, 0f, LinesW, h - 1f, Highlight);
        Fill(line, 0f, h - 1f, LinesW, 1f, LineColour);
        foreach (float x in Rules)
        {
            Fill(line, x, 0f, 1f, h - 1f, RuleColour);
        }

        card.Hint = Write(line, font, number.ToString(), 48f, Soft, TextAlignmentOptions.Center, 0f, 0f, 13f, h - 1f);

        RectTransform icon = Picture(line, data.Icon, 16f, middle - 8f, 16f, 16f).rectTransform; // 8 px per icon pixel
        card.Icon = icon;
        card.BobHeight = 8f;

        string rarity = data.Rarity == CardRarity.Common ? "" : $"  <size=32>{Rarity.Word(data.Rarity).ToUpperInvariant()}</size>";
        Write(line, font, data.Title.ToUpperInvariant() + rarity, 48f, ink, TextAlignmentOptions.MidlineLeft, 39f, middle - 9f, 71f, 9f);
        TextMeshProUGUI body = Write(line, font, data.Body.ToUpperInvariant(), 32f, Soft, TextAlignmentOptions.MidlineLeft, 39f, middle + 1f, 70f, 7f);
        body.enableAutoSizing = true;
        body.fontSizeMin = 24f;
        body.fontSizeMax = 32f;

        if (data.Now != null)
        {
            Write(line, font, data.Now, 40f, Soft, TextAlignmentOptions.MidlineRight, 111f, 0f, 16f, h - 1f);
            Write(line, font, ">", 40f, Soft, TextAlignmentOptions.Center, 127f, 0f, 7f, h - 1f);
            Write(line, font, data.Next, 48f, ink, TextAlignmentOptions.MidlineLeft, 135f, 0f, 20f, h - 1f);
        }

        if (data.MaxLevel > 0)
        {
            DrawBoxes(card, data, middle);
        }
        else
        {
            Write(line, font, data.Footer, 40f, Ink, TextAlignmentOptions.Center, 156f, 0f, 44f, h - 1f);
        }

        card.PickFrames = Frames("Clip_Ring", 6);
        card.BanishFrames = Frames("Clip_Strike", 3);
        card.Mark = Picture(line, card.PickFrames[0], -3f, middle - 12f, 206f, 23f);
        card.Mark.enabled = false;
    }

    /// <summary>A box per stack: ticked for the ones owned, faintly for the one this pick adds.</summary>
    private static void DrawBoxes(ChoiceCard card, ChoiceScreen.Card data, float middle)
    {
        const float step = 8f;
        card.PipOn = HudArt.Default.Find("Clip_BoxTicked");
        card.PipOff = HudArt.Default.Find("Clip_BoxNext");
        float x = 178f - Mathf.Floor(data.MaxLevel * step / 2f);
        for (int i = 0; i < data.MaxLevel; i++)
        {
            Sprite sprite = i < data.Level ? card.PipOn : i == data.Level ? card.PipOff : HudArt.Default.Find("Clip_Box");
            Image box = Picture(card.Visual, sprite, x + i * step, middle - 5f, 8f, 8f);
            if (i == data.Level)
            {
                card.NextPips = new[] { box };
            }
        }
    }

    // ------------------------------------------------------------------ building helpers, in art pixels

    private static RectTransform Box(RectTransform parent, float x, float y, float w, float h) =>
        NewBox(parent, x * Px, y * Px, w * Px, h * Px);

    private static Image Fill(RectTransform parent, float x, float y, float w, float h, Color colour) =>
        Picture(parent, null, x, y, w, h, colour);

    private static Image Picture(RectTransform parent, Sprite sprite, float x, float y, float w, float h, Color? colour = null)
    {
        Image image = Box(parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour ?? Color.white;
        image.raycastTarget = false;
        return image;
    }

    private static TextMeshProUGUI Write(RectTransform parent, TMP_FontAsset font, string text, float size, Color colour,
                                         TextAlignmentOptions alignment, float x, float y, float w, float h)
    {
        TextMeshProUGUI label = NewText(Box(parent, x, y, w, h), font, size, colour, alignment);
        label.text = text;
        return label;
    }

    private static Sprite[] Frames(string name, int count)
    {
        Sprite[] frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            frames[i] = HudArt.Default.Find(name + i);
        }

        return frames;
    }
}
