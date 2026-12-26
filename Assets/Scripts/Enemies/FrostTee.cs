using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What makes a tee a Frost Tee (Glacier): each dash lays a streak of ice down its line, which the ball slides
/// far on, and its hits frost the ball. Everything else is TeeEnemy's.
/// </summary>
[RequireComponent(typeof(TeeEnemy))]
public class FrostTee : MonoBehaviour
{
    [SerializeField] private float frost = 15f;
    [Header("Streak")]
    [Tooltip("Its rounded left end, and a middle tile.")]
    [SerializeField] private Sprite[] streakSprites;
    [Tooltip("Tiles. It runs on past the end of the dash, but stops at walls.")]
    [SerializeField] private int streakLength = 4;
    [SerializeField] private float streakTime = 4f;

    private void Awake()
    {
        Ball ball = FindAnyObjectByType<Ball>();
        GetComponentInChildren<EnemyDamage>().Dealt += () => BallFrost.Add(ball, frost);
        GetComponent<TeeEnemy>().Dashed += (from, direction) =>
            FrostStreak.Create(transform.parent, from, direction, streakLength, streakSprites, streakTime);
    }
}

/// <summary>A strip of ice on the ground for a few seconds, from a Frost Tee's dash or a Curling Sweeper's broom: for the ball, the same as the course's own ice.</summary>
public class FrostStreak : MonoBehaviour
{
    private const float Width = 0.6f;
    private const float FadeTime = 1f;
    private const float TileTime = 0.04f; // it shoots out tile by tile
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[1];
    private static readonly List<Collider2D> Lanes = new List<Collider2D>();

    private SpriteRenderer[] tiles;
    private float age;
    private float lifetime;

    /// <summary>Is this on a Curling Sweeper's lane?</summary>
    public static bool IsLane(Vector2 point) => Lanes.Exists(lane => lane.OverlapPoint(point));

    /// <summary><paramref name="lane"/>: it carries dashing tees on as well.</summary>
    public static void Create(Transform parent, Vector2 from, Vector2 direction, int length, Sprite[] sprites, float seconds, bool lane = false)
    {
        if (Physics2D.Raycast(from, direction, Geometry.WallFilter, Hits, length) > 0)
        {
            length = Mathf.FloorToInt(Hits[0].distance);
        }

        while (length > 0 && EnemyNav.CrossesPit(from, from + direction * length, Width * 0.5f))
        {
            length--; // up to the edge of open water or a crevasse
        }

        if (length < 2)
        {
            return; // no room for both ends
        }

        GameObject go = new GameObject("Frost Streak");
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(from, Quaternion.FromToRotation(Vector3.right, direction));
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.offset = new Vector2(length * 0.5f, 0f);
        box.size = new Vector2(length, Width);
        go.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Ice, CourseGenerator.IceDrag, 1f, Vector2.zero);

        if (lane)
        {
            Lanes.Add(box);
        }

        FrostStreak streak = go.AddComponent<FrostStreak>();
        streak.lifetime = seconds;
        streak.tiles = new SpriteRenderer[length];
        for (int i = 0; i < length; i++)
        {
            SpriteRenderer tile = SpriteAnim.NewSprite("Ice", go.transform, "Ground", 3);
            tile.transform.localPosition = new Vector3(i + 0.5f, 0f, 0f);
            tile.sprite = sprites[i == 0 || i == length - 1 ? 0 : 1];
            tile.flipX = i == length - 1;
            tile.enabled = false;
            streak.tiles[i] = tile;
        }
    }

    private void OnDestroy() => Lanes.RemoveAll(lane => lane == null || lane.gameObject == gameObject);

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= lifetime)
        {
            Destroy(gameObject);
            return;
        }

        for (int i = 0; i < tiles.Length; i++)
        {
            tiles[i].enabled = age >= i * TileTime;
            tiles[i].color = new Color(1f, 1f, 1f, Mathf.Clamp01((lifetime - age) / FadeTime));
        }
    }
}
