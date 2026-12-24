using System;
using UnityEngine;

/// <summary>
/// The Marshal (holes 10+, route rooms only): a course marshal who times the fight. It never
/// attacks and backs off from the ball. A ring fills round it, and each time it's full the marshal
/// whistles for slow play, which costs a stroke (HoleManager adds it), up to
/// <see cref="MaxPenalties"/> per room. Beating it before its first whistle pays gold.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D))]
public class Marshal : MonoBehaviour
{
    /// <summary>Most slow-play strokes one room can cost, however many marshals its waves bring.</summary>
    public const int MaxPenalties = 2;

    /// <summary>The ring filled: a slow-play stroke.</summary>
    public static event Action OnSlowPlay;
    /// <summary>Beaten before its first whistle.</summary>
    public static event Action OnBeatenInTime;

    [Header("Frames")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] whistleFrames;
    [SerializeField] private Sprite[] deathFrames;
    [Tooltip("The timer ring, from empty to nearly full.")]
    [SerializeField] private Sprite[] ringFrames;

    [Header("Stopwatch")]
    [SerializeField] private float slowPlayTime = 15f;
    [Tooltip("How long it stands and blows the whistle (as it arrives, and at each penalty).")]
    [SerializeField] private float whistleTime = 0.8f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 1.1f;
    [Tooltip("Backs off while the ball is closer than this.")]
    [SerializeField] private float keepAway = 4f;
    [SerializeField] private float bodyRadius = 0.3f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 25f;

    private HealthController health;
    private Rigidbody2D rb;
    private Ball ball;
    private ExperienceController experience;
    private SpriteRenderer ring;
    private float elapsed;
    private float whistleLeft;
    private float animTime;
    private bool moving;
    private bool hasPenalised;

    /// <summary>The room it's timing (set as it spawns).</summary>
    public RoomController Room { get; set; }

    private bool IsTiming => Room != null && Room.SlowPlays < MaxPenalties;

    private void Awake()
    {
        health = GetComponent<HealthController>();
        rb = GetComponent<Rigidbody2D>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);
        whistleLeft = whistleTime;

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the marshal stands upright.
        transform.rotation = Quaternion.identity;

        ring = new GameObject("Slow Play Ring").AddComponent<SpriteRenderer>();
        ring.transform.SetParent(transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        ring.sortingLayerID = spriteRenderer.sortingLayerID;
        ring.sortingOrder = spriteRenderer.sortingOrder - 1;
    }

    private void Update()
    {
        if (health.IsDead)
        {
            return;
        }

        // A freeze stops its watch and a chill slows it.
        float dt = Time.deltaTime * EnemyStatus.SpeedOf(this);
        animTime += dt;
        whistleLeft -= dt;
        if (IsTiming)
        {
            elapsed += dt;
            if (elapsed >= slowPlayTime)
            {
                elapsed = 0f;
                hasPenalised = true;
                whistleLeft = whistleTime;
                Room.SlowPlays++;
                OnSlowPlay?.Invoke();
            }
        }

        ring.enabled = IsTiming;
        ring.sprite = ringFrames[Mathf.Min((int)(elapsed / slowPlayTime * ringFrames.Length), ringFrames.Length - 1)];

        Sprite[] frames = whistleLeft > 0f ? whistleFrames : moving ? walkFrames : idleFrames;
        float fps = whistleLeft > 0f ? 10f : moving ? 6f : 3f;
        spriteRenderer.sprite = frames[(int)(animTime * fps) % frames.Length];
    }

    private void FixedUpdate()
    {
        moving = false;
        float speed = EnemyStatus.SpeedOf(this);
        if (health.IsDead || ball == null || speed <= 0f || whistleLeft > 0f)
        {
            return;
        }

        Vector2 fromBall = rb.position - ball.Body.position;
        float facing = -fromBall.x;
        if (fromBall.magnitude < keepAway)
        {
            Vector2 heading = EnemyNav.Steer(rb.position, bodyRadius, fromBall.normalized);
            if (heading != Vector2.zero)
            {
                moving = true;
                facing = heading.x;
                rb.MovePosition(rb.position + heading * (moveSpeed * EnemyDifficulty.MoveSpeed * speed * Time.fixedDeltaTime));
            }
        }

        if (Mathf.Abs(facing) > 0.2f)
        {
            spriteRenderer.flipX = facing < 0f;
        }
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName,
                       spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        if (IsTiming && !hasPenalised)
        {
            OnBeatenInTime?.Invoke();
        }

        GameFeel.Shake(0.12f);
        gameObject.SetActive(false);
    }
}
