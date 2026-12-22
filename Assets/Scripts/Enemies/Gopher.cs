using UnityEngine;

/// <summary>
/// Gopher: tunnels under the turf (a moving dirt mound that can't be hit) towards the ball, then
/// the mound shakes (the telegraph) and it pops up with a bite that hurts and knocks the ball
/// away. It stays up for a moment (the only time the ball or blessings can hurt it), then dives
/// and starts tunnelling again. A frozen gopher is stuck: underground it stops, above ground it
/// stays up to be hit.
/// </summary>
[RequireComponent(typeof(HealthController))]
public class Gopher : MonoBehaviour
{
    private enum GopherState { Tunnelling, Surfacing, Up, Diving }

    [Header("Frames")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] moundFrames;
    [SerializeField] private Sprite[] riseFrames;
    [SerializeField] private Sprite[] upFrames;
    [SerializeField] private Sprite biteFrame;
    [SerializeField] private Sprite diveFrame;
    [SerializeField] private Sprite[] deathFrames;

    [Header("Tunnelling")]
    [SerializeField] private float tunnelSpeed = 3f;
    [Tooltip("Pops up after this long underground even if it hasn't reached the ball.")]
    [SerializeField] private float maxTunnelTime = 2.4f;
    [Tooltip("Pause underground after diving before it sets off again.")]
    [SerializeField] private float restUnderground = 0.4f;
    [Tooltip("Aims for a spot up to this far from the ball, so it doesn't always come up dead centre.")]
    [SerializeField] private float aimScatter = 0.35f;

    [Header("Attack")]
    [Tooltip("The mound shakes for this long before the gopher pops out (the telegraph).")]
    [SerializeField] private float surfaceTelegraph = 0.55f;
    [SerializeField] private float biteRadius = 0.75f;
    [SerializeField] private float biteDamage = 10f;
    [SerializeField] private float biteKnockback = 5f;
    [SerializeField] private float biteShowTime = 0.25f;
    [Tooltip("How long it stays up (and can be hit) before diving.")]
    [SerializeField] private float upTime = 1.7f;
    [SerializeField] private float diveTime = 0.25f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 30f;
    public float ExperienceReward => experienceReward;

    private static readonly Collider2D[] Overlaps = new Collider2D[4];
    private static ContactFilter2D wallFilter;
    private static bool filterReady;

    private Rigidbody2D rb;
    private Collider2D[] colliders;
    private HealthController health;
    private Ball ball;
    private ExperienceController experience;
    private GopherState state;
    private float timer;
    private float animTime;
    private float retargetAt;
    private Vector2 target;

    /// <summary>
    /// Only while it's up after the bite: the bite knocks the ball away fast, and a fast ball touching
    /// it would kill it the moment it surfaced.
    /// </summary>
    private bool vulnerable;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        colliders = GetComponents<Collider2D>();
        health = GetComponent<HealthController>();
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);
        // Nothing hurts it underground or mid-bite (its collider is off then too, so blessings can't find it).
        health.DamageFilters.Add(damage => vulnerable ? damage : 0f);
        transform.rotation = Quaternion.identity;

        if (!filterReady)
        {
            wallFilter = new ContactFilter2D { useTriggers = false };
            wallFilter.SetLayerMask(LayerMask.GetMask("Wall"));
            filterReady = true;
        }
    }

    private void OnEnable()
    {
        animTime = Random.value;
        StartTunnelling(Random.Range(0.3f, 0.7f));
    }

    private void Update()
    {
        if (health.IsDead)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        float dt = Time.deltaTime * speed;
        animTime += dt;
        if (speed <= 0f)
        {
            return; // frozen: hold still (and stay up, if it's up)
        }

        switch (state)
        {
            case GopherState.Tunnelling:
                Tunnel(dt);
                break;

            case GopherState.Surfacing:
                timer -= dt;
                // The mound shakes harder as it's about to burst.
                spriteRenderer.sprite = moundFrames[Mathf.FloorToInt(animTime * 18f) % moundFrames.Length];
                if (timer <= 0f)
                {
                    PopUp();
                }

                break;

            case GopherState.Up:
                timer -= dt;
                float upFor = upTime - timer;
                if (upFor < 0.08f)
                {
                    spriteRenderer.sprite = riseFrames[riseFrames.Length - 1];
                }
                else if (upFor < 0.08f + biteShowTime)
                {
                    spriteRenderer.sprite = biteFrame;
                }
                else
                {
                    if (!vulnerable)
                    {
                        SetExposed(true);
                    }

                    spriteRenderer.sprite = upFrames[Mathf.FloorToInt(animTime * 2.5f) % upFrames.Length];
                }

                if (timer <= 0f)
                {
                    state = GopherState.Diving;
                    timer = diveTime;
                }

                break;

            case GopherState.Diving:
                timer -= dt;
                spriteRenderer.sprite = diveFrame;
                if (timer <= 0f)
                {
                    StartTunnelling(restUnderground);
                }

                break;
        }
    }

    private void StartTunnelling(float rest)
    {
        state = GopherState.Tunnelling;
        timer = maxTunnelTime + rest;
        retargetAt = 0f;
        SetExposed(false);
    }

    private void Tunnel(float dt)
    {
        timer -= dt;
        spriteRenderer.sprite = moundFrames[Mathf.FloorToInt(animTime * 8f) % moundFrames.Length];
        if (timer > maxTunnelTime)
        {
            return; // resting after a dive
        }

        if (ball == null)
        {
            return;
        }

        if (Time.time >= retargetAt)
        {
            target = ball.Body.position + Random.insideUnitCircle * aimScatter;
            retargetAt = Time.time + 0.35f;
        }

        Vector2 position = rb.position;
        Vector2 next = Vector2.MoveTowards(position, target, tunnelSpeed * EnemyDifficulty.MoveSpeed * dt);
        // Underground there's no collider to sweep, so move it outright (MovePosition only takes the
        // last call before each physics step, which made it crawl at high frame rates).
        rb.position = next;
        transform.position = next;

        bool arrived = (next - target).sqrMagnitude < 0.04f;
        if ((arrived || timer <= 0f) && CanSurfaceAt(next))
        {
            state = GopherState.Surfacing;
            timer = surfaceTelegraph * EnemyDifficulty.TelegraphFor(this);
        }
    }

    /// <summary>Never pop up inside a tree, bumper, wall or gate (keep tunnelling a bit longer).</summary>
    private static bool CanSurfaceAt(Vector2 point)
    {
        return Physics2D.OverlapCircle(point, 0.3f, wallFilter, Overlaps) == 0;
    }

    private void PopUp()
    {
        state = GopherState.Up;
        timer = upTime;
        spriteRenderer.sortingLayerName = "Enemy";
        spriteRenderer.sortingOrder = 1;

        if (ball == null || ball.IsOutOfReach)
        {
            return;
        }

        Vector2 toBall = ball.Body.position - rb.position;
        if (toBall.sqrMagnitude > biteRadius * biteRadius)
        {
            return;
        }

        HealthController ballHealth = ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(biteDamage))
        {
            EliteEnemy.Leech(this, biteDamage);
            Vector2 away = toBall.sqrMagnitude > 0.0001f ? toBall.normalized : Random.insideUnitCircle.normalized;
            ball.Body.velocity = away * Mathf.Max(biteKnockback, ball.Body.velocity.magnitude);
            GameFeel.HitStop(0.04f);
            GameFeel.Shake(0.25f);
        }
    }

    /// <summary>Above ground it's solid and can be hit; underground it's just a mound on the turf.</summary>
    private void SetExposed(bool exposed)
    {
        vulnerable = exposed;
        foreach (Collider2D c in colliders)
        {
            c.enabled = exposed;
        }

        spriteRenderer.sortingLayerName = exposed ? "Enemy" : "Ground";
        spriteRenderer.sortingOrder = exposed ? 1 : 6;
    }

    private void HandleDeath()
    {
        if (deathFrames != null && deathFrames.Length > 0)
        {
            SpriteFx.Spawn(deathFrames, transform.position, 8f, "Enemy", spriteRenderer.sortingOrder);
        }

        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.12f);
        gameObject.SetActive(false);
    }
}
