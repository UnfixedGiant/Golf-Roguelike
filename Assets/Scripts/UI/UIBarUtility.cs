using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Helpers for the RectMask2D-clipped health / XP bars.
/// </summary>
public static class UIBarUtility
{
    /// <summary>
    /// Show <paramref name="percent"/> of the bar. start/end are where the fill region begins and ends
    /// in the bar art (as a fraction of its width), so the bar empties exactly at the frame's edge.
    /// </summary>
    public static void SetFill(RectMask2D mask, float fullWidth, float start, float end, float percent)
    {
        float visible = Mathf.Lerp(start, end, Mathf.Clamp01(percent));
        Vector4 padding = mask.padding;
        float right = fullWidth * (1f - visible);
        if (padding.z != right) // setting it makes the mask notify all its children
        {
            padding.z = right;
            mask.padding = padding;
        }
    }

    /// <summary>
    /// Duplicate the fill (mask + image) directly behind the original and tint it. Used for the
    /// health bar's lagging damage trail and the XP bar's dark track, without editing the scene.
    /// </summary>
    public static RectMask2D CloneBehind(RectMask2D mask, Color tint, string name)
    {
        GameObject clone = Object.Instantiate(mask.gameObject, mask.transform.parent);
        clone.name = name;
        clone.transform.SetSiblingIndex(mask.transform.GetSiblingIndex());

        foreach (Graphic graphic in clone.GetComponentsInChildren<Graphic>(true))
        {
            graphic.color = tint;
            graphic.raycastTarget = false;
        }

        return clone.GetComponent<RectMask2D>();
    }

    /// <summary>Frame-rate independent exponential smoothing.</summary>
    public static float Smooth(float current, float target, float speed, float deltaTime)
    {
        float next = Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * deltaTime));
        return Mathf.Abs(next - target) < 0.001f ? target : next;
    }
}
