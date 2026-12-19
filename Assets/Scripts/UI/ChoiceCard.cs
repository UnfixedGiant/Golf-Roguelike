using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Appear, hover and pick animation for one ChoiceScreen card. Runs on unscaled time because
/// the screen pauses the game. The root keeps its layout slot; only <see cref="Visual"/> moves.
/// Pixel details move in whole art pixels: the icon bobs one pixel, the next level pips blink,
/// and the accent glow fades in on hover. Epic cards get a glint that sweeps across now and then.
/// </summary>
public class ChoiceCard : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float AppearTime = 0.32f;
    private const float DismissTime = 0.22f;

    private const float BobStep = 0.5f;      // seconds per icon bob frame
    private const float BlinkStep = 0.3f;    // seconds per next-pip blink frame
    private const float ShineStep = 0.045f;  // seconds per shine frame
    private const float ShinePause = 1.6f;   // seconds between sweeps

    public RectTransform Visual;
    /// <summary>The key hint under the card ("[1]"); ChoiceScreen rewrites it in banish mode.</summary>
    public TextMeshProUGUI Hint;
    public CanvasGroup Group;
    public Image Glow;
    public RectTransform Icon;
    /// <summary>The pips this pick fills (more than one on Rare and Epic blessing cards).</summary>
    public Image[] NextPips;
    public Sprite PipOn;
    public Sprite PipOff;
    public Image Shine;
    public Sprite[] ShineFrames;

    private float phase;
    private Vector2 iconHome;

    private float appearAt = float.MaxValue;
    private float appear;
    private float hover;
    private bool hovered;
    private bool dismissing;
    private bool chosen;
    private float dismiss;

    public bool Interactable => !dismissing && appear >= 1f;

    public void Appear(float delay, int index = 0)
    {
        phase = index * 0.17f; // cards in a row don't bob in lockstep
        if (Icon != null)
        {
            iconHome = Icon.anchoredPosition;
        }

        appearAt = Time.unscaledTime + delay;
        appear = 0f;
        Apply();
    }

    /// <summary>The pick is made: the chosen card pops, the others drop away.</summary>
    public void Dismiss(bool wasChosen)
    {
        dismissing = true;
        chosen = wasChosen;
    }

    public void OnPointerEnter(PointerEventData eventData) => hovered = true;
    public void OnPointerExit(PointerEventData eventData) => hovered = false;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Time.unscaledTime >= appearAt)
        {
            appear = Mathf.Min(1f, appear + dt / AppearTime);
        }

        hover = Mathf.MoveTowards(hover, hovered && !dismissing ? 1f : 0f, dt * 8f);
        if (dismissing)
        {
            dismiss = Mathf.Min(1f, dismiss + dt / DismissTime);
        }

        Apply();
    }

    private void Apply()
    {
        float k = appear;
        float easeOut = 1f - Mathf.Pow(1f - k, 3f);
        // Overshoot ("back out"), the same pop the HUD banners use.
        float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
        float h = hover * hover * (3f - 2f * hover);

        float scale = Mathf.Lerp(0.85f, 1f, back) * (1f + 0.06f * h);
        float y = (1f - easeOut) * -140f + 14f * h;
        float alpha = Mathf.Clamp01(k * 2.5f);

        if (dismissing)
        {
            if (chosen)
            {
                scale *= 1f + 0.12f * Mathf.Sin(dismiss * Mathf.PI);
            }
            else
            {
                alpha *= 1f - dismiss;
                y -= 60f * dismiss * dismiss;
            }
        }

        Visual.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        Visual.anchoredPosition = new Vector2(0f, y);
        Group.alpha = alpha;

        if (Glow != null)
        {
            float glow = dismissing && chosen ? 1f - dismiss * 0.5f : 0.85f * h;
            Color c = Glow.color;
            c.a = glow;
            Glow.color = c;
        }

        float t = Time.unscaledTime + phase;
        if (Icon != null)
        {
            // One art pixel up and down; faster while hovered.
            float step = hovered ? BobStep * 0.5f : BobStep;
            bool up = Mathf.FloorToInt(t / step) % 2 == 0;
            Icon.anchoredPosition = iconHome + new Vector2(0f, up ? ChoiceScreen.ArtScale : 0f);
        }

        if (NextPips != null)
        {
            // The levels this pick adds blink between filled and empty; owned pips stay steady.
            bool lit = dismissing || Mathf.FloorToInt(t / BlinkStep) % 2 == 0;
            foreach (Image pip in NextPips)
            {
                if (PipOn != null && PipOff != null)
                {
                    pip.sprite = lit ? PipOn : PipOff;
                }
                else
                {
                    pip.color = lit ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                }
            }
        }

        if (Shine != null && ShineFrames != null && ShineFrames.Length > 0)
        {
            // A sweep, then a pause. The first sweep waits for the card to land.
            float sweep = ShineFrames.Length * ShineStep;
            float since = Time.unscaledTime - appearAt - AppearTime;
            int frame = since < 0f ? -1 : Mathf.FloorToInt(Mathf.Repeat(since + phase, sweep + ShinePause) / ShineStep);
            bool showing = !dismissing && frame >= 0 && frame < ShineFrames.Length;
            Shine.enabled = showing;
            if (showing)
            {
                Shine.sprite = ShineFrames[frame];
            }
        }
    }
}
