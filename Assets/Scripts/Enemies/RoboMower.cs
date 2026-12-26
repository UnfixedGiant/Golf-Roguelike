using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Robo-Mower (holes 10+): drives laps of its room, corner to corner round whatever is in the way
/// (<see cref="RoomController.MowPath"/>), and turns back if something blocks it. Its front blades (a
/// child ContactHazard) hurt the ball and shove it aside at any speed, and the ball can't hurt it from
/// there (<see cref="FrontGuard"/>). Freezing it stops both. The grass behind it stays short for a
/// while, so the ball rolls further there. Hit it from the side or back.
/// </summary>
[RequireComponent(typeof(HealthController), typeof(Rigidbody2D), typeof(FrontGuard))]
public class RoboMower : MonoBehaviour
{
    [Header("Frames (from above, facing right)")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Sprite[] driveFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private Sprite grassSprite;

    [Header("Driving")]
    [SerializeField] private float driveSpeed = 3f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float turnSpeed = 540f;
    [SerializeField] private Collider2D blades;

    [Header("Short grass")]
    [SerializeField] private float grassTime = 6f;
    [Tooltip("Multiplies the ball's rolling drag on it.")]
    [SerializeField] private float grassDrag = 0.6f;

    [Header("Experience")]
    [SerializeField] private float experienceReward = 35f;
    public float ExperienceReward => experienceReward;

    private const float ArriveDistance = 0.15f;
    private const float BlockedTime = 0.4f;

    private Rigidbody2D rb;
    private HealthController health;
    private FrontGuard guard;
    private ExperienceController experience;
    private List<Vector2> path = new List<Vector2>();
    private int next;            // index in path
    private int corner;
    private int lapDirection;    // +1 or -1 round the corners
    private Vector2 lastPosition;
    private float blockedFor;
    private Vector2Int cell;
    private float animTime;

    /// <summary>The room it mows (set as it spawns).</summary>
    public RoomController Room { get; set; }

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<HealthController>();
        guard = GetComponent<FrontGuard>();
        experience = FindAnyObjectByType<ExperienceController>();
        health.OnDeath.AddListener(HandleDeath);

        // A fast ball can bounce off before the blades' trigger sees it.
        Ball ball = FindAnyObjectByType<Ball>();
        if (ball != null)
        {
            guard.Blocked += () => blades.GetComponent<ContactHazard>().Hit(ball.GetComponent<Collider2D>());
        }

        // Rooms spawn enemies turned to face the ball (that's how tees aim).
        transform.rotation = Quaternion.identity;
        corner = Random.Range(0, 4);
        lapDirection = Random.value < 0.5f ? 1 : -1;
        lastPosition = transform.position;
        cell = Vector2Int.FloorToInt(lastPosition);
    }

    private void FixedUpdate()
    {
        rb.velocity = Vector2.zero;
        float speed = EnemyStatus.SpeedOf(this);
        bool running = speed > 0f && !health.IsDead && Room != null;
        blades.enabled = running && guard.CameFromFront; // not a ball that went right through from behind
        guard.enabled = running;
        if (!running)
        {
            return;
        }

        Mow();

        float pace = driveSpeed * EnemyDifficulty.MoveSpeed * speed;
        float step = pace * Time.fixedDeltaTime;
        blockedFor = Vector2.Distance(rb.position, lastPosition) < step * 0.25f ? blockedFor + Time.fixedDeltaTime : 0f;
        lastPosition = rb.position;
        if (blockedFor > BlockedTime)
        {
            blockedFor = 0f;
            lapDirection = -lapDirection;
            HeadForNextCorner();
        }

        while (next < path.Count && Vector2.Distance(rb.position, path[next]) < ArriveDistance)
        {
            next++;
        }

        if (next >= path.Count)
        {
            HeadForNextCorner();
        }

        Vector2 way = path[next] - rb.position;
        if (way.magnitude < 0.01f)
        {
            return;
        }

        rb.velocity = Vector2.ClampMagnitude(way / Time.fixedDeltaTime, pace);
        float heading = Vector2.SignedAngle(Vector2.right, way);
        rb.rotation = Mathf.MoveTowardsAngle(rb.rotation, heading, turnSpeed * speed * Time.fixedDeltaTime);
        guard.Facing = Quaternion.Euler(0f, 0f, rb.rotation) * Vector2.right;
    }

    private void HeadForNextCorner()
    {
        corner = (corner + lapDirection + 4) % 4;
        path = Room.MowPath(rb.position, corner);
        next = 0;
    }

    /// <summary>Cuts each tile as it leaves it.</summary>
    private void Mow()
    {
        Vector2Int now = Vector2Int.FloorToInt(rb.position);
        if (now == cell)
        {
            return;
        }

        if (Room.IsTurf(cell))
        {
            GroundPatch.Create(transform.parent, LevelLayout.CellCenter(cell), grassSprite, SurfaceZone.SurfaceKind.Ground, grassDrag, grassTime);
        }

        cell = now;
    }

    private void Update()
    {
        animTime += Time.deltaTime * EnemyStatus.SpeedOf(this);
        spriteRenderer.sprite = driveFrames[(int)(animTime * 14f) % driveFrames.Length];
    }

    private void HandleDeath()
    {
        SpriteFx.Spawn(deathFrames, transform.position, 8f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder);
        if (experience != null)
        {
            experience.AddExperience(experienceReward);
        }

        GameFeel.Shake(0.15f);
        gameObject.SetActive(false);
    }
}
