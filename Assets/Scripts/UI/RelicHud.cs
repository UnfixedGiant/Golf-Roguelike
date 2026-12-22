using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The run's relics as rows of icons under the health bar, in the order they were found.
/// Built at runtime on the course HUD's canvas.
/// </summary>
public class RelicHud : MonoBehaviour
{
    // The health bar is 480x96 at 28 px from the corner.
    private const float Left = 28f;
    private const float Top = 28f + 96f + 14f;
    private const float IconSize = 48f; // 12 px art at 4 screen px each
    private const float Step = IconSize + 6f;
    private const int PerRow = 9;

    private int shown;

    public static void Create(CourseHud hud)
    {
        RectTransform root = ChoiceScreen.NewRect("Relics", hud.transform);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = new Vector2(Left, -Top);
        root.gameObject.AddComponent<RelicHud>();
    }

    private void LateUpdate()
    {
        for (; shown < RunState.Relics.Count; shown++)
        {
            Image icon = ChoiceScreen.Layer((RectTransform)transform, "Relic", Relics.Icon(RunState.Relics[shown]), Color.white);
            RectTransform rect = icon.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(IconSize, IconSize);
            rect.anchoredPosition = new Vector2(Step * (shown % PerRow), -Step * (shown / PerRow));
        }
    }
}
