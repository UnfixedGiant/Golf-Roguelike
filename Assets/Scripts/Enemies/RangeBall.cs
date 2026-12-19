using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A range ball fired by the BallMachine or The Range Master. Flies straight, bounces off walls and
/// solid props a set number of times, and hurts the player's ball on touch (then it's spent). Pooled.
/// The Range Master's balls can also:
///  - wait where they were fired before setting off (Hold), so a row of them leaves together;
///  - stay on the floor once their flight is over (Linger), slowing to a roll and bouncing round as
///    obstacles that still hurt. A ball moving at bowl-through speed smashes a rolling one unhurt.
/// </summary>
public class RangeBall : MonoBehaviour
{
    private const float Radius = 0.12f;
    /// <summary>At most this many rolling balls at once: the oldest goes when another starts rolling.</summary>
    private const int MaxLingering = 18;
    private const float LingerSpeed = 1.1f;
    private const float LingerBlink = 0.6f;

    private static readonly Stack<RangeBall> Pool = new Stack<RangeBall>();
    private static readonly List<RangeBall> Active = new List<RangeBall>();
    private static readonly List<RangeBall> Lingering = new List<RangeBall>();
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[1];
    private static ContactFilter2D wallFilter;
    private static bool filterReady;
    private static Ball ball;
    private static PlayerDamage ballDamage;
    private static float ballRadius;

    private SpriteRenderer sr;
    private Sprite[] frames;
    private Vector2 velocity;
    private float damage;
    private float life;
    private float age;
    private float hold;
    private float linger;
    private bool rolling;
    private int bouncesLeft;

    /// <summary>Optional extras for a shot (see the class summary).</summary>
    public struct Extras
    {
        /// <summary>Seconds it waits where it was fired before moving.</summary>
        public float Hold;
        /// <summary>Seconds it stays on the floor as a rolling obstacle after its flight (0: none).</summary>
        public float Linger;
    }

    public static void Fire(Sprite[] frames, Vector2 position, Vector2 velocity, float damage, float life, int bounces)
    {
        Fire(frames, position, velocity, damage, life, bounces, default);
    }

    public static void Fire(Sprite[] frames, Vector2 position, Vector2 velocity, float damage, float life, int bounces, Extras extras)
    {
        if (frames == null || frames.Length == 0)
        {
            return;
        }

        if (!filterReady)
        {
            wallFilter = new ContactFilter2D { useTriggers = false };
            wallFilter.SetLayerMask(LayerMask.GetMask("Wall"));
            filterReady = true;
        }

        if (ball == null)
        {
            ball = FindObjectOfType<Ball>();
            Collider2D c = ball != null ? ball.GetComponent<Collider2D>() : null;
            ballRadius = c != null ? c.bounds.extents.x : 0.2f;
            ballDamage = ball != null ? ball.GetComponentInChildren<PlayerDamage>() : null;
        }

        RangeBall shot = null;
        while (Pool.Count > 0 && shot == null)
        {
            shot = Pool.Pop(); // destroyed with a scene reload: skip
        }

        if (shot == null)
        {
            GameObject go = new GameObject("Range Ball");
            shot = go.AddComponent<RangeBall>();
            shot.sr = go.AddComponent<SpriteRenderer>();
            shot.sr.sortingLayerName = "Ability";
            shot.sr.sortingOrder = 2;
            // Drawn at the player's ball scale, so a range ball never looks bigger than the real one.
            go.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        }

        shot.frames = frames;
        shot.velocity = velocity;
        shot.damage = damage;
        shot.life = life;
        shot.age = 0f;
        shot.hold = Mathf.Max(0f, extras.Hold);
        shot.linger = Mathf.Max(0f, extras.Linger);
        shot.rolling = false;
        shot.bouncesLeft = bounces;
        shot.sr.sprite = frames[0];
        shot.sr.color = Color.white;
        shot.transform.position = position;
        shot.gameObject.SetActive(true);
        if (Active.Count > 128)
        {
            Active.RemoveAll(b => b == null); // left over from a scene reload
            Lingering.RemoveAll(b => b == null);
        }

        Active.Add(shot);
    }

    /// <summary>Every range ball in flight or rolling vanishes (a boss beaten, a hole cleared).</summary>
    public static void ClearAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            if (Active[i] != null)
            {
                Active[i].Despawn();
            }
        }

        Active.Clear();
        Lingering.Clear();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        if (hold > 0f)
        {
            hold -= dt;
            sr.sprite = frames[0];
            TouchBall(transform.position);
            return;
        }

        age += dt;
        if (age >= life)
        {
            if (!rolling && linger > 0f)
            {
                StartRolling();
            }
            else
            {
                Despawn();
                return;
            }
        }

        if (rolling)
        {
            // Slow to a roll, and blink out at the end.
            float speed = velocity.magnitude;
            if (speed > LingerSpeed)
            {
                velocity *= Mathf.Max(LingerSpeed / speed, 1f - 3f * dt);
            }

            float left = life - age;
            sr.color = left < LingerBlink && Mathf.FloorToInt(left * 12f) % 2 == 0
                ? new Color(1f, 1f, 1f, 0.35f)
                : new Color(0.85f, 0.85f, 0.85f, 1f);
        }

        float spin = rolling ? Mathf.Max(3f, velocity.magnitude * 3f) : 12f;
        sr.sprite = frames[Mathf.FloorToInt(age * spin) % frames.Length];

        Vector2 position = transform.position;
        Vector2 step = velocity * dt;
        float distance = step.magnitude;
        if (distance > 0f && Physics2D.CircleCast(position, Radius, step / distance, wallFilter, Hits, distance) > 0)
        {
            if (!rolling && bouncesLeft <= 0)
            {
                if (linger <= 0f)
                {
                    Despawn();
                    return;
                }

                StartRolling();
            }

            bouncesLeft--;
            position = Hits[0].centroid + Hits[0].normal * 0.01f;
            velocity = Vector2.Reflect(velocity, Hits[0].normal);
        }
        else
        {
            position += step;
        }

        transform.position = position;
        TouchBall(position);
    }

    private void StartRolling()
    {
        rolling = true;
        age = 0f;
        life = linger;
        Lingering.Add(this);
        while (Lingering.Count > MaxLingering)
        {
            RangeBall oldest = Lingering[0];
            Lingering.RemoveAt(0);
            if (oldest != null && oldest != this)
            {
                oldest.Despawn();
            }
        }
    }

    private void TouchBall(Vector2 position)
    {
        if (ball == null || ball.IsFrozen || !ball.isActiveAndEnabled
            || (ball.Body.position - position).sqrMagnitude > (ballRadius + Radius) * (ballRadius + Radius))
        {
            return;
        }

        // A ball bowling through at full tilt smashes a rolling range ball out of its way.
        if (rolling && ballDamage != null && ballDamage.IsDangerous
            && ball.Body.velocity.sqrMagnitude >= EnemyDifficulty.BowlThroughSpeed * EnemyDifficulty.BowlThroughSpeed)
        {
            Despawn();
            return;
        }

        HealthController health = ball.GetComponent<HealthController>();
        Vector2 push = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : (ball.Body.position - position).normalized;
        if (health != null && health.TakeDamage(damage))
        {
            ball.Body.velocity += push * 2.5f;
            GameFeel.Shake(0.15f);
        }

        Despawn();
    }

    private void Despawn()
    {
        if (!gameObject.activeSelf)
        {
            return;
        }

        gameObject.SetActive(false);
        Active.Remove(this);
        Lingering.Remove(this);
        Pool.Push(this);
    }
}
