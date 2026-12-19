using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sanctuary's circles of light, added to the ball by SanctuaryAbility. Several can be up at once
/// (a new one appears every few seconds and each lasts a few seconds); each burns the enemies
/// inside it on its own tick. The ball heals at most once per tick, however many circles it is in.
/// Circles are pooled and cleared when the ball moves to a new hole.
/// </summary>
public class SanctuaryZone : MonoBehaviour
{
    private const float Fps = 4f;
    private const float FadeTime = 0.6f;
    /// <summary>Circles only heal while an enemy is within this range of them.</summary>
    private const float HealEnemyRange = 8f;

    private class Circle
    {
        public SpriteRenderer Renderer;
        public Vector2 Centre;
        public float Radius;
        public float Damage;
        public float EndsAt;
        public float NextTick;
    }

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private float heal;
    private float tick;

    private Ball ball;
    private HealthController health;
    private Transform root;
    private float nextHeal;
    private readonly List<Circle> live = new List<Circle>();
    private readonly Stack<Circle> spare = new Stack<Circle>();
    private readonly List<HealthController> hits = new List<HealthController>();

    public int LiveCircles => live.Count;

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

        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }

    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        // A new hole (or a water respawn): the old circles go away.
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Recycle(i);
        }
    }

    private AbilityDefinition source;

    public void Place(Vector2 position, Sprite[] circleFrames, Sprite[] impact, float circleRadius,
                      float duration, float tickDamage, float tickHeal, float tickSeconds)
    {
        frames = circleFrames;
        impactFrames = impact;
        heal = tickHeal;
        tick = tickSeconds;
        source = AbilityUtil.Source; // Sanctuary, set while its timer hook runs

        if (root == null)
        {
            root = new GameObject("Sanctuary").transform;
        }

        Circle circle = spare.Count > 0 ? spare.Pop() : CreateCircle();
        circle.Centre = position;
        circle.Radius = circleRadius;
        circle.Damage = tickDamage;
        circle.EndsAt = Time.time + duration;
        circle.NextTick = Time.time + tick * 0.5f;

        SpriteRenderer sr = circle.Renderer;
        sr.transform.position = position;
        if (frames != null && frames.Length > 0 && frames[0] != null)
        {
            sr.sprite = frames[0];
            sr.transform.localScale = Vector3.one * (circleRadius * 2f / frames[0].bounds.size.x);
        }

        sr.color = Color.white;
        sr.gameObject.SetActive(true);
        live.Add(circle);
    }

    private Circle CreateCircle()
    {
        GameObject go = new GameObject("Circle");
        go.transform.SetParent(root, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Ground"; // on the grass, under the ball and enemies
        sr.sortingOrder = 4;
        return new Circle { Renderer = sr };
    }

    private void Recycle(int index)
    {
        Circle circle = live[index];
        circle.Renderer.gameObject.SetActive(false);
        spare.Push(circle);
        live.RemoveAt(index);
    }

    private void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Circle circle = live[i];
            float left = circle.EndsAt - Time.time;
            if (left <= 0f)
            {
                Recycle(i);
                continue;
            }

            if (frames != null && frames.Length > 1)
            {
                circle.Renderer.sprite = frames[(Mathf.FloorToInt(Time.time * Fps) + i) % frames.Length];
            }

            Color c = circle.Renderer.color;
            c.a = Mathf.Clamp01(left / FadeTime);
            circle.Renderer.color = c;
        }
    }

    private void FixedUpdate()
    {
        for (int i = 0; i < live.Count; i++)
        {
            Circle circle = live[i];
            if (Time.time >= circle.EndsAt || Time.time < circle.NextTick)
            {
                continue;
            }

            circle.NextTick = Time.time + tick;

            hits.Clear();
            hits.AddRange(AbilityUtil.EnemiesInRadius(circle.Centre, circle.Radius));
            for (int h = 0; h < hits.Count; h++)
            {
                AbilityUtil.Damage(hits[h], circle.Damage, impactFrames, source: source);
            }

            // Heals only during a fight, so circles left behind between rooms aren't free healing.
            if (health != null && ball != null && !ball.IsFrozen && Time.time >= nextHeal &&
                ((Vector2)transform.position - circle.Centre).sqrMagnitude <= circle.Radius * circle.Radius &&
                AbilityUtil.NearestEnemy(circle.Centre, HealEnemyRange) != null)
            {
                nextHeal = Time.time + tick * 0.9f;
                health.AddHealth(heal);
            }
        }
    }
}
