using TMPro;
using UnityEngine;

/// <summary>World-space text painted onto clubhouse art (the shop's name board, course signs).</summary>
public static class WorldLabel
{
    public static readonly Color Ink = new Color32(0x45, 0x28, 0x3c, 0xff); // dark plum, reads on wood

    /// <summary>
    /// Text that shrinks to fit a <paramref name="box"/> (world units) centred at
    /// <paramref name="localCentre"/>, drawn just above <paramref name="over"/>.
    /// </summary>
    public static TextMeshPro Create(Transform parent, string text, Vector2 localCentre, Vector2 box,
                                     SpriteRenderer over, TMP_FontAsset font, Color colour)
    {
        GameObject go = new GameObject($"Label ({text})", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.localPosition = localCentre;
        rect.sizeDelta = box;

        TextMeshPro label = go.AddComponent<TextMeshPro>();
        if (font != null)
        {
            label.font = font;
        }

        label.text = text;
        label.color = colour.linear; // world text skips the sRGB conversion UI text gets, and came out washed out
        label.alignment = TextAlignmentOptions.Center;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Overflow;
        label.enableAutoSizing = true;
        label.fontSizeMin = 0.5f;
        label.fontSizeMax = 12f;
        label.margin = Vector4.zero;

        if (over != null)
        {
            label.sortingLayerID = over.sortingLayerID;
            label.sortingOrder = over.sortingOrder + 1;
        }

        return label;
    }
}
