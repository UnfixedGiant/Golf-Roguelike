using UnityEngine;

/// <summary>
/// Afterimage: a ghost of the ball that starts at a wall hit and copies the ball's path, mirrored across
/// the way out of the wall, hitting for a share of what the ball would at that speed. Walls end it.
/// </summary>
public class GhostBall : BlessingProjectile
{
    private const float MinSpeed = 1.5f; // PlayerDamage's own minimum
    private static readonly Color Tint = new Color(0.6f, 0.8f, 1f, 0.6f);

    private Ball ball;
    private PlayerDamage hits;
    private SpriteRenderer look;
    private SpriteRenderer ballLook;
    private Vector2 normal;
    private Vector2 lastBall;
    private float damageShare;

    public void Follow(Ball original, Vector2 wallNormal, float share)
    {
        ball = original;
        hits = original.GetComponentInChildren<PlayerDamage>();
        look = GetComponent<SpriteRenderer>();
        ballLook = original.GetComponent<BallVisuals>().Renderer;
        look.color = Tint;
        transform.localScale = ballLook.transform.lossyScale;
        normal = wallNormal;
        lastBall = original.Body.position;
        damageShare = share;
        Spin = 360f;
    }

    protected override void Move(float dt)
    {
        Vector2 step = ball.Body.position - lastBall;
        lastBall = ball.Body.position;
        if (ball.IsFrozen || step.magnitude > 1f) // sunk, or moved off somewhere else
        {
            Despawn();
            return;
        }

        // Mirrored: as far out of the wall as the ball, but the other way along it.
        Vector2 position = transform.position;
        step = normal * (2f * Vector2.Dot(step, normal)) - step;
        if (AbilityUtil.WallCast(position, step, out _))
        {
            Despawn();
            return;
        }

        transform.position = position + step;
        look.sprite = ballLook.sprite;
        float speed = step.magnitude / dt;
        Damage = speed >= MinSpeed ? hits.DamageAtSpeed(speed) * damageShare : 0f;
    }
}
