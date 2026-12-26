using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base for blessing projectiles (ice shards, boomerangs, swords, shurikens). It handles the
/// sprite, lifetime and hitting enemies; each subclass only decides how it moves.
/// Projectiles have no colliders: they find enemies with overlap checks, so they never push the
/// ball or trip other triggers.
/// </summary>
public abstract class BlessingProjectile : MonoBehaviour
{
    public float Damage;
    public float HitRadius = 0.25f;
    public float Lifetime = 2f;
    /// <summary>Enemies it can hit before vanishing; 0 or less = unlimited.</summary>
    public int Pierce;
    /// <summary>Seconds before the same enemy can be hit again (boomerangs hit going out and back).</summary>
    public float RehitDelay = 0.5f;
    /// <summary>Degrees per second; 0 points the sprite along the direction of travel instead.</summary>
    public float Spin;
    public Sprite[] ImpactFrames;
    /// <summary>Extra effect on each enemy it damages (Ice Shards chill).</summary>
    public System.Action<HealthController> HitEffect;
    /// <summary>The blessing credited with its damage (run stats). Spawn takes the one whose hook is running.</summary>
    public AbilityDefinition Source;

    protected Vector2 velocity;
    protected float age;

    private SpriteRenderer sr;
    private Sprite[] frames;
    private float fps;
    private float animTime;
    private bool despawned;
    private readonly Dictionary<HealthController, float> nextHit = new Dictionary<HealthController, float>();
    private readonly List<HealthController> hits = new List<HealthController>();

    /// <summary>Projectile art is drawn at the same scale as the ball's sprite (0.6).</summary>
    public const float ArtScale = 0.6f;

    public Vector2 Position => transform.position;

    /// <summary>Never hit this one (Shrapnel flies on from the enemy the ball hit).</summary>
    public void Skip(HealthController enemy) => nextHit[enemy] = float.PositiveInfinity;

    /// <summary>It has hit this one, or was told to skip it.</summary>
    protected bool HasHit(HealthController enemy) => nextHit.ContainsKey(enemy);

    /// <summary>Create a projectile of type T at <paramref name="position"/>.</summary>
    public static T Spawn<T>(Vector2 position, Sprite[] frames, float fps = 12f) where T : BlessingProjectile
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.position = position;
        go.transform.localScale = Vector3.one * ArtScale;
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = AbilityUtil.FxSortingLayer;
        renderer.sortingOrder = 4;

        T projectile = go.AddComponent<T>();
        projectile.Source = AbilityUtil.Source;
        projectile.sr = renderer;
        projectile.frames = frames;
        projectile.fps = fps;
        if (frames != null && frames.Length > 0)
        {
            renderer.sprite = frames[0];
        }

        return projectile;
    }

    /// <summary>Move for one physics step. Call Despawn to end early.</summary>
    protected abstract void Move(float dt);

    protected virtual void OnHit(HealthController enemy) { }

    /// <summary>Called when the lifetime runs out, just before the projectile goes (fireballs explode).</summary>
    protected virtual void OnExpire() { }

    protected void Despawn()
    {
        if (!despawned)
        {
            despawned = true;
            Destroy(gameObject);
        }
    }

    private void FixedUpdate()
    {
        if (despawned)
        {
            return;
        }

        float dt = Time.fixedDeltaTime;
        age += dt;
        if (age >= Lifetime)
        {
            OnExpire();
            Despawn();
            return;
        }

        Move(dt);
        if (!despawned && UmbrellaCaddie.BlocksProjectile(transform.position))
        {
            Despawn(); // fizzles on an Umbrella Caddie's dome (no explosion either)
            return;
        }

        if (!despawned && Damage > 0f)
        {
            HitEnemies();
        }
    }

    private void HitEnemies()
    {
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        hits.Clear();
        hits.AddRange(AbilityUtil.EnemiesInRadius(transform.position, HitRadius));
        for (int i = 0; i < hits.Count; i++)
        {
            HealthController enemy = hits[i];
            if (nextHit.TryGetValue(enemy, out float until) && Time.time < until)
            {
                continue;
            }

            if (!AbilityUtil.Damage(enemy, Damage, ImpactFrames, source: Source))
            {
                continue;
            }

            nextHit[enemy] = Time.time + RehitDelay;
            HitEffect?.Invoke(enemy);
            OnHit(enemy);
            if (Damage <= 0f)
            {
                return; // it stuck in this one
            }

            if (Pierce > 0 && --Pierce == 0)
            {
                Despawn();
                return;
            }
        }
    }

    private void Update()
    {
        if (sr == null)
        {
            return;
        }

        animTime += Time.deltaTime;
        if (frames != null && frames.Length > 1)
        {
            sr.Loop(frames, animTime, fps);
        }

        if (Spin != 0f)
        {
            transform.Rotate(0f, 0f, Spin * Time.deltaTime);
        }
        else if (velocity.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
        }
    }

    /// <summary>Turn the flight towards <paramref name="wanted"/>, by at most this many degrees.</summary>
    protected void Steer(Vector2 wanted, float maxDegrees, float speed)
    {
        float current = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        float desired = Mathf.Atan2(wanted.y, wanted.x) * Mathf.Rad2Deg;
        velocity = Geometry.Direction(Mathf.MoveTowardsAngle(current, desired, maxDegrees) * Mathf.Deg2Rad) * speed;
    }
}
