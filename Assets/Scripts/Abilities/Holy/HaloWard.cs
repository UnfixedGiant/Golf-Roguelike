using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Halo Ward's state on the ball, added by HaloWardAbility. While charged, a halo circles the
/// ball and the next hit is blocked (through HealthController.DamageFilters): the ball flashes,
/// gets a moment of invincibility, and a burst of light damages enemies around it. Then the halo
/// recharges. Evolved (Mirror Halo), there's also a ring further out that turns every enemy shot back at
/// whoever fired it.
/// </summary>
public class HaloWard : MonoBehaviour, IShotShield
{
    private const float Fps = 6f;
    private const float BlockInvincibility = 0.75f;
    private const float MirrorSpeed = 16f;
    private const float MirrorSeconds = 1f;

    private Sprite[] haloFrames;
    private Sprite[] burstFrames;
    private float rechargeTime;
    private float burstDamage;
    private float burstRadius;

    private HealthController health;
    private InvinController invincibility;
    private Ball ball;
    private SpriteRenderer halo;
    private float rechargeAt;
    private float popTime;
    private AbilityDefinition source;
    private readonly List<HealthController> hits = new List<HealthController>();

    private SpriteRenderer mirror;
    private Sprite[] mirrorFrames;
    private Sprite[] mirrorShot;
    private Sprite[] mirrorImpact;
    private float mirrorDamage;
    private float mirrorRadius;

    private bool IsCharged => Time.time >= rechargeAt;
    private bool InPlay => ball == null || !ball.IsFrozen;

    public Vector2 Centre => transform.position;
    public float Reach => InPlay ? mirrorRadius : 0f;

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

    private void OnEnable() => ShotShields.Add(this);
    private void OnDisable() => ShotShields.Remove(this);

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

        if (mirror != null)
        {
            Destroy(mirror.gameObject);
        }
    }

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
            halo = NewHalo("Halo", 10);
        }
    }

    /// <summary>
    /// Put the mirror ring round the ball. Shots without art of their own (beams) go back as
    /// <paramref name="shot"/>.
    /// </summary>
    public void SetMirror(Sprite[] ring, float radius, float damage, Sprite[] shot, Sprite[] impact)
    {
        mirrorFrames = ring;
        mirrorRadius = radius;
        mirrorDamage = damage;
        mirrorShot = shot;
        mirrorImpact = impact;
        if (mirror == null)
        {
            mirror = NewHalo("Mirror Halo", 9);
            mirror.transform.localScale = Vector3.one * (radius * 2f / ring[0].bounds.size.x);
        }
    }

    public void Reflect(Vector2 at, Vector2 back, Sprite[] shotFrames)
    {
        SpriteFx.Spawn(mirrorImpact, at, 20f, AbilityUtil.FxSortingLayer, 5);
        StraightProjectile shot = BlessingProjectile.Spawn<StraightProjectile>(at, shotFrames ?? mirrorShot);
        shot.Source = source;
        shot.Damage = mirrorDamage;
        shot.HitRadius = 0.3f;
        shot.Lifetime = MirrorSeconds;
        shot.ImpactFrames = mirrorImpact;
        shot.Launch(back * MirrorSpeed);
    }

    private static SpriteRenderer NewHalo(string name, int order)
    {
        SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Player"; // drawn over the ball
        sr.sortingOrder = order;
        return sr;
    }

    private float Filter(float damage)
    {
        if (!IsCharged || !InPlay)
        {
            return damage;
        }

        rechargeAt = Time.time + rechargeTime;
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
        if (mirror != null)
        {
            mirror.enabled = InPlay;
            mirror.transform.position = transform.position;
            mirror.sprite = mirrorFrames[Mathf.FloorToInt(Time.time * Fps) % mirrorFrames.Length];
        }

        if (halo == null)
        {
            return;
        }

        bool show = IsCharged && InPlay;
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
