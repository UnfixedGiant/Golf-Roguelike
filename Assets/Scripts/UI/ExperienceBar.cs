using UnityEngine;
using UnityEngine.UI;

public class ExperienceBar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ExperienceController playerEXPController;
    [SerializeField] private RectMask2D rectMask;

    [Header("Fill Region (fraction of the bar art's width)")]
    [SerializeField, Range(0f, 1f)] private float fillStart = 9f / 96f;
    [SerializeField, Range(0f, 1f)] private float fillEnd = 87f / 96f;

    [Header("Layout")]
    [Tooltip("Gap between the bar and the bottom of the screen, in canvas pixels (the health bar and course HUD use 28).")]
    [SerializeField] private float bottomMargin = 28f;

    [Header("Animation")]
    [SerializeField] private float fillSpeed = 8f;
    [Tooltip("Dark track drawn behind the fill so the empty part of the bar reads clearly. Kept opaque so the grass never shows through.")]
    [SerializeField] private Color trackTint = new Color(0.16f, 0.13f, 0.22f, 1f);

    private RectMask2D trackMask;
    private float fullWidth;
    private float shown;
    private int pendingLevelUps;

    private void Start()
    {
        RectTransform bar = (RectTransform)transform;
        bar.anchoredPosition = new Vector2(bar.anchoredPosition.x, bottomMargin);

        fullWidth = rectMask.GetComponent<RectTransform>().rect.width;

        // Only the right edge of the mask moves. Any left padding would clip the start of the
        // fill and track, leaving a see-through gap at the left end of the bar.
        Vector4 padding = rectMask.padding;
        padding.x = 0f;
        rectMask.padding = padding;

        trackMask = UIBarUtility.CloneBehind(rectMask, trackTint, "Track");
        UIBarUtility.SetFill(trackMask, fullWidth, fillStart, fillEnd, 1f);

        playerEXPController.OnLevelUp.AddListener(QueueWrap);
        shown = playerEXPController.ExperienceProgressPercentage;
        UIBarUtility.SetFill(rectMask, fullWidth, fillStart, fillEnd, shown);
    }

    private void OnDestroy()
    {
        if (playerEXPController != null)
        {
            playerEXPController.OnLevelUp.RemoveListener(QueueWrap);
        }
    }

    private void QueueWrap()
    {
        pendingLevelUps++;
    }

    // Unscaled so the fill animates even while the level-up menu pauses the game.
    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (pendingLevelUps > 0)
        {
            // Fill to the end first, then wrap round to the leftover XP.
            shown = UIBarUtility.Smooth(shown, 1f, fillSpeed * 1.5f, dt);
            if (shown >= 0.995f)
            {
                shown = 0f;
                pendingLevelUps--;
            }
        }
        else
        {
            shown = UIBarUtility.Smooth(shown, playerEXPController.ExperienceProgressPercentage, fillSpeed, dt);
        }

        UIBarUtility.SetFill(rectMask, fullWidth, fillStart, fillEnd, shown);
    }
}
