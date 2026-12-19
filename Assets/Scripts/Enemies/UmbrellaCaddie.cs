using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Umbrella Caddie (holes 4+): a support enemy that counters blessings. It opens a golf umbrella
/// that shelters everything within <see cref="shieldRadius"/> (shown by a faint dome):
///  - blessing projectiles (spikes, swords, boomerangs, shurikens, fireballs, shards, ball
///    lightning) fizzle when they enter the dome (BlessingProjectile asks <see cref="BlocksProjectile"/>)
///  - every other blessing hit on an enemy inside it is halved (AbilityUtil.Damage and
///    ExplosionDmg ask <see cref="BlessingDamageFactor"/>), the caddie included
/// It never attacks. It shuffles after the middle of the other enemies, keeping out of the
/// ball's way, and goes down to any hit from the ball itself (PlayerDamage), so the answer is to
/// pick it off with a shot.
/// </summary>
[RequireComponent(typeof(HealthController))]
public class UmbrellaCaddie : MonoBehaviour
{
    [Header("Frames (umbrella held on the right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [Tooltip("Furled, half open, open.")]
    [SerializeField] private Sprite[] openFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private Sprite[] domeFrames;
    [Tooltip("Played where a blessing projectile fizzles on the dome.")]
    [SerializeField] private Sprite[] blockFrames;
    [SerializeField] private float idleFps = 3f;
    [SerializeField] private float walkFps = 6f;
    [SerializeField] private float deathFps = 8f;
    [SerializeField] private float domeFps = 2f;

    [Header("Umbrella")]
    [Tooltip("Radius of the shelter in tiles. The dome sprite's ring is drawn at 2 tiles.")]
    [SerializeField] private float shieldRadius = 2f;
    [Tooltip("Blessing damage to enemies under the umbrella is multiplied by this.")]
    [SerializeField, Range(0f, 1f)] private float blessingDamageFactor = 0.5f;
    [Tooltip("Pause after spawning before the umbrella starts to open.")]
    [SerializeField] private float openDelay = 0.3f;
    [Tooltip("How long the umbrella takes to open (it shelters nothing until it's open).")]
    [SerializeField] private float openDuration = 0.45f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 1.1f;
    [Tooltip("Other enemies this close count towards the spot it heads for.")]
    [SerializeField] private float guardRange = 9f;
    [Tooltip("Keeps at least this far from the ball where it can.")]
    [SerializeField] private float keepAway = 3f;
    [Tooltip("Stops once it's this close to its spot.")]
    [SerializeField] private float arriveDistance = 0.5f;
    [SerializeField] private float bodyRadius = 0.3f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 25f;
    [SerializeField] private float deathShake = 0.12f;

    private static readonly List<UmbrellaCaddie> Open = new List<UmbrellaCaddie>();
    private static readonly RaycastHit2D[] CastHits = new RaycastHit2D[4];
    private static readonly float[] SteerAngles = { 0f, 40f, -40f, 80f, -80f };

    private HealthController health;
    private Rigidbody2D rb;
    private Ball ball;
    private ExperienceController experience;
    private SpriteRenderer dome;
    private ContactFilter2D solidFilter;
    private float age;
    private float animTime;
    private bool moving;

    /// <summary>True once the umbrella is fully open (it shelters nothing before that).</summary>
    public bool IsOpen { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Open.Clear();
    }

    // ------------------------------------------------------------------ queries for blessings

    /// <summary>What blessing damage to an enemy at <paramref name="position"/> is multiplied by (1 outside every umbrella).</summary>
    public static float BlessingDamageFactor(Vector2 position)
    {
        float factor = 1f;
        for (int i = 0; i < Open.Count; i++)
        {
            UmbrellaCaddie u = Open[i];
            if (u.Shelters(position))
            {
                factor = Mathf.Min(factor, u.blessingDamageFactor);
            }
        }

        return factor;
    }

    /// <summary>
    /// Is <paramref name="position"/> under an open umbrella? Blessing projectiles there fizzle;
    /// this plays the fizzle effect when it returns true.
    /// </summary>
    public static bool BlocksProjectile(Vector2 position)
    {
        for (int i = 0; i < Open.Count; i++)
        {
            UmbrellaCaddie u = Open[i];
            if (u.Shelters(position))
            {
                if (u.blockFrames != null && u.blockFrames.Length > 0)
                {
                    SpriteFx.Spawn(u.blockFrames, position, 20f, AbilityUtil.FxSortingLayer, 6);
                }

                return true;
            }
        }

        return false;
    }

    private bool Shelters(Vector2 position)
    {
        return ((Vector2)transform.position - position).sqrMagnitude <= shieldRadius * shieldRadius;
    }

    /// <summary>Damage that finishes it off: any hit from the ball itself does (see PlayerDamage).</summary>
    public float LethalDamage
    {
        get
        {
            float taken = Mathf.Max(0.01f, health.DamageTakenMultiplier * health.DifficultyMultiplier);
            return health.CurrentHealth / taken + 1f;
        }
    }

    // ------------------------------------------------------------------ lifecycle

    private void Awake()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        health = GetComponent<HealthController>();
        rb = GetComponent<Rigidbody2D>();
        ball = FindObjectOfType<Ball>();
        experience = FindObjectOfType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);

        solidFilter = new ContactFilter2D { useTriggers = false };
        solidFilter.SetLayerMask(LayerMask.GetMask("Wall"));

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the caddie stands upright.
        transform.rotation = Quaternion.identity;

        GameObject domeGo = new GameObject("Umbrella Dome");
        domeGo.transform.SetParent(transform, false);
        dome = domeGo.AddComponent<SpriteRenderer>();
        dome.sortingLayerName = "Ground"; // on the grass, under the ball and enemies
        dome.sortingOrder = 5;
        dome.enabled = false;
        if (domeFrames != null && domeFrames.Length > 0 && domeFrames[0] != null)
        {
            // The ring is drawn 2 tiles out; scale it to the shelter's radius.
            domeGo.transform.localScale = Vector3.one * (shieldRadius / 2f);
        }
    }

    private void OnEnable()
    {
        age = 0f;
        IsOpen = false;
        animTime = Random.value;
    }

    private void OnDisable()
    {
        Close();
    }

    private void Update()
    {
        if (health.IsDead)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        age += Time.deltaTime;
        animTime += Time.deltaTime * Mathf.Max(speed, 0f);

        if (!IsOpen && age >= openDelay + openDuration)
        {
            IsOpen = true;
            if (!Open.Contains(this))
            {
                Open.Add(this);
            }
        }

        Animate();
    }

    private void FixedUpdate()
    {
        moving = false;
        if (health.IsDead || rb == null || ball == null)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f || age < openDelay + openDuration)
        {
            return; // frozen, or still opening the umbrella (it stands still for that)
        }

        Vector2 position = rb.position;
        Vector2 toGoal = GuardSpot(position) - position;
        if (toGoal.magnitude <= arriveDistance)
        {
            FaceBall();
            return;
        }

        Vector2 heading = Steer(toGoal.normalized);
        if (heading == Vector2.zero)
        {
            FaceBall();
            return;
        }

        moving = true;
        rb.MovePosition(position + heading * moveSpeed * EnemyDifficulty.MoveSpeed * speed * Time.fixedDeltaTime);
        if (Mathf.Abs(heading.x) > 0.2f && spriteRenderer != null)
        {
            spriteRenderer.flipX = heading.x < 0f;
        }
    }

    /// <summary>
    /// The middle of the other enemies nearby, pushed away from the ball if that's too close to it
    /// (with no one else around, it just backs off from the ball).
    /// </summary>
    private Vector2 GuardSpot(Vector2 position)
    {
        Vector2 sum = Vector2.zero;
        int count = 0;
        List<HealthController> nearby = AbilityUtil.EnemiesInRadius(position, guardRange, health);
        for (int i = 0; i < nearby.Count; i++)
        {
            if (nearby[i].GetComponent<UmbrellaCaddie>() != null)
            {
                continue; // two caddies would just chase each other
            }

            sum += (Vector2)nearby[i].transform.position;
            count++;
        }

        Vector2 ballPosition = ball.Body.position;
        Vector2 spot = count > 0 ? sum / count : position;
        Vector2 fromBall = spot - ballPosition;
        if (fromBall.magnitude < keepAway)
        {
            Vector2 away = fromBall.sqrMagnitude > 0.0001f ? fromBall.normalized : (position - ballPosition).normalized;
            spot = ballPosition + away * keepAway;
        }

        return spot;
    }

    /// <summary>Straight at the spot if the way is clear, otherwise the smallest turn that is (none: stay put).</summary>
    private Vector2 Steer(Vector2 desired)
    {
        float look = bodyRadius + 0.4f;
        for (int i = 0; i < SteerAngles.Length; i++)
        {
            float r = SteerAngles[i] * Mathf.Deg2Rad;
            Vector2 candidate = new Vector2(desired.x * Mathf.Cos(r) - desired.y * Mathf.Sin(r),
                                            desired.x * Mathf.Sin(r) + desired.y * Mathf.Cos(r));
            if (Physics2D.CircleCast(rb.position, bodyRadius, candidate, solidFilter, CastHits, look) == 0)
            {
                return candidate;
            }
        }

        return Vector2.zero;
    }

    private void FaceBall()
    {
        float dx = ball.Body.position.x - rb.position.x;
        if (Mathf.Abs(dx) > 0.3f && spriteRenderer != null)
        {
            spriteRenderer.flipX = dx < 0f;
        }
    }

    private void Animate()
    {
        if (spriteRenderer == null)
        {
            return;
        }

        if (age < openDelay)
        {
            SetFrame(openFrames, 0);
        }
        else if (!IsOpen)
        {
            int frame = Mathf.FloorToInt((age - openDelay) / Mathf.Max(0.01f, openDuration) * (openFrames?.Length ?? 1));
            SetFrame(openFrames, Mathf.Min(frame, (openFrames?.Length ?? 1) - 1));
        }
        else if (moving)
        {
            SetFrame(walkFrames, Mathf.FloorToInt(animTime * walkFps));
        }
        else
        {
            SetFrame(idleFrames, Mathf.FloorToInt(animTime * idleFps));
        }

        if (dome != null)
        {
            dome.enabled = IsOpen && domeFrames != null && domeFrames.Length > 0;
            if (dome.enabled)
            {
                dome.sprite = domeFrames[Mathf.FloorToInt(Time.time * domeFps) % domeFrames.Length];
            }
        }
    }

    private void SetFrame(Sprite[] frames, int index)
    {
        if (frames != null && frames.Length > 0)
        {
            spriteRenderer.sprite = frames[Mathf.Abs(index) % frames.Length];
        }
    }

    private void Close()
    {
        IsOpen = false;
        Open.Remove(this);
        if (dome != null)
        {
            dome.enabled = false;
        }
    }

    private void HandleDeath()
    {
        Close();
        if (deathFrames != null && deathFrames.Length > 0 && spriteRenderer != null)
        {
            SpriteFx.Spawn(deathFrames, transform.position, deathFps,
                           spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder, spriteRenderer.flipX);
        }

        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(deathShake);
        gameObject.SetActive(false);
    }
}
