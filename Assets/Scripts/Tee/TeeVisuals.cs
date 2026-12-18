using UnityEngine;

/// <summary>
/// Sprite animation for the Golf Tee enemy, driven by TeeEnemy's state:
///  - idle: slow two-frame "breathing" bob with an occasional blink
///  - wind-up: squashed, glowing eyes, shaking (the telegraph before a dash)
///  - dash: stretched with speed lines
///  - death: a one-shot burst left behind where the tee was
/// Hit flashing is handled separately by DamageFlash.
/// </summary>
public class TeeVisuals : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TeeEnemy tee;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private HealthController health;

    [Header("Frames")]
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite blinkFrame;
    [SerializeField] private Sprite[] windupFrames;
    [SerializeField] private Sprite dashFrame;
    [SerializeField] private Sprite[] deathFrames;

    [Header("Timing")]
    [SerializeField] private float idleFps = 3f;
    [SerializeField] private float windupFps = 20f;
    [SerializeField] private float deathFps = 10f;
    [SerializeField] private Vector2 blinkInterval = new Vector2(1.8f, 4f);
    [SerializeField] private float blinkDuration = 0.12f;

    [Header("Death")]
    [SerializeField] private float deathShake = 0.12f;

    private float time;
    private float nextBlink;
    private float blinkUntil;

    private void Reset()
    {
        tee = GetComponent<TeeEnemy>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        health = GetComponent<HealthController>();
    }

    private void Awake()
    {
        if (tee == null) tee = GetComponent<TeeEnemy>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (health == null) health = GetComponent<HealthController>();
    }

    private void OnEnable()
    {
        // Desynchronise tees spawned together so they don't bob in lockstep.
        time = Random.value * 2f;
        nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        if (health != null) health.OnDeath.AddListener(HandleDeath);
    }

    private void OnDisable()
    {
        if (health != null) health.OnDeath.RemoveListener(HandleDeath);
    }

    private void Update()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        // A frozen tee holds its pose; a chilled one animates slower.
        float speed = EnemyStatus.SpeedOf(this);
        time += Time.deltaTime * speed;
        if (speed <= 0f)
        {
            return;
        }

        if (tee != null && tee.IsWindingUp && windupFrames != null && windupFrames.Length > 0)
        {
            spriteRenderer.sprite = windupFrames[Mathf.FloorToInt(time * windupFps) % windupFrames.Length];
            return;
        }

        if (tee != null && tee.IsDashing && dashFrame != null)
        {
            spriteRenderer.sprite = dashFrame;
            return;
        }

        if (Time.time >= nextBlink)
        {
            blinkUntil = Time.time + blinkDuration;
            nextBlink = Time.time + Random.Range(blinkInterval.x, blinkInterval.y);
        }

        if (Time.time < blinkUntil && blinkFrame != null)
        {
            spriteRenderer.sprite = blinkFrame;
            return;
        }

        if (idleFrames != null && idleFrames.Length > 0)
        {
            spriteRenderer.sprite = idleFrames[Mathf.FloorToInt(time * idleFps) % idleFrames.Length];
        }
    }

    private void HandleDeath()
    {
        if (deathFrames != null && deathFrames.Length > 0 && spriteRenderer != null)
        {
            SpriteFx fx = SpriteFx.Spawn(deathFrames, transform.position, deathFps,
                                         spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder);
            if (fx != null)
            {
                fx.transform.rotation = transform.rotation;
            }
        }

        GameFeel.Shake(deathShake);
    }
}
