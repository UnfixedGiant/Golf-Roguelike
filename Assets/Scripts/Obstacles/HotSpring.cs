using UnityEngine;

/// <summary>
/// A steaming pool (Glacier): a ball resting in it loses its frost and heals, up to <see cref="HealPerHole"/> HP a hole
/// between all its springs. They stop steaming once that's used up.
/// </summary>
public class HotSpring : MonoBehaviour
{
    public const float HealPerSecond = 3f;
    public const float HealPerHole = 30f;
    private const float Tick = 0.5f;

    private static float healLeft;
    private static float soakedAt = float.NegativeInfinity;

    /// <summary>A spring is healing the ball right now (no Magpie comes for it).</summary>
    public static bool IsSoaking => Time.time - soakedAt < Tick * 2f;

    private Ball ball;
    private HealthController health;
    private GameObject steam;
    private Rect pool;
    private float nextTick;

    /// <summary>A new hole: its springs are full again.</summary>
    public static void Refill() => healLeft = HealPerHole;

    public static HotSpring Create(Transform parent, RectInt area, Ball ball, Sprite sprite, Sprite[] steamFrames)
    {
        GameObject go = new GameObject("Hot Spring");
        go.transform.SetParent(parent, false);
        go.transform.position = area.center;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, -5);

        // The water slows the ball, so it's easy to stop in.
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = area.size;
        go.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Ground, 2.5f, 1f, Vector2.zero);

        HotSpring spring = go.AddComponent<HotSpring>();
        spring.ball = ball;
        spring.health = ball.GetComponent<HealthController>();
        spring.pool = new Rect(area.min, area.size);

        spring.steam = new GameObject("Steam");
        spring.steam.transform.SetParent(go.transform, false);
        spring.steam.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        SpriteRenderer puff = spring.steam.AddComponent<SpriteRenderer>();
        puff.sortingLayerName = "Player";
        puff.sortingOrder = 2;
        spring.steam.AddComponent<SpriteLoop>().Setup(steamFrames, 5f);
        return spring;
    }

    private void FixedUpdate()
    {
        steam.SetActive(healLeft > 0f);
        if (healLeft <= 0f || !ball.IsStopped || ball.IsOutOfReach || !pool.Contains(ball.Body.position))
        {
            return;
        }

        BallFrost.Clear(ball);
        if (Time.time < nextTick || health.CurrentHealth >= health.MaximumHealth)
        {
            return;
        }

        nextTick = Time.time + Tick;
        soakedAt = Time.time;
        healLeft -= health.AddHealth(Mathf.Min(HealPerSecond * Tick, healLeft));
    }
}
