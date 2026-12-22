using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base for the Orbit blessings (Infernal Spinner's embers, Frost Orbit's crystals, Whirling
/// Blades, Tesla Coil's nodes), added to the ball by their ability. The orbiting things live on a separate object that
/// follows the ball, so they don't turn with it and add no colliders to it: hits are found with
/// overlap checks instead. Each orbit is its own subclass, so the ball keeps one component per orbit.
/// </summary>
public abstract class OrbitRing : MonoBehaviour
{
    private const float Fps = 10f;
    /// <summary>Seconds before the same enemy can be hit again.</summary>
    public const float RehitDelay = 0.5f;

    private Sprite[] frames;
    private Sprite[] impactFrames;
    private float damage;
    private float radius;
    private float degreesPerSecond;
    private float hitRadius;
    private float spriteSpin;
    private float grown = 1000f; // clamped to the count, so a ring that can be spent starts full

    private readonly List<SpriteRenderer> orbiters = new List<SpriteRenderer>();
    private readonly Dictionary<HealthController, float> nextHit = new Dictionary<HealthController, float>();
    private readonly List<HealthController> hits = new List<HealthController>();
    private Transform root;
    private Ball ball;
    private float angle;
    private float spinAngle;
    private float animTime;

    public int Count => orbiters.Count;

    /// <summary>The blessing credited with the orbit's damage (run stats).</summary>
    protected AbilityDefinition Source { get; private set; }

    /// <summary>The object that holds the orbiting sprites; hidden while the ball is out of play.</summary>
    protected Transform Root => root;

    /// <summary>How far the ring's centre is from the ball (Blade Tempest flies it ahead).</summary>
    protected Vector2 Offset { get; set; }

    /// <summary>Seconds a spent orbiter takes to grow back (Hailshot, Crystal Bulwark). 0: they can't be spent.</summary>
    protected float RegrowSeconds { get; set; }

    /// <summary>Orbiters in place right now: all of them, less those spent that haven't grown back.</summary>
    protected int Ready => RegrowSeconds > 0f ? Mathf.Min(orbiters.Count, Mathf.FloorToInt(grown)) : orbiters.Count;

    /// <summary>Use up to <paramref name="wanted"/> orbiters. Returns how many there were to use.</summary>
    protected int Spend(int wanted)
    {
        int spent = Mathf.Min(wanted, Ready);
        grown -= spent;
        return spent;
    }

    /// <summary>Where orbiter <paramref name="index"/> is now (wraps round, so Count is the first again).</summary>
    protected Vector2 Position(int index) => orbiters[index % orbiters.Count].transform.position;

    /// <summary>Name of the object that holds the orbiting sprites.</summary>
    protected abstract string RingName { get; }

    protected virtual void Awake()
    {
        ball = GetComponent<Ball>();
    }

    /// <summary>
    /// Set the orbit up (call from the ability's OnLevelChanged). <paramref name="spin"/> turns each
    /// sprite this many degrees a second (blades); 0 keeps them upright.
    /// </summary>
    public void Configure(Sprite[] orbiterFrames, Sprite[] impact, int count, float hitDamage,
                          float orbitRadius, float speed, float touchRadius, float spin = 0f)
    {
        frames = orbiterFrames;
        impactFrames = impact;
        damage = hitDamage;
        radius = orbitRadius;
        degreesPerSecond = speed;
        hitRadius = touchRadius;
        spriteSpin = spin;
        Source = AbilityUtil.Source; // the orbit's blessing, set while its level-up hook runs

        if (root == null)
        {
            root = new GameObject(RingName).transform;
        }

        while (orbiters.Count < count)
        {
            GameObject go = new GameObject("Orbiter");
            go.transform.SetParent(root, false);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = AbilityUtil.FxSortingLayer;
            sr.sortingOrder = 3;
            orbiters.Add(sr);
        }

        while (orbiters.Count > count)
        {
            Destroy(orbiters[orbiters.Count - 1].gameObject);
            orbiters.RemoveAt(orbiters.Count - 1);
        }

        Place();
    }

    /// <summary>An orbiter's damage landed on <paramref name="enemy"/> (Frost Orbit chills it).</summary>
    protected virtual void OnTouch(HealthController enemy) { }

    protected bool Active => ball == null || !ball.IsFrozen || ball.IsCarried;

    protected virtual void LateUpdate()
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
        spinAngle = Mathf.Repeat(spinAngle + spriteSpin * Time.deltaTime, 360f);
        animTime += Time.deltaTime;
        if (RegrowSeconds > 0f)
        {
            grown = Mathf.Min(orbiters.Count, grown + Time.deltaTime / RegrowSeconds);
        }

        Place();
    }

    private void Place()
    {
        if (root == null)
        {
            return;
        }

        Vector2 centre = (Vector2)transform.position + Offset;
        int inPlace = Ready;
        for (int i = 0; i < orbiters.Count; i++)
        {
            float a = (angle + i * 360f / orbiters.Count) * Mathf.Deg2Rad;
            Transform t = orbiters[i].transform;
            t.position = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
            orbiters[i].enabled = i < inPlace;
            t.rotation = spriteSpin != 0f ? Quaternion.Euler(0f, 0f, spinAngle + i * 90f) : Quaternion.identity;
            if (frames != null && frames.Length > 0)
            {
                orbiters[i].sprite = frames[(Mathf.FloorToInt(animTime * Fps) + i) % frames.Length];
            }
        }
    }

    protected virtual void FixedUpdate()
    {
        if (root == null || !Active || damage <= 0f)
        {
            return;
        }

        // Copied: a kill can run code (XP, room clear) that queries enemies again.
        hits.Clear();
        FindTouched(hits);
        for (int h = 0; h < hits.Count; h++)
        {
            HealthController enemy = hits[h];
            if (nextHit.TryGetValue(enemy, out float until) && Time.time < until)
            {
                continue;
            }

            if (AbilityUtil.Damage(enemy, damage, impactFrames, source: Source))
            {
                nextHit[enemy] = Time.time + RehitDelay;
                OnTouch(enemy);
            }
        }
    }

    /// <summary>Add every enemy the orbit touches right now (repeats are fine): those near an orbiter, unless overridden.</summary>
    protected virtual void FindTouched(List<HealthController> touched)
    {
        for (int i = 0; i < Ready; i++)
        {
            touched.AddRange(AbilityUtil.EnemiesInRadius(orbiters[i].transform.position, hitRadius));
        }
    }

    protected virtual void OnDestroy()
    {
        if (root != null)
        {
            Destroy(root.gameObject);
        }
    }
}
