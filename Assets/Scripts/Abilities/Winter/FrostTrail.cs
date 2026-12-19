using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Frost Trail's patches, added to the ball by FrostTrailAbility. While the ball moves it drops a
/// patch of frost every few tiles; enemies standing in one are chilled and take damage. Patches fade out
/// and are reused.
/// </summary>
public class FrostTrail : MonoBehaviour
{
    private const float CheckInterval = 0.1f;
    private const float FadePortion = 0.4f; // the last 40% of a patch's life fades out

    private class Patch
    {
        public SpriteRenderer Renderer;
        public float BornAt;
    }

    private Sprite[] frames;
    private float minSpeed;
    private float spacing;
    private float radius;
    private float lifetime;
    private float slow;
    private float chillSeconds;
    private float damage;
    private float damageTick;
    private readonly Dictionary<HealthController, float> nextDamage = new Dictionary<HealthController, float>();
    private readonly List<HealthController> chilledNow = new List<HealthController>();

    private readonly List<Patch> live = new List<Patch>();
    private readonly Stack<Patch> spare = new Stack<Patch>();
    private readonly List<HealthController> hits = new List<HealthController>();
    private Transform root;
    private Ball ball;
    private Vector2 lastDrop;
    private bool hasLastDrop;
    private float nextCheck;

    public int LivePatches => live.Count;

    private void Awake()
    {
        ball = GetComponent<Ball>();
        if (ball != null)
        {
            ball.OnTeleported += HandleTeleported; // next hole or water respawn: start a fresh trail
        }
    }

    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        Clear();
    }

    private AbilityDefinition source;

    public void Configure(Sprite[] patchFrames, float dropSpeed, float dropSpacing, float patchRadius,
                          float patchLifetime, float slowAmount, float chill, float tickDamage, float tickSeconds)
    {
        frames = patchFrames;
        minSpeed = dropSpeed;
        spacing = dropSpacing;
        radius = patchRadius;
        lifetime = patchLifetime;
        slow = slowAmount;
        chillSeconds = chill;
        damage = tickDamage;
        damageTick = tickSeconds;
        source = AbilityUtil.Source; // Frost Trail, set while its level-up hook runs

        if (root == null)
        {
            root = new GameObject("Frost Trail").transform;
        }
    }

    private void FixedUpdate()
    {
        if (root == null || ball == null)
        {
            return;
        }

        Vector2 position = ball.Body.position;
        bool dropping = !ball.IsFrozen && ball.Body.velocity.sqrMagnitude >= minSpeed * minSpeed;
        if (!dropping)
        {
            hasLastDrop = false;
        }
        else if (!hasLastDrop || (position - lastDrop).sqrMagnitude >= spacing * spacing)
        {
            Drop(position);
        }

        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + CheckInterval;
            ChillEnemies();
        }
    }

    private void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Patch patch = live[i];
            float age = (Time.time - patch.BornAt) / lifetime;
            if (age >= 1f)
            {
                patch.Renderer.gameObject.SetActive(false);
                spare.Push(patch);
                live.RemoveAt(i);
                continue;
            }

            Color c = patch.Renderer.color;
            c.a = age < 1f - FadePortion ? 1f : Mathf.InverseLerp(1f, 1f - FadePortion, age);
            patch.Renderer.color = c;
        }
    }

    private void Drop(Vector2 position)
    {
        lastDrop = position;
        hasLastDrop = true;

        Patch patch = spare.Count > 0 ? spare.Pop() : CreatePatch();
        patch.BornAt = Time.time;
        patch.Renderer.transform.position = position;
        patch.Renderer.transform.rotation = Quaternion.Euler(0f, 0f, 90f * Random.Range(0, 4));
        if (frames != null && frames.Length > 0)
        {
            patch.Renderer.sprite = frames[Random.Range(0, frames.Length)];
        }

        patch.Renderer.color = Color.white;
        patch.Renderer.gameObject.SetActive(true);
        live.Add(patch);
    }

    private Patch CreatePatch()
    {
        GameObject go = new GameObject("Frost");
        go.transform.SetParent(root, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Ground"; // above the fairway and rails, below the ball and enemies
        sr.sortingOrder = 4;
        return new Patch { Renderer = sr };
    }

    private void ChillEnemies()
    {
        chilledNow.Clear();
        for (int i = 0; i < live.Count; i++)
        {
            hits.Clear();
            hits.AddRange(AbilityUtil.EnemiesInRadius(live[i].Renderer.transform.position, radius));
            for (int h = 0; h < hits.Count; h++)
            {
                EnemyStatus.Of(hits[h]).Chill(slow, chillSeconds);
                if (!chilledNow.Contains(hits[h]))
                {
                    chilledNow.Add(hits[h]); // overlapping patches still hurt only once per tick
                }
            }
        }

        // Damage after the overlap checks: a kill can run code that queries enemies again.
        for (int i = 0; i < chilledNow.Count; i++)
        {
            HealthController enemy = chilledNow[i];
            if (damage <= 0f || (nextDamage.TryGetValue(enemy, out float until) && Time.time < until))
            {
                continue;
            }

            nextDamage[enemy] = Time.time + damageTick;
            AbilityUtil.Damage(enemy, damage, source: source);
        }
    }

    /// <summary>Clear the trail (a new hole starts).</summary>
    public void Clear()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            live[i].Renderer.gameObject.SetActive(false);
            spare.Push(live[i]);
        }

        live.Clear();
        hasLastDrop = false;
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
}
