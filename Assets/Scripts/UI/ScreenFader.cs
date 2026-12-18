using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen fade used between holes. Creates its own overlay canvas; uses unscaled time.
/// Usage: yield return ScreenFader.Instance.FadeOut(0.35f);
/// </summary>
public class ScreenFader : MonoBehaviour
{
    private static ScreenFader instance;

    private CanvasGroup group;

    public static ScreenFader Instance
    {
        get
        {
            if (instance == null)
            {
                instance = Create();
            }

            return instance;
        }
    }

    private static ScreenFader Create()
    {
        GameObject go = new GameObject("Screen Fader");
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        go.AddComponent<GraphicRaycaster>();

        ScreenFader fader = go.AddComponent<ScreenFader>();
        fader.group = go.AddComponent<CanvasGroup>();
        fader.group.alpha = 0f;
        fader.group.blocksRaycasts = false;

        GameObject imageGo = new GameObject("Black");
        imageGo.transform.SetParent(go.transform, false);
        Image image = imageGo.AddComponent<Image>();
        image.color = new Color32(0x1c, 0x13, 0x1a, 0xff); // the palette's outline colour
        RectTransform rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        return fader;
    }

    public void SetAlpha(float alpha)
    {
        group.alpha = alpha;
        group.blocksRaycasts = alpha > 0.01f;
    }

    public IEnumerator FadeOut(float duration)
    {
        return Fade(1f, duration);
    }

    public IEnumerator FadeIn(float duration)
    {
        return Fade(0f, duration);
    }

    private IEnumerator Fade(float target, float duration)
    {
        float start = group.alpha;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            k = k * k * (3f - 2f * k); // smoothstep
            SetAlpha(Mathf.Lerp(start, target, k));
            yield return null;
        }

        SetAlpha(target);
    }
}
