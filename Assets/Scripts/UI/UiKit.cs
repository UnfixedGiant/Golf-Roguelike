using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Building blocks for the screens and HUD parts built in code (<c>using static UiKit</c>).</summary>
public static class UiKit
{
    /// <summary>A canvas drawn over the course, laid out at 1920x1080.</summary>
    public static void AddOverlayCanvas(GameObject go, int sortingOrder)
    {
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    public static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <summary>A w x h rect at (x, y) from the parent's top-left.</summary>
    public static RectTransform NewBox(Transform parent, float x, float y, float w, float h)
    {
        RectTransform rect = NewRect("Box", parent);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    /// <summary>Fit a rect to a part of its parent, in fractions of the parent's size.</summary>
    public static void Place(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
    {
        rect.anchorMin = new Vector2(xMin, yMin);
        rect.anchorMax = new Vector2(xMax, yMax);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public static void Stretch(RectTransform rect) => Place(rect, 0f, 0f, 1f, 1f);

    /// <summary>A text filling <paramref name="parent"/>. A wrapping one shrinks to fit rather than spill out.</summary>
    public static TextMeshProUGUI NewText(Transform parent, TMP_FontAsset font, float size, Color colour,
                                          TextAlignmentOptions alignment, bool wrap = false)
    {
        RectTransform rect = NewRect("Text", parent);
        Stretch(rect);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }

        text.fontSize = size;
        text.color = colour;
        text.alignment = alignment;
        text.enableWordWrapping = wrap;
        text.raycastTarget = false;
        if (wrap)
        {
            text.enableAutoSizing = true;
            text.fontSizeMin = size * 0.6f;
            text.fontSizeMax = size;
        }

        return text;
    }
}
