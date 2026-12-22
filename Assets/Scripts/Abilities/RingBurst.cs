using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A ring of flames that bursts outwards from a point and fades (Ring of Fire). It reaches each enemy
/// once, and stops at walls.
/// </summary>
public class RingBurst : MonoBehaviour
{
    private const float Fps = 10f;
    private const float FadePortion = 0.3f; // the last 30% of its life fades out

    private readonly List<SpriteRenderer> flames = new List<SpriteRenderer>();
    private readonly List<Vector2> ways = new List<Vector2>();
    private readonly List<float> reaches = new List<float>(); // how far each flame gets before a wall
    private readonly HashSet<HealthController> struck = new HashSet<HealthController>();
    private readonly List<HealthController> touched = new List<HealthController>();
    private Sprite[] frames;
    private float radius;
    private float seconds;
    private float age;
    private Action<HealthController> hit;

    /// <summary>Quick at first, slowing as it spreads.</summary>
    private float Reach => radius * Mathf.Sin(Mathf.Clamp01(age / seconds) * Mathf.PI * 0.5f);

    public static void Spawn(Vector2 centre, Sprite[] frames, int flameCount, float radius, float seconds, Action<HealthController> onHit)
    {
        RingBurst ring = new GameObject("Ring Burst").AddComponent<RingBurst>();
        ring.transform.position = centre;
        ring.frames = frames;
        ring.radius = radius;
        ring.seconds = seconds;
        ring.hit = onHit;
        for (int i = 0; i < flameCount; i++)
        {
            float angle = i * Mathf.PI * 2f / flameCount;
            Vector2 way = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            SpriteRenderer flame = new GameObject("Flame").AddComponent<SpriteRenderer>();
            flame.transform.SetParent(ring.transform, false);
            flame.sortingLayerName = AbilityUtil.FxSortingLayer;
            flame.sortingOrder = 3;
            flame.sprite = frames[0];
            ring.flames.Add(flame);
            ring.ways.Add(way);
            ring.reaches.Add(AbilityUtil.WallCast(centre, way * radius, out RaycastHit2D wall) ? wall.distance : radius);
        }
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= seconds)
        {
            Destroy(gameObject);
            return;
        }

        float alpha = Mathf.Clamp01((1f - age / seconds) / FadePortion);
        for (int i = 0; i < flames.Count; i++)
        {
            flames[i].enabled = Reach <= reaches[i];
            flames[i].transform.localPosition = ways[i] * Reach;
            flames[i].sprite = frames[(Mathf.FloorToInt(age * Fps) + i) % frames.Length];
            flames[i].color = new Color(1f, 1f, 1f, alpha);
        }
    }

    private void FixedUpdate()
    {
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        touched.Clear();
        touched.AddRange(AbilityUtil.EnemiesInRadius(transform.position, Reach, null, true));
        foreach (HealthController enemy in touched)
        {
            if (struck.Add(enemy))
            {
                hit(enemy);
            }
        }
    }
}
