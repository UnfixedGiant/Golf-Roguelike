using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base for the Trail blessings (Frost, Fire, Static, Caltrops), added to the ball by their ability.
/// While the ball moves it drops a patch every few tiles; enemies standing in a patch take damage
/// every damage tick, and each trail adds its own effect on top (OnEnemyInTrail, OnDamageTick).
/// Patches fade out, are reused, and are cleared when the ball moves to a new hole.
/// Each trail is its own subclass, so the ball keeps one component per trail.
/// </summary>
public abstract class GroundTrail : MonoBehaviour
{
    private const float CheckInterval = 0.1f;
    private const float FadePortion = 0.4f; // the last 40% of a patch's life fades out

    private class Patch
    {
        public SpriteRenderer Renderer;
        public float BornAt;
        public int Frame;
        public bool Lit; // part of a fuse that is burning back
    }

    private Sprite[] frames;
    private float framesPerSecond;
    private float minSpeed;
    private float spacing;
    private float radius;
    private float lifetime;
    private float damage;
    private float damageTick;
    private readonly Dictionary<HealthController, float> nextDamage = new Dictionary<HealthController, float>();
    private readonly List<HealthController> inTrail = new List<HealthController>();

    private readonly List<Patch> live = new List<Patch>();
    private readonly Stack<Patch> spare = new Stack<Patch>();
    private readonly List<HealthController> hits = new List<HealthController>();
    private Transform root;
    private Vector2 lastDrop;
    private bool hasLastDrop;
    private float nextCheck;

    public int LivePatches => live.Count;

    /// <summary>Drawn size of new patches (evolved trails with a wider patch radius draw bigger).</summary>
    public float PatchScale { get; set; } = 1f;

    /// <summary>Most patches on the ground at once: past this, each new one replaces the oldest (Caltrops).</summary>
    protected int MaxPatches { get; set; } = int.MaxValue;

    /// <summary>How far from the ball's path a patch can land, so it looks thrown (Caltrops).</summary>
    protected float Scatter { get; set; }

    protected Ball Ball { get; private set; }

    /// <summary>The blessing credited with the trail's damage (run stats).</summary>
    protected AbilityDefinition Source { get; private set; }

    /// <summary>Played on an enemy when the trail damages it (optional).</summary>
    protected Sprite[] ImpactFrames { get; private set; }

    /// <summary>Name of the object that holds the patches.</summary>
    protected abstract string TrailName { get; }

    protected virtual void Awake()
    {
        Ball = GetComponent<Ball>();
        if (Ball != null)
        {
            Ball.OnTeleported += HandleTeleported; // next hole or water respawn: start a fresh trail
        }
    }

    protected virtual void HandleTeleported(Vector2 from, Vector2 to)
    {
        Clear();
    }

    /// <summary>
    /// Set the trail up (call from the ability's OnLevelChanged). With <paramref name="fps"/> above 0
    /// each patch cycles through the frames (flames, sparks); otherwise it keeps a random one.
    /// </summary>
    protected void ConfigureTrail(Sprite[] patchFrames, float fps, float dropSpeed, float dropSpacing, float patchRadius,
                                  float patchLifetime, float tickDamage, float tickSeconds, Sprite[] impact = null)
    {
        frames = patchFrames;
        framesPerSecond = fps;
        minSpeed = dropSpeed;
        spacing = dropSpacing;
        radius = patchRadius;
        lifetime = patchLifetime;
        damage = tickDamage;
        damageTick = tickSeconds;
        ImpactFrames = impact;
        Source = AbilityUtil.Source; // the trail's blessing, set while its level-up hook runs

        if (root == null)
        {
            root = new GameObject(TrailName).transform;
        }
    }

    /// <summary>Every enemy standing in the trail, every check (10 times a second).</summary>
    protected virtual void OnEnemyInTrail(HealthController enemy) { }

    /// <summary>An enemy in the trail is due its damage. The base deals it; override to add to it.</summary>
    protected virtual void OnDamageTick(HealthController enemy, float amount)
    {
        AbilityUtil.Damage(enemy, amount, ImpactFrames, source: Source);
    }

    protected virtual void FixedUpdate()
    {
        if (root == null || Ball == null)
        {
            return;
        }

        Vector2 position = Ball.Body.position;
        bool dropping = !Ball.IsFrozen && Ball.Body.velocity.sqrMagnitude >= minSpeed * minSpeed;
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
            CheckEnemies();
        }
    }

    protected virtual void Update()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Patch patch = live[i];
            float age = (Time.time - patch.BornAt) / lifetime;
            if (age >= 1f)
            {
                Retire(i);
                continue;
            }

            if (framesPerSecond > 0f && frames != null && frames.Length > 1)
            {
                patch.Renderer.sprite = frames[(Mathf.FloorToInt(Time.time * framesPerSecond) + patch.Frame) % frames.Length];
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
        while (live.Count > 0 && live.Count >= MaxPatches)
        {
            Retire(0); // the oldest: live is in the order they were dropped
        }

        Patch patch = spare.Count > 0 ? spare.Pop() : CreatePatch();
        patch.BornAt = Time.time;
        patch.Lit = false;
        patch.Renderer.transform.position = position + Random.insideUnitCircle * Scatter;
        patch.Renderer.transform.localScale = Vector3.one * PatchScale;
        // Animated patches stay upright (flames rise); still ones turn for variety.
        patch.Renderer.transform.rotation = framesPerSecond > 0f ? Quaternion.identity : Quaternion.Euler(0f, 0f, 90f * Random.Range(0, 4));
        if (frames != null && frames.Length > 0)
        {
            patch.Frame = Random.Range(0, frames.Length);
            patch.Renderer.sprite = frames[patch.Frame];
        }

        patch.Renderer.color = Color.white;
        patch.Renderer.gameObject.SetActive(true);
        live.Add(patch);
    }

    /// <summary>
    /// Burn the trail back like a fuse, newest patch first: each one goes after <paramref name="seconds"/>, and
    /// <paramref name="burnt"/> gets its place and how many went before it. Patches dropped meanwhile stay for
    /// the next fuse (Powder Trail).
    /// </summary>
    protected IEnumerator BurnBack(float seconds, System.Action<Vector2, int> burnt)
    {
        List<Patch> fuse = live.FindAll(patch => !patch.Lit);
        fuse.ForEach(patch => patch.Lit = true);
        for (int i = fuse.Count - 1; i >= 0; i--)
        {
            int index = fuse[i].Lit ? live.IndexOf(fuse[i]) : -1; // it may have been cleared, or reused since
            if (index < 0)
            {
                continue;
            }

            Vector2 at = fuse[i].Renderer.transform.position;
            Retire(index);
            burnt(at, fuse.Count - 1 - i);
            yield return new WaitForSeconds(seconds);
        }
    }

    /// <summary>Is <paramref name="point"/> on a patch dropped at least <paramref name="minAge"/> seconds ago?</summary>
    protected bool Covers(Vector2 point, float minAge)
    {
        // Oldest first, so the ones too young end the search.
        for (int i = 0; i < live.Count && Time.time - live[i].BornAt >= minAge; i++)
        {
            if (((Vector2)live[i].Renderer.transform.position - point).sqrMagnitude <= radius * radius)
            {
                return true;
            }
        }

        return false;
    }

    private void Retire(int index)
    {
        live[index].Renderer.gameObject.SetActive(false);
        spare.Push(live[index]);
        live.RemoveAt(index);
    }

    private Patch CreatePatch()
    {
        GameObject go = new GameObject("Patch");
        go.transform.SetParent(root, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Ground"; // above the fairway and rails, below the ball and enemies
        sr.sortingOrder = 4;
        return new Patch { Renderer = sr };
    }

    private void CheckEnemies()
    {
        inTrail.Clear();
        for (int i = 0; i < live.Count; i++)
        {
            hits.Clear();
            hits.AddRange(AbilityUtil.EnemiesInRadius(live[i].Renderer.transform.position, radius));
            for (int h = 0; h < hits.Count; h++)
            {
                if (!inTrail.Contains(hits[h]))
                {
                    inTrail.Add(hits[h]); // overlapping patches still count only once
                }
            }
        }

        for (int i = 0; i < inTrail.Count; i++)
        {
            OnEnemyInTrail(inTrail[i]);
        }

        // Damage after the overlap checks: a kill can run code that queries enemies again.
        for (int i = 0; i < inTrail.Count; i++)
        {
            HealthController enemy = inTrail[i];
            if (enemy == null || enemy.IsDead || damage <= 0f ||
                (nextDamage.TryGetValue(enemy, out float until) && Time.time < until))
            {
                continue;
            }

            nextDamage[enemy] = Time.time + damageTick;
            OnDamageTick(enemy, damage);
        }
    }

    /// <summary>Clear the trail (a new hole starts).</summary>
    public void Clear()
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            Retire(i);
        }

        hasLastDrop = false;
    }

    protected virtual void OnDestroy()
    {
        if (Ball != null)
        {
            Ball.OnTeleported -= HandleTeleported;
        }

        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }
}
