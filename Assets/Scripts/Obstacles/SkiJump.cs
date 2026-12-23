using UnityEngine;

/// <summary>
/// A ramp (Glacier): a ball that comes onto it at <see cref="MinSpeed"/> or more, the right way, flies
/// ObstaclePlanner.JumpTiles past its lip, over anything low, water and enemies. It lands with a small
/// hit on the enemies below. Slower, or from another side, it just rolls over.
/// </summary>
public class SkiJump : MonoBehaviour
{
    public const float MinSpeed = 6f;
    /// <summary>The landing hits like a ball rolling this fast.</summary>
    private const float LandingSpeed = 6f;

    private Ball ball;
    private Rect ramp;
    private Vector2 direction;
    private bool armed; // it came on fast enough

    public static SkiJump Create(Transform parent, RectInt area, Vector2Int direction, Ball ball, Sprite sprite)
    {
        GameObject go = new GameObject("Ski Jump");
        go.transform.SetParent(parent, false);
        go.transform.position = area.center;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f); // art points up
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        ObstacleUtil.SortOnGround(sr, -5);

        SkiJump jump = go.AddComponent<SkiJump>();
        jump.ball = ball;
        jump.ramp = new Rect(area.min, area.size);
        jump.direction = direction;
        return jump;
    }

    private void FixedUpdate()
    {
        Vector2 at = ball.Body.position;
        float speed = Vector2.Dot(ball.Body.velocity, direction);
        if (ball.IsOutOfReach || !ramp.Contains(at) || speed < MinSpeed * 0.5f)
        {
            armed = false;
            return;
        }

        // It slows a little on the way up, so what counts is the speed it came on at.
        armed |= speed >= MinSpeed;
        float toLip = Vector2.Dot(ramp.center - at, direction) + ramp.width * 0.5f;
        if (armed && toLip <= 0.5f)
        {
            armed = false;
            ball.Jump(ObstaclePlanner.JumpTiles + toLip, LandingSpeed);
            GameFeel.Shake(0.1f);
        }
    }
}
