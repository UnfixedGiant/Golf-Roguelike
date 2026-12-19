using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Infernal Spinner's embers, added to the ball by InfernalSpinnerAbility. The embers live on a
/// separate object that follows the ball, so they don't turn with it and add no colliders to it:
/// hits are found with overlap checks instead.
/// </summary>
public class EmberOrbit : MonoBehaviour
{
    private const float Fps = 10f;
    private const float RehitDelay = 0.5f; // per enemy, for enemies without invincibility frames

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private float damage;
    private float radius;
    private float degreesPerSecond;
    private float hitRadius;

    private readonly List<SpriteRenderer> embers = new List<SpriteRenderer>();
    private readonly Dictionary<HealthController, float> nextHit = new Dictionary<HealthController, float>();
    private readonly List<HealthController> hits = new List<HealthController>();
    private Transform root;
    private Ball ball;
    private float angle;
    private float animTime;

    public int Count => embers.Count;

    private void Awake()
    {
        ball = GetComponent<Ball>();
    }

    private AbilityDefinition source;

    public void Configure(Sprite[] emberFrames, Sprite[] impact, int count, float hitDamage,
                          float orbitRadius, float speed, float touchRadius)
    {
        frames = emberFrames;
        impactFrames = impact;
        damage = hitDamage;
        radius = orbitRadius;
        degreesPerSecond = speed;
        hitRadius = touchRadius;
        source = AbilityUtil.Source; // Infernal Spinner, set while its level-up hook runs

        if (root == null)
        {
            root = new GameObject("Infernal Spinner").transform;
        }

        while (embers.Count < count)
        {
            GameObject go = new GameObject("Ember");
            go.transform.SetParent(root, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = AbilityUtil.FxSortingLayer;
            sr.sortingOrder = 3;
            embers.Add(sr);
        }

        while (embers.Count > count)
        {
            Destroy(embers[embers.Count - 1].gameObject);
            embers.RemoveAt(embers.Count - 1);
        }

        Place();
    }

    private bool Active => ball == null || !ball.IsFrozen;

    private void LateUpdate()
    {
        if (root == null)
        {
            return;
        }

        bool active = Active;
        root.gameObject.SetActive(active);
        if (!active)
        {
            return;
        }

        angle = Mathf.Repeat(angle + degreesPerSecond * Time.deltaTime, 360f);
        animTime += Time.deltaTime;
        Place();
    }

    private void Place()
    {
        if (root == null)
        {
            return;
        }

        Vector2 centre = transform.position;
        for (int i = 0; i < embers.Count; i++)
        {
            float a = (angle + i * 360f / embers.Count) * Mathf.Deg2Rad;
            embers[i].transform.position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            if (frames != null && frames.Length > 0)
            {
                embers[i].sprite = frames[(Mathf.FloorToInt(animTime * Fps) + i) % frames.Length];
            }
        }
    }

    private void FixedUpdate()
    {
        if (root == null || !Active)
        {
            return;
        }

        for (int i = 0; i < embers.Count; i++)
        {
            // Copied: a kill can run code (XP, room clear) that queries enemies again.
            hits.Clear();
            hits.AddRange(AbilityUtil.EnemiesInRadius(embers[i].transform.position, hitRadius));
            for (int h = 0; h < hits.Count; h++)
            {
                HealthController enemy = hits[h];
                if (nextHit.TryGetValue(enemy, out float until) && Time.time < until)
                {
                    continue;
                }

                if (AbilityUtil.Damage(enemy, damage, impactFrames, source: source))
                {
                    nextHit[enemy] = Time.time + RehitDelay;
                }
            }
        }
    }

    private void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }
}
