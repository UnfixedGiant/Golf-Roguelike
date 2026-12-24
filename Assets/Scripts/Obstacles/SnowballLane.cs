using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A chute that sends a snowball down its lane every <see cref="Interval"/> seconds (Glacier), with a puff
/// just before. The ball grows as it rolls, knocks the golf ball aside, flattens enemies and bursts at the end.
/// </summary>
public class SnowballLane : MonoBehaviour
{
    public const float Interval = 5f;
    public const float BallDamage = 10f;
    private const float Warning = 0.7f;
    private const float Speed = 3.5f;

    private Vector2 from;
    private Vector2 to;
    private Sprite[] frames;
    private Sprite[] dust;
    private float enemyDamage;
    private float nextAt;
    private bool warned;

    public static SnowballLane Create(Transform parent, Vector2 from, Vector2 to, Sprite chute, Sprite[] frames, Sprite[] dust,
                                      float enemyDamage, float firstIn)
    {
        GameObject go = new GameObject("Snowball Lane");
        go.transform.SetParent(parent, false);
        go.transform.position = from;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = chute;
        ObstacleUtil.SortOnGround(sr, -5);

        SnowballLane lane = go.AddComponent<SnowballLane>();
        lane.from = from;
        lane.to = to;
        lane.frames = frames;
        lane.dust = dust;
        lane.enemyDamage = enemyDamage;
        lane.nextAt = Time.time + firstIn;
        return lane;
    }

    private void FixedUpdate()
    {
        if (!warned && Time.time >= nextAt - Warning)
        {
            warned = true;
            SpriteFx.Spawn(dust, from, 8f, "Player", 3);
        }

        if (Time.time >= nextAt)
        {
            nextAt = Time.time + Interval;
            warned = false;
            Snowball.Create(transform.parent, from, to, Speed, frames, dust, enemyDamage);
        }
    }
}

/// <summary>One snowball on its way down a SnowballLane, or a beaten Snowman's head.</summary>
public class Snowball : MonoBehaviour
{
    private const float StartRadius = 0.28f;
    private const float EndRadius = 0.48f;

    private Rigidbody2D body;
    private CircleCollider2D shape;
    private Transform look;
    private Vector2 from;
    private Vector2 to;
    private float speed;
    private Sprite[] dust;
    private float enemyDamage;
    private readonly HashSet<HealthController> struck = new HashSet<HealthController>();
    private readonly List<HealthController> touching = new List<HealthController>();

    public static Snowball Create(Transform parent, Vector2 from, Vector2 to, float speed, Sprite[] frames, Sprite[] dust, float enemyDamage,
                                  bool hurtsBall = true)
    {
        GameObject go = new GameObject("Snowball");
        go.transform.SetParent(parent, false);
        go.transform.position = from;
        Vector2 way = to - from;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg); // ContactHazard knocks to the side of this

        Snowball ball = go.AddComponent<Snowball>();
        ball.body = go.AddComponent<Rigidbody2D>();
        ball.body.bodyType = RigidbodyType2D.Kinematic;
        ball.body.interpolation = RigidbodyInterpolation2D.Interpolate;
        ball.shape = go.AddComponent<CircleCollider2D>();
        ball.shape.isTrigger = true;
        if (hurtsBall)
        {
            go.AddComponent<ContactHazard>().Setup(SnowballLane.BallDamage, 7f);
        }

        ball.look = new GameObject("Look").transform;
        ball.look.SetParent(go.transform, false);
        ball.look.rotation = Quaternion.identity; // lit from above, whichever way it rolls
        SpriteRenderer sr = ball.look.gameObject.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Enemy";
        sr.sortingOrder = 2;
        ball.look.gameObject.AddComponent<SpriteLoop>().Setup(frames, 9f);

        ball.from = from;
        ball.to = to;
        ball.speed = speed;
        ball.dust = dust;
        ball.enemyDamage = enemyDamage;
        ball.Grow(0f);
        return ball;
    }

    private void Grow(float along)
    {
        shape.radius = Mathf.Lerp(StartRadius, EndRadius, along);
        look.localScale = Vector3.one * (shape.radius * 2f); // the sprite is a tile across
    }

    private void FixedUpdate()
    {
        Vector2 next = Vector2.MoveTowards(body.position, to, speed * Time.fixedDeltaTime);
        body.MovePosition(next);
        Grow(Vector2.Distance(from, next) / Mathf.Max(0.01f, Vector2.Distance(from, to)));

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        touching.Clear();
        touching.AddRange(AbilityUtil.EnemiesInRadius(next, shape.radius));
        foreach (HealthController enemy in touching)
        {
            if (struck.Add(enemy))
            {
                AbilityUtil.Damage(enemy, enemyDamage, dust);
            }
        }

        if ((next - to).sqrMagnitude < 0.0001f)
        {
            SpriteFx.Spawn(dust, to, 14f, "Player", 3);
            Destroy(gameObject);
        }
    }
}
