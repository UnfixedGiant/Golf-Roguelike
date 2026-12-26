using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Curling Sweeper (Glacier, holes 4+): a support enemy that keeps its distance. It sweeps lanes of ice towards
/// the ball, from the tee nearest the ball (or from its own feet), which carry a dashing tee twice as far, and
/// slides curling stones at the ball. The stones stay in the room, for the ball to launch at enemies.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D))]
public class CurlingSweeper : MonoBehaviour
{
    private enum SweeperState { Idle, Sweeping, Pushing }

    [Header("Frames (facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] idleFrames;
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] sweepFrames;
    [Tooltip("Crouched behind the stone, then letting it go.")]
    [SerializeField] private Sprite[] pushFrames;
    [SerializeField] private Sprite[] deathFrames;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 1.3f;
    [Tooltip("Backs off from a ball closer than this.")]
    [SerializeField] private float keepAway = 4.5f;
    [Tooltip("Comes closer than this, and throws from no further.")]
    [SerializeField] private float comeWithin = 7f;

    [Header("Ice lane")]
    [SerializeField] private float laneInterval = 4f;
    [SerializeField] private float sweepTime = 0.6f;
    [SerializeField] private int laneLength = 6;
    [SerializeField] private float laneTime = 4f;
    [Tooltip("Its rounded left end, and a middle tile.")]
    [SerializeField] private Sprite[] laneSprites;

    [Header("Curling stones")]
    [SerializeField] private float stoneInterval = 6f;
    [SerializeField] private float pushTime = 0.7f;
    [SerializeField] private float stoneSpeed = 8f;
    [SerializeField] private float stoneDamage = 8f;
    [Tooltip("What a launched stone does to enemies, before the hole's enemy HP multiplier.")]
    [SerializeField] private float launchedDamage = 40f;
    [Tooltip("Past this many of its stones in the room, the oldest crumbles.")]
    [SerializeField] private int maxStones = 3;
    [SerializeField] private Sprite[] stoneFrames;
    [SerializeField] private Sprite[] dustFrames;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 35f;
    public float ExperienceReward => experienceReward;

    private const float BodyRadius = 0.3f;
    private const float FollowThrough = 0.35f;
    private const float TeeRange = 12f;

    private readonly List<CurlingStone> stones = new List<CurlingStone>();
    private Rigidbody2D rb;
    private HealthController health;
    private Ball ball;
    private CourseGenerator course;
    private ExperienceController experience;
    private SpriteRenderer heldStone;
    private SweeperState state;
    private Vector2 aim;
    private float timer;
    private float laneTimer;
    private float stoneTimer;
    private float letGo;       // seconds left of the follow-through
    private float animTime;
    private bool moving;

    /// <summary>The middle of its body: the pivot is at its feet.</summary>
    private Vector2 Middle => rb.position + Vector2.up * 0.35f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        ball = FindAnyObjectByType<Ball>();
        course = FindAnyObjectByType<CourseGenerator>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);
        transform.rotation = Quaternion.identity; // rooms spawn enemies turned to face the ball

        // It shows which way the stone will go.
        heldStone = SpriteAnim.NewSprite("Held Stone", transform, "Enemy", 2);
        heldStone.sprite = stoneFrames[0];
        heldStone.enabled = false;
    }

    private void OnEnable()
    {
        animTime = Random.value;
        laneTimer = laneInterval * 0.4f;
        stoneTimer = stoneInterval * 0.5f;
        letGo = 0f;
        SetState(SweeperState.Idle, 0f);
    }

    private void FixedUpdate()
    {
        moving = false;
        if (health.IsDead || ball == null)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            SetState(SweeperState.Idle, 0f); // stopping it cancels what it was doing
            return;
        }

        float dt = Time.fixedDeltaTime * Mathf.Min(1f, speed); // a chill drags it out; Swift is already in TelegraphFor
        timer -= dt;
        laneTimer -= dt;
        stoneTimer -= dt;
        letGo -= dt;
        switch (state)
        {
            case SweeperState.Sweeping:
                if (timer <= 0f)
                {
                    SweepLane();
                    laneTimer = laneInterval;
                    SetState(SweeperState.Idle, 0f);
                }

                break;

            case SweeperState.Pushing:
                if (timer <= 0f)
                {
                    PushStone();
                    stoneTimer = stoneInterval;
                    letGo = FollowThrough;
                    SetState(SweeperState.Idle, 0f);
                }

                break;

            default:
                if (letGo <= 0f && !TryAttack())
                {
                    Walk(speed);
                }

                break;
        }
    }

    private bool TryAttack()
    {
        Vector2 toBall = ball.Body.position - Middle;
        if (ball.IsOutOfReach || toBall.magnitude > comeWithin)
        {
            return false;
        }

        if (stoneTimer <= 0f && EnemyNav.IsClear(Middle, ball.Body.position, CurlingStone.Radius))
        {
            // Locked now, so the stone in front of it shows where it will go.
            aim = (EnemyDifficulty.LeadTarget(ball) - Middle).normalized;
            if (EnemyNav.IsClear(Middle, Middle + aim * CurlingStone.HeldAt, CurlingStone.Radius))
            {
                Face(aim.x);
                SetState(SweeperState.Pushing, pushTime * EnemyDifficulty.TelegraphFor(this));
                return true;
            }
        }

        if (laneTimer <= 0f && EnemyNav.IsClear(Middle, ball.Body.position, 0f))
        {
            Face(toBall.x);
            SetState(SweeperState.Sweeping, sweepTime * EnemyDifficulty.TelegraphFor(this));
            return true;
        }

        return false;
    }

    /// <summary>Backs away from a close ball, follows a far or hidden one, and otherwise stands its ground.</summary>
    private void Walk(float speed)
    {
        Vector2 toBall = ball.Body.position - rb.position;
        Face(toBall.x);
        Vector2 way = Vector2.zero;
        if (toBall.magnitude < keepAway)
        {
            way = -toBall.normalized;
        }
        else if (toBall.magnitude > comeWithin || !EnemyNav.IsClear(Middle, ball.Body.position, 0f))
        {
            way = EnemyNav.Toward(rb.position, ball.Body.position, BodyRadius);
        }

        if (way != Vector2.zero)
        {
            way = EnemyNav.Steer(rb.position, BodyRadius, way);
        }

        moving = way != Vector2.zero;
        if (moving)
        {
            rb.MovePosition(rb.position + way * (moveSpeed * EnemyDifficulty.MoveSpeed * speed * Time.fixedDeltaTime));
        }
    }

    private void SweepLane()
    {
        Vector2 target = ball.Body.position;
        Vector2 from = Middle;
        float nearest = float.PositiveInfinity;
        foreach (HealthController other in AbilityUtil.EnemiesInRadius(Middle, TeeRange, health))
        {
            Vector2 at = other.transform.position;
            float distance = Vector2.Distance(at, target);
            if (distance < nearest && other.TryGetComponent(out TeeEnemy _) && EnemyNav.IsClear(at, target, 0f))
            {
                nearest = distance;
                from = at;
            }
        }

        FrostStreak.Create(transform.parent, from, (target - from).normalized, laneLength, laneSprites, laneTime, true);
    }

    private void PushStone()
    {
        stones.RemoveAll(stone => stone == null);
        if (stones.Count >= maxStones)
        {
            stones[0].Crumble();
            stones.RemoveAt(0);
        }

        stones.Add(CurlingStone.Create(transform.parent, Middle + aim * CurlingStone.HeldAt, aim * (stoneSpeed * EnemyDifficulty.MoveSpeed),
                                       ball, stoneDamage, launchedDamage * course.EnemyHealthMultiplierFor(course.CurrentHole),
                                       stoneFrames, dustFrames));
    }

    private void SetState(SweeperState to, float duration)
    {
        state = to;
        timer = duration;
        heldStone.enabled = to == SweeperState.Pushing;
        heldStone.transform.position = Middle + aim * CurlingStone.HeldAt;
    }

    private void Face(float x)
    {
        if (Mathf.Abs(x) > 0.3f)
        {
            spriteRenderer.flipX = x < 0f;
        }
    }

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        if (state == SweeperState.Sweeping)
        {
            spriteRenderer.Loop(sweepFrames, animTime, 10f);
        }
        else if (state == SweeperState.Pushing || letGo > 0f)
        {
            spriteRenderer.sprite = pushFrames[state == SweeperState.Pushing ? 0 : 1];
        }
        else
        {
            spriteRenderer.Loop(moving ? walkFrames : idleFrames, animTime, moving ? 6f : 3f);
        }
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 6f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder, spriteRenderer.flipX);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.14f);
        gameObject.SetActive(false);
    }
}

/// <summary>
/// A curling stone. Sent by a Curling Sweeper, it hurts the ball once and stops there; at rest it's a solid prop.
/// A ball that hits it at <see cref="LaunchSpeed"/> or more, even on its way in, launches it: it bounces off walls
/// and flattens the enemies in its way.
/// </summary>
public class CurlingStone : MonoBehaviour
{
    public const float Radius = 0.36f;
    public const float LaunchSpeed = 6f;
    /// <summary>How far in front of the sweeper it starts.</summary>
    public const float HeldAt = 0.65f;
    private const float Brake = 4f;       // speed lost per second: 8 tiles from a push at 8
    private const float HurtSpeed = 2f;   // slower than this it just nudges up to the ball
    private const float WallBounce = 0.8f;
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[4];

    private readonly HashSet<HealthController> struck = new HashSet<HealthController>();
    private readonly List<HealthController> touching = new List<HealthController>();
    private Rigidbody2D body;
    private CircleCollider2D shape;
    private SpriteRenderer sr;
    private Sprite[] frames;
    private Sprite[] dust;
    private Ball ball;
    private float touchDistance;
    private float damage;
    private float enemyDamage;
    private Vector2 velocity;
    private float travelled;
    private bool launched;

    public static CurlingStone Create(Transform parent, Vector2 at, Vector2 velocity, Ball ball, float damage, float enemyDamage,
                                      Sprite[] frames, Sprite[] dust)
    {
        GameObject go = new GameObject("Curling Stone");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        ObstacleUtil.MakeSolid(go, true);

        CurlingStone stone = go.AddComponent<CurlingStone>();
        stone.sr = go.AddComponent<SpriteRenderer>();
        stone.sr.sprite = frames[0];
        ObstacleUtil.SortOnGround(stone.sr);
        stone.body = go.AddComponent<Rigidbody2D>();
        stone.body.bodyType = RigidbodyType2D.Kinematic;
        stone.body.interpolation = RigidbodyInterpolation2D.Interpolate;
        stone.shape = go.AddComponent<CircleCollider2D>();
        stone.shape.radius = Radius;
        stone.shape.enabled = false; // only solid at rest

        stone.ball = ball;
        stone.touchDistance = Radius + ball.GetComponent<Collider2D>().bounds.extents.x;
        stone.velocity = velocity;
        stone.damage = damage;
        stone.enemyDamage = enemyDamage;
        stone.frames = frames;
        stone.dust = dust;
        return stone;
    }

    private void FixedUpdate()
    {
        if (velocity == Vector2.zero)
        {
            if (!shape.enabled)
            {
                shape.enabled = !ball.IsAirborne && Vector2.Distance(ball.Body.position, body.position) > touchDistance;
            }

            return;
        }

        if (!Move())
        {
            return;
        }

        if (launched)
        {
            HitEnemies();
        }
        else
        {
            MeetBall();
        }
    }

    /// <summary>One step on, bouncing off anything solid. False if it fell into water or a crevasse.</summary>
    private bool Move()
    {
        Vector2 from = body.position;
        float step = velocity.magnitude * Time.fixedDeltaTime;
        Vector2 at = from + velocity * Time.fixedDeltaTime;
        int count = Physics2D.CircleCast(from, Radius, velocity, Geometry.WallFilter, Hits, step);
        for (int i = 0; i < count; i++)
        {
            if (Vector2.Dot(Hits[i].normal, velocity) < 0f)
            {
                at = Hits[i].centroid + Hits[i].normal * 0.01f;
                velocity = Vector2.Reflect(velocity, Hits[i].normal) * WallBounce;
                break;
            }
        }

        if (EnemyNav.CrossesPit(from, at, 0f))
        {
            Crumble();
            return false;
        }

        body.MovePosition(at);
        velocity = Vector2.MoveTowards(velocity, Vector2.zero, Brake * Time.fixedDeltaTime);
        travelled += step;
        sr.sprite = frames[(int)(travelled * 1.5f) % frames.Length];
        return true;
    }

    private void MeetBall()
    {
        Vector2 toBall = ball.Body.position - body.position;
        if (ball.IsOutOfReach || toBall.magnitude > touchDistance)
        {
            return;
        }

        float ballSpeed = ball.Body.velocity.magnitude;
        if (ballSpeed >= LaunchSpeed && Vector2.Dot(ball.Body.velocity, toBall) < 0f)
        {
            Launch(ballSpeed);
            return;
        }

        if (velocity.magnitude >= HurtSpeed && ball.GetComponent<HealthController>().TakeDamage(damage))
        {
            ball.Body.velocity += velocity.normalized * 2.5f;
            GameFeel.Shake(0.15f);
        }

        velocity = Vector2.zero;
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (coll.gameObject.CompareTag("Player") && coll.relativeVelocity.magnitude >= LaunchSpeed)
        {
            Launch(coll.relativeVelocity.magnitude);
        }
    }

    /// <summary>Straight away from the ball, like a struck pool ball.</summary>
    private void Launch(float impact)
    {
        velocity = (body.position - ball.Body.position).normalized * Mathf.Clamp(impact * 1.3f, 9f, 14f);
        launched = true;
        struck.Clear();
        shape.enabled = false;
        SpriteFx.Spawn(dust, body.position, 14f, "Player", -1);
        GameFeel.HitStop(0.04f);
        GameFeel.Shake(0.15f);
    }

    private void HitEnemies()
    {
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        touching.Clear();
        touching.AddRange(AbilityUtil.EnemiesInRadius(body.position, Radius));
        foreach (HealthController enemy in touching)
        {
            if (struck.Add(enemy))
            {
                float before = enemy.CurrentHealth;
                if (AbilityUtil.Damage(enemy, enemyDamage, dust))
                {
                    AbilityUtil.RecordDamage(null, enemy, before); // the ball's doing
                }
            }
        }
    }

    public void Crumble()
    {
        SpriteFx.Spawn(dust, transform.position, 14f, "Player", 3);
        Destroy(gameObject);
    }
}
