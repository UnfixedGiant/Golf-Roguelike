using UnityEngine;

/// <summary>
/// Grace's shield on the ball, added by GraceAbility: healing that would be wasted fills it, and hits come off it
/// before HP. A gold ring circles the ball while it holds, and HealthBar draws how much is left.
/// </summary>
public class GraceShield : MonoBehaviour
{
    private const float BlockInvincibility = 0.75f; // as long as Halo Ward's: contact damage keeps trying every step

    public float MaxShield;

    private HealthController health;
    private InvinController invincibility;
    private Ball ball;
    private SpriteRenderer ring;
    private Sprite[] ringFrames;

    private void Awake()
    {
        health = GetComponent<HealthController>();
        invincibility = GetComponent<InvinController>();
        ball = GetComponent<Ball>();
        ringFrames = HudArt.Default.Frames("GraceAura-Sheet_");
        ring = new GameObject("Grace").AddComponent<SpriteRenderer>();
        ring.sortingLayerName = "Player";
        ring.sortingOrder = 9;
        ring.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        health.Healed += HandleHealed;
        health.DamageFilters.Add(Absorb);
    }

    private void OnDestroy()
    {
        health.Healed -= HandleHealed;
        health.DamageFilters.Remove(Absorb);
        if (ring != null)
        {
            Destroy(ring.gameObject);
        }
    }

    private void HandleHealed(float healed, float wasted) => health.Shield = Mathf.Min(MaxShield, health.Shield + wasted);

    private float Absorb(float damage)
    {
        float taken = Mathf.Min(health.Shield, damage);
        if (taken <= 0f)
        {
            return damage;
        }

        health.Shield -= taken;
        if (taken >= damage)
        {
            invincibility.StartInvin(BlockInvincibility);
            GameFeel.Shake(0.15f);
        }

        return damage - taken;
    }

    private void LateUpdate()
    {
        ring.enabled = health.Shield > 0f && !ball.IsFrozen;
        ring.transform.position = transform.position;
        ring.sprite = ringFrames[Mathf.FloorToInt(Time.time * 8f) % ringFrames.Length];
    }
}
