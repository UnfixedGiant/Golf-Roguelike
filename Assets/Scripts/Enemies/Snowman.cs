using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Snowman (Glacier): planted. Lobs snowballs at where the ball will stop, over any cover, each with a ring
/// where it will land. A hit hurts and frosts the ball, and splats leave a few drifts. Beaten, its head
/// rolls off away from the ball and flattens the enemies in its way.
/// </summary>
public class Snowman : PlantedEnemy
{
    [Header("Snowballs")]
    [SerializeField] private Sprite[] snowballFrames;
    [SerializeField] private Sprite[] dustFrames;
    [SerializeField] private float throwGap = 0.45f;
    [Tooltip("Seconds in the air: the time to get off the ring (scaled by the hole's telegraphs).")]
    [SerializeField] private float flightTime = 1f;
    [SerializeField] private float damage = 8f;
    [SerializeField] private float frost = 35f;
    [SerializeField] private float splatRadius = 0.75f;
    [Tooltip("Most drifts one snowman leaves at a time.")]
    [SerializeField] private int maxDrifts = 3;

    [Header("Head")]
    [Tooltip("Damage to enemies in its way, before the hole's enemy HP multiplier.")]
    [SerializeField] private float headDamage = 30f;
    [SerializeField] private float headRange = 8f;
    [SerializeField] private float headSpeed = 7f;

    private readonly List<Vector2Int> drifts = new List<Vector2Int>();
    private CourseGenerator course;
    private Vector2Int home;
    private int thrown;
    private float throwTimer;

    /// <summary>One snowball early on, two from the holes with ambushes (4), three from those with double dashes (10).</summary>
    private static int Volley => 1 + (EnemyDifficulty.Ambushes ? 1 : 0) + (EnemyDifficulty.TeeDashes > 1 ? 1 : 0);

    protected override void Awake()
    {
        base.Awake();
        course = FindObjectOfType<CourseGenerator>();
        Health.OnDeath.AddListener(RollHead);
    }

    protected override void BeginAttack()
    {
        home = Vector2Int.FloorToInt(transform.position);
        thrown = 0;
        throwTimer = 0f;
    }

    protected override bool UpdateAttack(float dt)
    {
        throwTimer -= dt;
        if (thrown < Volley && throwTimer <= 0f)
        {
            Throw();
            thrown++;
            throwTimer = throwGap;
        }

        // Hold the follow-through a moment after the last one.
        return thrown < Volley || throwTimer > throwGap - 0.25f;
    }

    private void Throw()
    {
        // Where the ball will stop, short of the first wall (the prediction ignores walls).
        Vector2 target = BallPosition;
        Vector2 roll = Ball.PredictRestPosition() - target;
        float distance = roll.magnitude;
        if (distance > 0.01f)
        {
            target += roll / distance * WallDistance(target, roll / distance, distance);
        }

        FaceTowards(target - (Vector2)transform.position);
        LobbedSnowball.Throw(transform.parent, Muzzle, target, flightTime * EnemyDifficulty.TelegraphFor(this),
                             splatRadius, snowballFrames, Splat);
    }

    /// <summary>A snowball came down. The snowman may be gone by now, so this doesn't touch its transform.</summary>
    private void Splat(Vector2 at)
    {
        SpriteFx.Spawn(dustFrames, at, 14f, "Player", 3);
        if (Ball != null && !Ball.IsOutOfReach && Vector2.Distance(Ball.Body.position, at) <= splatRadius)
        {
            // The rest of a volley still frosts a ball that's invincible from the first hit; a blocked hit doesn't.
            HealthController health = Ball.GetComponent<HealthController>();
            if (health.IsInvincible || health.TakeDamage(damage))
            {
                BallFrost.Add(Ball, frost);
            }
        }

        drifts.RemoveAll(c => !course.Obstacles.Sand.Contains(c)); // melted
        Vector2Int cell = Vector2Int.FloorToInt(at);
        if (drifts.Count < maxDrifts && course.TryAddDrift(cell, home))
        {
            drifts.Add(cell);
        }
    }

    private void RollHead()
    {
        Vector2 from = GetComponent<Collider2D>().offset + (Vector2)transform.position;
        Vector2 way = from - BallPosition;
        way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector2.right;
        float distance = Mathf.Max(0.5f, WallDistance(from, way, headRange) - 0.4f);
        Snowball.Create(transform.parent, from, from + way * distance, headSpeed, snowballFrames, dustFrames,
                        headDamage * course.EnemyHealthMultiplierFor(course.CurrentHole), hurtsBall: false);
    }
}

/// <summary>A snowball in the air, over a ring where it will land.</summary>
public class LobbedSnowball : MonoBehaviour
{
    private const float Height = 2f;
    private const float Size = 0.5f; // the sprite is a tile across

    private Vector2 from;
    private Vector2 to;
    private float flight;
    private float age;
    private SpriteRenderer ring;
    private Sprite[] ringFrames;
    private Transform look;
    private System.Action<Vector2> landed;

    public static void Throw(Transform parent, Vector2 from, Vector2 to, float flight, float radius, Sprite[] frames,
                             System.Action<Vector2> landed)
    {
        GameObject go = new GameObject("Lobbed Snowball");
        go.transform.SetParent(parent, false);
        go.transform.position = to;
        LobbedSnowball lob = go.AddComponent<LobbedSnowball>();
        lob.from = from;
        lob.to = to;
        lob.flight = flight;
        lob.landed = landed;

        lob.ringFrames = HudArt.Default.Frames("WarnRing");
        lob.ring = go.AddComponent<SpriteRenderer>();
        lob.ring.sprite = lob.ringFrames[0];
        ObstacleUtil.SortOnGround(lob.ring, -4);
        go.transform.localScale = Vector3.one * (radius * 2f / lob.ringFrames[0].bounds.size.x);

        SpriteRenderer ball = new GameObject("Look").AddComponent<SpriteRenderer>();
        ball.sortingLayerName = "Player";
        ball.sortingOrder = 11;
        ball.gameObject.AddComponent<SpriteLoop>().Setup(frames, 9f);
        lob.look = ball.transform;
        lob.look.SetParent(parent, false); // not under the ring, whose scale is its own
        lob.look.localScale = Vector3.one * Size;
        lob.look.position = from;
    }

    private void Update()
    {
        age += Time.deltaTime;
        float t = age / flight;
        if (t >= 1f)
        {
            Destroy(gameObject);
            landed(to);
            return;
        }

        ring.sprite = ringFrames[Mathf.FloorToInt(age * 8f) % ringFrames.Length];
        look.position = Vector2.Lerp(from, to, t) + Vector2.up * (Height * Mathf.Sin(Mathf.PI * t));
    }

    private void OnDestroy()
    {
        if (look != null)
        {
            Destroy(look.gameObject);
        }
    }
}
