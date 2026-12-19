using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Halo Ward's state on the ball, added by HaloWardAbility. While charged, a halo circles the
/// ball and the next hit is blocked (through HealthController.DamageFilters): the ball flashes,
/// gets a moment of invincibility, and a burst of light damages enemies around it. Then the halo
/// recharges.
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
    private float rechargedAt;
    private float popTime;
    private readonly List<HealthController> hits = new List<HealthController>();

    public bool IsCharged => Time.time >= rechargedAt;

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
    }

    private AbilityDefinition source;

    public void Configure(Sprite[] frames, Sprite[] burst, float recharge, float damage, float radius)
    {
        haloFrames = frames;
        burstFrames = burst;
        rechargeTime = recharge;
        burstDamage = damage;
        burstRadius = radius;
        source = AbilityUtil.Source; // Halo Ward, set while its level-up hook runs

        if (halo == null)
        {
            GameObject go = new GameObject("Halo");
            halo = go.AddComponent<SpriteRenderer>();
            halo.sortingLayerName = "Player"; // drawn over the ball
            halo.sortingOrder = 10;
        }
    }

    private float Filter(float damage)
    {
        if (!IsCharged || (ball != null && ball.IsFrozen))
        {
            return damage;
        }

        rechargedAt = Time.time + rechargeTime;
        if (invincibility != null)
        {
            invincibility.StartInvin(BlockInvincibility); // contact damage keeps trying every step
        }

        Burst();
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
            return;
        }

        popTime += Time.deltaTime;
        halo.transform.position = transform.position;
        halo.transform.localScale = Vector3.one * BlessingProjectile.ArtScale * (popTime < 0.12f ? 1.25f : 1f);
        if (haloFrames != null && haloFrames.Length > 0)
        {
            halo.sprite = haloFrames[Mathf.FloorToInt(Time.time * Fps) % haloFrames.Length];
        }
    }
}
