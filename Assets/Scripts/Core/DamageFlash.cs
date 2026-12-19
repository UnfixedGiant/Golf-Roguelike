using UnityEngine;

/// <summary>
/// Flashes sprites a solid colour when the HealthController takes (non-lethal) damage.
/// - Enemies / bosses: a quick white "pop" then a red flash.
/// - Player: a white pop, a tinted flash, then a soft tinted pulse while invincibility frames last.
/// The Sprite Flash shader leaves dark outline pixels alone, so flashing never erases the sprite.
/// Uses the "Golf Roguelike/Sprite Flash" shader through a MaterialPropertyBlock, so every
/// renderer flashes independently while still sharing one material.
/// </summary>
public class DamageFlash : MonoBehaviour
{
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor");
    private static readonly int FlashAmountId = Shader.PropertyToID("_FlashAmount");

    [Header("References")]
    [SerializeField] private HealthController health;
    [Tooltip("Renderers to flash. Leave empty to use every SpriteRenderer on this object and its children.")]
    [SerializeField] private SpriteRenderer[] renderers;
    [Tooltip("Material using the Sprite Flash shader. Applied to the renderers on Awake.")]
    [SerializeField] private Material flashMaterial;

    [Header("Hit Pop")]
    [SerializeField] private Color popColor = Color.white;
    [SerializeField] private float popDuration = 0.05f;

    [Header("Flash")]
    [SerializeField] private Color flashColor = new Color(1f, 0.3f, 0.3f, 1f);
    [SerializeField] private float flashDuration = 0.12f;
    [SerializeField, Range(0f, 1f)] private float flashStrength = 0.85f;

    [Header("Invincibility Pulse")]
    [SerializeField] private bool pulseWhileInvincible = false;
    [SerializeField] private Color pulseColor = Color.white;
    [SerializeField, Range(0f, 1f)] private float pulseStrength = 0.5f;
    [SerializeField] private float pulseInterval = 0.09f;

    private MaterialPropertyBlock block;
    private Color statusColour = Color.white;
    private float statusAmount;
    private Color eliteColour = Color.white;
    private float eliteAmount;
    private float timer = -1f;
    private float lastAmount = -1f;
    private Color lastColor;

    private void Reset()
    {
        health = GetComponent<HealthController>();
    }

    private void Awake()
    {
        if (health == null)
        {
            health = GetComponent<HealthController>();
        }

        if (renderers == null || renderers.Length == 0)
        {
            renderers = GetComponentsInChildren<SpriteRenderer>(true);
        }

        if (flashMaterial != null)
        {
            foreach (SpriteRenderer sr in renderers)
            {
                sr.sharedMaterial = flashMaterial;
            }
        }

        block = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.OnDamaged.AddListener(Flash);
        }
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.OnDamaged.RemoveListener(Flash);
        }

        timer = -1f;
        Apply(Color.white, 0f);
    }

    /// <summary>
    /// A resting tint shown whenever no hit flash is playing (frozen or chilled enemies).
    /// Amount 0 clears it. DamageFlash owns the flash properties, so status effects go through here.
    /// </summary>
    public void SetStatusTint(Color colour, float amount)
    {
        statusColour = colour;
        statusAmount = Mathf.Clamp01(amount);
    }

    /// <summary>
    /// An elite's slow gold shimmer, shown under everything else (hit flash, then status tints).
    /// Amount 0 clears it.
    /// </summary>
    public void SetEliteTint(Color colour, float amount)
    {
        eliteColour = colour;
        eliteAmount = Mathf.Clamp01(amount);
    }

    /// <summary>Play the hit flash (also callable from other scripts, e.g. a boss phase change).</summary>
    public void Flash()
    {
        timer = 0f;
    }

    private void Update()
    {
        Color colour = Color.white;
        float amount = 0f;

        if (timer >= 0f)
        {
            // Unscaled so the flash still shows during hit-stop.
            timer += Time.unscaledDeltaTime;

            if (timer < popDuration)
            {
                colour = popColor;
                amount = 1f;
            }
            else if (timer < popDuration + flashDuration)
            {
                float t = (timer - popDuration) / flashDuration;
                colour = flashColor;
                amount = flashStrength * (1f - t * t); // ease out
            }
            else
            {
                timer = -1f;
            }
        }

        if (amount <= 0f && pulseWhileInvincible && health != null && health.IsInvincible && !health.IsDead)
        {
            // Smooth sine pulse (never fully on/off) so the sprite stays readable the whole time.
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI / Mathf.Max(0.01f, pulseInterval));
            colour = pulseColor;
            amount = pulseStrength * wave;
        }

        if (amount <= 0f && statusAmount > 0f)
        {
            colour = statusColour;
            amount = statusAmount;
        }

        if (amount <= 0f && eliteAmount > 0f)
        {
            colour = eliteColour;
            amount = eliteAmount * (0.55f + 0.45f * Mathf.Sin(Time.time * 4f));
        }

        Apply(colour, amount);
    }

    private void Apply(Color colour, float amount)
    {
        if (block == null || (Mathf.Approximately(amount, lastAmount) && colour == lastColor))
        {
            return;
        }

        lastAmount = amount;
        lastColor = colour;

        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null)
            {
                continue;
            }

            sr.GetPropertyBlock(block);
            block.SetColor(FlashColorId, colour);
            block.SetFloat(FlashAmountId, amount);
            sr.SetPropertyBlock(block);
        }
    }
}
