using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// One item on a ShopScreen shelf: appear, hover and selection animation, plus a pop when it is
/// bought or equipped. Unscaled time, like the choice cards. The root keeps its layout slot; only
/// <see cref="Visual"/> moves. The selected slot glows and its preview bobs one art pixel.
/// </summary>
public class ShopSlot : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float AppearTime = 0.28f;
    private const float PopTime = 0.3f;
    private const float BobStep = 0.45f;

    public RectTransform Visual;
    public CanvasGroup Group;
    public Image Glow;
    public RectTransform Preview;
    public TextMeshProUGUI Status;
    public Image Coin;
    public Image[] Pips;
    public bool Selected;

    private float appearAt = float.MaxValue;
    private float appear;
    private float hover;
    private float select;
    private float pop = 1f;
    private bool hovered;
    private Vector2 previewHome;

    public void Appear(float delay)
    {
        appearAt = Time.unscaledTime + delay;
        appear = 0f;
        if (Preview != null)
        {
            previewHome = Preview.anchoredPosition;
        }

        Apply();
    }

    public void Pop()
    {
        pop = 0f;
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

        hover = Mathf.MoveTowards(hover, hovered ? 1f : 0f, dt * 8f);
        select = Mathf.MoveTowards(select, Selected ? 1f : 0f, dt * 8f);
        pop = Mathf.Min(1f, pop + dt / PopTime);
        Apply();
    }

    private void Apply()
    {
        float k = appear;
        float easeOut = 1f - Mathf.Pow(1f - k, 3f);
        float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
        float lift = Mathf.Max(hover, select);
        lift = Mathf.SmoothStep(0f, 1f, lift);

        float scale = Mathf.Lerp(0.85f, 1f, back) * (1f + 0.04f * lift) * (1f + 0.14f * Mathf.Sin(pop * Mathf.PI));
        Visual.localScale = Vector3.one * Mathf.Max(0.01f, scale);
        Visual.anchoredPosition = new Vector2(0f, (1f - easeOut) * -100f + 12f * lift);
        Group.alpha = Mathf.Clamp01(k * 2.5f);

        if (Glow != null)
        {
            Color c = Glow.color;
            c.a = Mathf.Max(0.9f * select, 0.45f * hover);
            Glow.color = c;
        }

        if (Preview != null)
        {
            bool up = Selected && Mathf.FloorToInt(Time.unscaledTime / BobStep) % 2 == 0;
            Preview.anchoredPosition = previewHome + new Vector2(0f, up ? ShopScreen.ArtScale : 0f);
        }
    }
}
