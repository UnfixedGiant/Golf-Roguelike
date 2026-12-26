using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Yeti (Glacier, holes 10+): walks slowly at the ball. Close by, it pounds the ground: a ring of frost grows out
/// from it, with one gap that shows from the start of the wind-up, and solid things (its own ice blocks too)
/// shelter the ball. Further off, it lobs an ice block that stays where it lands, a few at a time. While winding
/// up it takes half damage from the front, and it can't turn; after a pound it's winded: the time to hit it.
/// It has no contact damage.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D), typeof(FrontGuard))]
public class Yeti : MonoBehaviour
{
    private enum YetiState { Walking, PoundWindup, Winded, ThrowWindup, Thrown }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] poundWindupFrames;
    [SerializeField] private Sprite poundFrame;
    [SerializeField] private Sprite[] recoverFrames;
    [SerializeField] private Sprite[] throwWindupFrames;
    [SerializeField] private Sprite throwFrame;
    [SerializeField] private Sprite[] deathFrames;
    [Tooltip("The gap centred on the right.")]
    [SerializeField] private Sprite[] ringFrames;
    [SerializeField] private Sprite warnSprite;

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 0.9f;
    [SerializeField] private float stopDistance = 1.2f;

    [Header("Ground pound")]
    [SerializeField] private float poundRange = 3.2f;
    [Tooltip("Seconds after its last attack.")]
    [SerializeField] private float poundInterval = 2.5f;
    [SerializeField] private float poundWindupTime = 1f;
    [SerializeField] private float ringRadius = 3.5f;
    [SerializeField] private float ringTime = 0.6f;
    [SerializeField] private float ringDamage = 15f;
    [SerializeField] private float ringFrost = 40f;
    [SerializeField] private float windedTime = 1f;

    [Header("Throw")]
    [Tooltip("Seconds after its last attack.")]
    [SerializeField] private float throwInterval = 4f;
    [SerializeField] private float throwWindupTime = 0.8f;
    [SerializeField] private float flightTime = 1f;
    [SerializeField] private float throwDamage = 10f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 60f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.45f;
    private const float RingBand = 0.45f;
    private const float GapHalfAngle = 35f;
    private const float SplatRadius = 0.75f;
    private const int MaxBlocks = 3;

    private readonly List<RottenLog> blocks = new List<RottenLog>(); // standing, oldest first
    private Rigidbody2D rb;
    private HealthController health;
    private FrontGuard guard;
    private Ball ball;
    private HealthController ballHealth;
    private ExperienceController experience;
    private CourseGenerator course;
    private SpriteRenderer warn;
    private SpriteRenderer ring;
    private YetiState state;
    private Vector2Int home;
    private Vector2 gap;
    private float timer;     // seconds left in the state
    private float windUp;    // this attack's whole wind-up
    private float since;     // seconds of walking since the last attack
    private float ringAge = -1f;
    private float animTime;
    private bool ringHit;

    private bool WindingUp => state == YetiState.PoundWindup || state == YetiState.ThrowWindup;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        guard = GetComponent<FrontGuard>();
        ball = FindAnyObjectByType<Ball>();
        experience = FindAnyObjectByType<ExperienceController>();
        course = FindAnyObjectByType<CourseGenerator>();
        home = Vector2Int.FloorToInt(transform.position);
        health.OnDeath.AddListener(HandleDeath);
        health.DamageFilters.Add(damage => !health.TakingBlessingDamage && WindingUp && guard.CameFromFront ? damage * 0.5f : damage);

        // Rooms spawn enemies turned to face the ball (that's how tees aim); the Yeti stands upright.
        transform.rotation = Quaternion.identity;
        if (ball != null)
        {
            ballHealth = ball.GetComponent<HealthController>();
            guard.Facing = (ball.Body.position - (Vector2)transform.position).normalized;
        }

        since = poundInterval * 0.6f;
    }

    // Made here, not in Awake: an elite's marker is placed over whatever is drawn as it spawns.
    private void Start()
    {
        warn = MakeGroundPart("Pound Warning", 5);
        warn.sprite = warnSprite;
        ring = MakeGroundPart("Pound Ring", 8);
    }

    private SpriteRenderer MakeGroundPart(string partName, int order)
    {
        SpriteRenderer part = SpriteAnim.NewSprite(partName, transform, "Ground", order); // under the ball and enemies
        part.enabled = false;
        return part;
    }

    private void FixedUpdate()
    {
        rb.velocity = Vector2.zero;
        if (health.IsDead || ball == null)
        {
            return;
        }

        TickRing(); // already on its way: stopping the Yeti doesn't stop it
        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            if (WindingUp)
            {
                EndAttack();
            }

            return;
        }

        // A chill drags it out; Swift is already in TelegraphFor.
        float dt = Time.fixedDeltaTime * Mathf.Min(1f, speed);
        timer -= dt;
        switch (state)
        {
            case YetiState.Walking:
                since += dt;
                Walk(speed);
                break;

            case YetiState.PoundWindup:
                if (timer <= 0f)
                {
                    Pound();
                }

                break;

            case YetiState.ThrowWindup:
                if (timer <= 0f)
                {
                    Throw();
                }

                break;

            default:
                if (timer <= 0f)
                {
                    EndAttack();
                }

                break;
        }
    }

    private void Walk(float speed)
    {
        Vector2 toBall = ball.Body.position - rb.position;
        float distance = toBall.magnitude;
        if (distance > 0.01f)
        {
            guard.Facing = toBall / distance;
        }

        if (!ball.IsOutOfReach)
        {
            bool near = distance <= poundRange && EnemyNav.IsClear(rb.position, ball.Body.position, 0f);
            if (near && since >= poundInterval)
            {
                gap = PickGap();
                Quaternion turn = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.right, gap));
                warn.transform.localRotation = ring.transform.localRotation = turn;
                warn.enabled = true;
                BeginWindUp(YetiState.PoundWindup, poundWindupTime);
                return;
            }

            if (!near && since >= throwInterval)
            {
                BeginWindUp(YetiState.ThrowWindup, throwWindupTime);
                return;
            }
        }

        if (distance > stopDistance)
        {
            rb.velocity = EnemyNav.Toward(rb.position, ball.Body.position, BodyRadius)
                          * (walkSpeed * EnemyDifficulty.MoveSpeed * speed);
        }
    }

    private void BeginWindUp(YetiState attack, float time)
    {
        state = attack;
        timer = windUp = time * EnemyDifficulty.TelegraphFor(this);
    }

    private void EndAttack()
    {
        state = YetiState.Walking;
        since = 0f;
        warn.enabled = false;
    }

    /// <summary>To one side of the ball, where there's open floor to get to; straight at the ball only if nowhere is.</summary>
    private Vector2 PickGap()
    {
        Vector2 toBall = (ball.Body.position - rb.position).normalized;
        float side = Random.value < 0.5f ? -1f : 1f;
        float first = Random.Range(40f, 90f);
        foreach (float angle in new[] { first, -first, 40f, -40f, 90f, -90f, 120f, -120f, 150f, -150f, 180f })
        {
            Vector2 way = Quaternion.Euler(0f, 0f, angle * side) * toBall;
            Vector2 spot = rb.position + way * 2f;
            if (course.Obstacles.IsWalkable(course.Layout, Vector2Int.FloorToInt(spot)) && EnemyNav.IsClear(rb.position, spot, 0f))
            {
                return way;
            }
        }

        return toBall;
    }

    private void Pound()
    {
        state = YetiState.Winded;
        timer = windedTime;
        warn.enabled = false;
        ringAge = 0f;
        ringHit = false;
        GameFeel.Shake(0.25f);
    }

    /// <summary>The ring grows out and hits the ball once as its edge passes.</summary>
    private void TickRing()
    {
        if (ringAge < 0f)
        {
            return;
        }

        float previous = ringRadius * Mathf.Clamp01(ringAge / ringTime);
        ringAge += Time.fixedDeltaTime;
        float radius = ringRadius * Mathf.Clamp01(ringAge / ringTime);
        Vector2 away = ball.Body.position - rb.position;
        float d = away.magnitude;
        if (!ringHit && !ball.IsOutOfReach && d >= previous - RingBand && d <= radius + RingBand
            && Vector2.Angle(gap, away) > GapHalfAngle && EnemyNav.IsClear(rb.position, ball.Body.position, 0f))
        {
            ringHit = true;
            // Frost goes on a ball that's already invincible too, but not with a hit that's blocked (as a snowball's).
            bool invincible = ballHealth.IsInvincible;
            bool hurt = !invincible && ballHealth.TakeDamage(ringDamage);
            if (hurt)
            {
                EliteEnemy.Leech(this, ringDamage);
            }

            if (hurt || invincible)
            {
                BallFrost.Add(ball, ringFrost);
            }
        }

        if (ringAge >= ringTime)
        {
            ringAge = -1f;
        }
    }

    private void Throw()
    {
        state = YetiState.Thrown;
        timer = 0.3f;

        // Where the ball will stop, short of the first wall (the prediction ignores walls).
        Vector2 target = ball.Body.position;
        Vector2 roll = ball.PredictRestPosition() - target;
        float distance = roll.magnitude;
        if (distance > 0.01f)
        {
            RaycastHit2D[] hit = new RaycastHit2D[1];
            if (Physics2D.Raycast(target, roll / distance, Geometry.WallFilter, hit, distance) > 0)
            {
                distance = hit[0].distance;
            }

            target += roll.normalized * distance;
        }

        LobbedSnowball.Throw(transform.parent, rb.position + Vector2.up * 0.6f, target, flightTime * EnemyDifficulty.TelegraphFor(this),
                             SplatRadius, new[] { course.ArtFrames("IceBlock")[0] }, Land, 1f);
    }

    /// <summary>A block came down. The Yeti may be gone by now, so this doesn't touch its transform.</summary>
    private void Land(Vector2 at)
    {
        RottenLog block = null;
        if (ball != null && !ball.IsOutOfReach && Vector2.Distance(ball.Body.position, at) <= SplatRadius)
        {
            if (ballHealth.TakeDamage(throwDamage))
            {
                EliteEnemy.Leech(this, throwDamage);
                GameFeel.Shake(0.2f);
            }
        }
        else
        {
            block = course.TryAddIceBlock(Vector2Int.FloorToInt(at), home);
        }

        if (block == null)
        {
            SpriteFx.Spawn(course.ArtFrames("IceChips"), at, 16f, "Player", 3);
            return;
        }

        blocks.Add(block);
        block.Broken += () => blocks.Remove(block);
        if (blocks.Count > MaxBlocks)
        {
            blocks[0].Shatter();
        }
    }

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        bool early = timer > windUp * 0.5f;
        switch (state)
        {
            case YetiState.PoundWindup: spriteRenderer.sprite = poundWindupFrames[early ? 0 : 1]; break;
            case YetiState.ThrowWindup: spriteRenderer.sprite = throwWindupFrames[early ? 0 : 1]; break;
            case YetiState.Thrown: spriteRenderer.sprite = throwFrame; break;
            case YetiState.Winded:
                if (timer > windedTime - 0.2f) spriteRenderer.sprite = poundFrame;
                else spriteRenderer.Loop(recoverFrames, animTime, 4f);
                break;

            default:
                bool walking = rb.velocity.sqrMagnitude > 0.01f;
                spriteRenderer.Loop(walking ? walkFrames : idleFrames, animTime, walking ? 6f : 3f);
                break;
        }

        if (Mathf.Abs(guard.Facing.x) > 0.15f)
        {
            spriteRenderer.flipX = guard.Facing.x < 0f;
        }

        if (ring != null)
        {
            ring.enabled = ringAge >= 0f;
            if (ring.enabled)
            {
                ring.sprite = ringFrames[Mathf.Min((int)(ringAge / ringTime * ringFrames.Length), ringFrames.Length - 1)];
            }
        }
    }

    // The warning and the ring are its children, so they go with it.
    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName,
                       spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.25f);
        gameObject.SetActive(false);
    }
}
