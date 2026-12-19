using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Halo Ward's state on the ball, added by HaloWardAbility. While charged, a halo circles the
/// ball and the next hit is blocked (through HealthController.DamageFilters): the ball flashes,
/// gets a moment of invincibility, and a burst of light damages enemies around it. Then the halo
/// recharges. Evolved (Divine Aegis), it holds two charges, recharged one at a time, and each
/// block also heals the ball.
/// </summary>
public class HaloWard : MonoBehaviour
{
    private const float Fps = 6f;
    private const float BlockInvincibility = 0.75f;

    private Sprite[] haloFrames;
    private Sprite[] burstFrames;
    private float rechargeTime;
    private float burstDamage;
    private float burstRadius;

    private HealthController health;
    private InvinController invincibility;
    private Ball ball;
    private SpriteRenderer halo;
    private SpriteRenderer secondHalo;
    private int maxCharges = 1;
    private int charges = 1;
    private float healOnBlock;
    private float rechargeAt;
    private float popTime;
    private readonly List<HealthController> hits = new List<HealthController>();

    public bool IsCharged => charges > 0;
    public int Charges => charges;

    private void Awake()
    {
        health = GetComponent<HealthController>();
        invincibility = GetComponent<InvinController>();
        ball = GetComponent<Ball>();
        if (health != null)
        {
            health.DamageFilters.Add(Filter);
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.DamageFilters.Remove(Filter);
        }

        if (halo != null)
        {
            Destroy(halo.gameObject);
        }

        if (secondHalo != null)
        {
            Destroy(secondHalo.gameObject);
        }
    }

    private AbilityDefinition source;

    /// <summary>
    /// Set the ward up. <paramref name="chargeCount"/> is how many hits it can hold (Divine Aegis: 2;
    /// gaining charges fills them), and <paramref name="heal"/> the HP each block gives back.
    /// </summary>
    public void Configure(Sprite[] frames, Sprite[] burst, float recharge, float damage, float radius,
                          int chargeCount = 1, float heal = 0f)
    {
        haloFrames = frames;
        burstFrames = burst;
        rechargeTime = recharge;
        burstDamage = damage;
        burstRadius = radius;
        healOnBlock = heal;
        if (chargeCount > maxCharges)
        {
            charges = chargeCount;
        }

        maxCharges = Mathf.Max(1, chargeCount);
        charges = Mathf.Min(charges, maxCharges);
        source = AbilityUtil.Source; // Halo Ward, set while its level-up hook runs

        if (halo == null)
        {
            halo = NewHalo("Halo", 10);
        }

        if (maxCharges > 1 && secondHalo == null)
        {
            secondHalo = NewHalo("Halo 2", 9);
        }
    }

    private static SpriteRenderer NewHalo(string name, int order)
    {
        SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Player"; // drawn over the ball
        sr.sortingOrder = order;
        return sr;
    }

    private void Update()
    {
        // Charges come back one at a time.
        if (charges < maxCharges && Time.time >= rechargeAt)
        {
            charges++;
            if (charges < maxCharges)
            {
                rechargeAt = Time.time + rechargeTime;
            }
        }
    }

    private float Filter(float damage)
    {
        if (!IsCharged || (ball != null && ball.IsFrozen))
        {
            return damage;
        }

        if (charges == maxCharges)
        {
            rechargeAt = Time.time + rechargeTime; // the timer starts when the first charge goes
        }

        charges--;
        if (invincibility != null)
        {
            invincibility.StartInvin(BlockInvincibility); // contact damage keeps trying every step
        }

        Burst();
        if (healOnBlock > 0f && health != null)
        {
            health.AddHealth(healOnBlock);
        }

        return 0f;
    }

    private void Burst()
    {
        Vector2 centre = transform.position;
        if (burstFrames != null && burstFrames.Length > 0)
        {
            AbilityUtil.SpawnSized(burstFrames, centre, burstRadius * 2f, 18f);
        }

        hits.Clear();
        hits.AddRange(AbilityUtil.EnemiesInRadius(centre, burstRadius, null, true));
        for (int i = 0; i < hits.Count; i++)
        {
            AbilityUtil.Damage(hits[i], burstDamage, source: source);
        }

        GameFeel.Shake(0.25f);
    }

    private void LateUpdate()
    {
        if (halo == null)
        {
            return;
        }

        bool show = IsCharged && (ball == null || !ball.IsFrozen);
        if (show && !halo.enabled)
        {
            popTime = 0f; // the halo just came back: pop it in
        }

        halo.enabled = show;
        if (!show)
        {
            if (secondHalo != null)
            {
                secondHalo.enabled = false;
            }

            return;
        }

        popTime += Time.deltaTime;
        halo.transform.position = transform.position;
        halo.transform.localScale = Vector3.one * BlessingProjectile.ArtScale * (popTime < 0.12f ? 1.25f : 1f);
        if (haloFrames != null && haloFrames.Length > 0)
        {
            halo.sprite = haloFrames[Mathf.FloorToInt(Time.time * Fps) % haloFrames.Length];
        }

        if (secondHalo != null)
        {
            // The second charge: a wider halo, a frame apart from the first.
            bool both = charges >= 2;
            secondHalo.enabled = both;
            if (both)
            {
                secondHalo.transform.position = transform.position;
                secondHalo.transform.localScale = Vector3.one * BlessingProjectile.ArtScale * 1.45f;
                if (haloFrames != null && haloFrames.Length > 0)
                {
                    secondHalo.sprite = haloFrames[(Mathf.FloorToInt(Time.time * Fps) + 1) % haloFrames.Length];
                }
            }
        }
    }
}
