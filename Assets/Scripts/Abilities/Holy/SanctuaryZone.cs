using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sanctuary's circle of light, added to the ball by SanctuaryAbility. Only one circle exists at
/// a time: each new rest spot moves it there and restarts its timer.
/// </summary>
public class SanctuaryZone : MonoBehaviour
{
    private const float Fps = 4f;
    private const float FadeTime = 0.6f;

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private float radius;
    private float damage;
    private float heal;
    /// <summary>The circle only heals while an enemy is within this range of it.</summary>
    private const float HealEnemyRange = 8f;
    private float tick;

    private SpriteRenderer circle;
    private Ball ball;
    private HealthController health;
    private float endsAt;
    private float nextTick;
    private readonly List<HealthController> hits = new List<HealthController>();

    private bool Active => circle != null && Time.time < endsAt;

    private void Awake()
    {
        ball = GetComponent<Ball>();
        health = GetComponent<HealthController>();
        if (ball != null)
        {
            ball.OnTeleported += HandleTeleported;
        }
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnTeleported -= HandleTeleported;
        }

        if (circle != null)
        {
            Destroy(circle.gameObject);
        }
    }

    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        endsAt = 0f; // a new hole (or a water respawn): the old circle goes away
    }

    public void Place(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickHeal, float tickSeconds)
    {
        frames = circleFrames;
        impactFrames = impact;
        radius = circleRadius;
        damage = tickDamage;
        heal = tickHeal;
        tick = tickSeconds;

        if (circle == null)
        {
            GameObject go = new GameObject("Sanctuary");
            circle = go.AddComponent<SpriteRenderer>();
            circle.sortingLayerName = "Ground"; // on the grass, under the ball and enemies
            circle.sortingOrder = 4;
        }

        circle.transform.position = position;
        if (frames != null && frames.Length > 0 && frames[0] != null)
        {
            circle.sprite = frames[0];
            circle.transform.localScale = Vector3.one * (radius * 2f / frames[0].bounds.size.x);
        }

        endsAt = Time.time + duration;
        nextTick = Time.time + tick * 0.5f;
    }

    private void Update()
    {
        if (circle == null)
        {
            return;
        }

        float left = endsAt - Time.time;
        circle.enabled = left > 0f;
        if (left <= 0f)
        {
            return;
        }

        if (frames != null && frames.Length > 1)
        {
            circle.sprite = frames[Mathf.FloorToInt(Time.time * Fps) % frames.Length];
        }

        Color c = circle.color;
        c.a = Mathf.Clamp01(left / FadeTime);
        circle.color = c;
    }

    private void FixedUpdate()
    {
        if (!Active || Time.time < nextTick)
        {
            return;
        }

        nextTick = Time.time + tick;
        Vector2 centre = circle.transform.position;

        hits.Clear();
        hits.AddRange(AbilityUtil.EnemiesInRadius(centre, radius));
        for (int i = 0; i < hits.Count; i++)
        {
            AbilityUtil.Damage(hits[i], damage, impactFrames);
        }

        // Heals only during a fight, so tapping the ball to a stop between rooms isn't free healing.
        if (health != null && ball != null && !ball.IsFrozen &&
            ((Vector2)transform.position - centre).sqrMagnitude <= radius * radius &&
            AbilityUtil.NearestEnemy(centre, HealEnemyRange) != null)
        {
            health.AddHealth(heal);
        }
    }
}
