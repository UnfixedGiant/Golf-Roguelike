using UnityEngine;

/// <summary>
/// Flag stick in the cup. Shows a still frame (the waving animation is optional and off by
/// default) and fades out as the ball approaches so it never hides the putt.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class FlagPin : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [Tooltip("Cycle the frames (waving flag). Off = a single still frame.")]
    [SerializeField] private bool animate = false;
    [SerializeField] private float fps = 7f;
    [SerializeField] private float fadeStartDistance = 2.5f;
    [SerializeField] private float fadeEndDistance = 1f;
    [SerializeField, Range(0f, 1f)] private float minAlpha = 0.3f;
    [SerializeField] private float fadeSpeed = 8f;

    private SpriteRenderer spriteRenderer;
    private Transform ball;
    private float time;
    private float alpha = 1f;

    public void Setup(Sprite[] flagFrames, Transform ballTransform)
    {
        frames = flagFrames;
        ball = ballTransform;
        if (spriteRenderer != null && frames != null && frames.Length > 0)
        {
            spriteRenderer.sprite = frames[0];
        }
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (animate && frames != null && frames.Length > 1)
        {
            time += Time.deltaTime;
            spriteRenderer.sprite = frames[Mathf.FloorToInt(time * fps) % frames.Length];
        }

        float target = 1f;
        if (ball != null)
        {
            float d = Vector2.Distance(ball.position, transform.position);
            float t = Mathf.InverseLerp(fadeEndDistance, fadeStartDistance, d);
            target = Mathf.Lerp(minAlpha, 1f, t);
        }

        alpha = Mathf.Lerp(alpha, target, 1f - Mathf.Exp(-fadeSpeed * Time.deltaTime));
        Color c = spriteRenderer.color;
        c.a = alpha;
        spriteRenderer.color = c;
    }
}
