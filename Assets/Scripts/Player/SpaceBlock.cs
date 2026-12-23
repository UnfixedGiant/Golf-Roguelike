using UnityEngine;

/// <summary>
/// The Block ability, on the ball from the first time it's used: for a moment, the next hit does nothing and
/// knocks the attacker back. A ring circles the ball while it's up.
/// </summary>
public class SpaceBlock : MonoBehaviour
{
    private const float Window = 1f;
    private const float Invincibility = 0.75f; // as long as Halo Ward's: contact damage keeps trying every step
    private const float AttackerRange = 3f;
    private const float PushDistance = 2.5f;
    private const float PushSeconds = 0.25f;

    private HealthController health;
    private InvinController invincibility;
    private SpriteRenderer ring;
    private Sprite[] ringFrames;
    private float until;

    public bool IsUp => Time.time < until;

    public void Raise() => until = Time.time + Window;

    private void Awake()
    {
        health = GetComponent<HealthController>();
        invincibility = GetComponent<InvinController>();
        ringFrames = HudArt.Default.Frames("BlockAura-Sheet_");
        ring = new GameObject("Block").AddComponent<SpriteRenderer>();
        ring.sortingLayerName = "Player";
        ring.sortingOrder = 10;
        ring.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        health.DamageFilters.Insert(0, Absorb); // first, so Halo Ward and Grace aren't used up by a blocked hit
    }

    private void OnDestroy()
    {
        health.DamageFilters.Remove(Absorb);
        if (ring != null)
        {
            Destroy(ring.gameObject);
        }
    }

    private float Absorb(float damage)
    {
        if (!IsUp)
        {
            return damage;
        }

        until = 0f;
        invincibility.StartInvin(Invincibility);
        GameFeel.Shake(0.25f);
        GameFeel.HitStop(0.06f);

        // shortcut: knocks back the nearest enemy, as a hit doesn't say who dealt it. Pass the attacker to TakeDamage if shots from afar should be answered too.
        HealthController attacker = AbilityUtil.NearestEnemy(transform.position, AttackerRange);
        if (attacker != null && EnemyShove.Push(attacker, attacker.transform.position - transform.position, PushDistance, PushSeconds, 0f, null, null))
        {
            EnemyStatus.Of(attacker).Daze(PushSeconds + 0.25f);
        }

        return 0f;
    }

    private void LateUpdate()
    {
        ring.enabled = IsUp;
        ring.transform.position = transform.position;
        ring.sprite = ringFrames[Mathf.FloorToInt(Time.time * 12f) % ringFrames.Length];
    }
}
