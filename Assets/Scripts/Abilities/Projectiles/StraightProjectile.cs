using UnityEngine;

/// <summary>
/// Flies in a straight line. With Bounces left it ricochets off walls (shurikens); otherwise a
/// wall stops it (blood spikes).
/// </summary>
public class StraightProjectile : BlessingProjectile
{
    public int Bounces;

    public StraightProjectile Launch(Vector2 launchVelocity)
    {
        velocity = launchVelocity;
        return this;
    }

    protected override void Move(float dt)
    {
        Vector2 position = transform.position;
        Vector2 delta = velocity * dt;

        if (AbilityUtil.WallCast(position, delta, out RaycastHit2D wall))
        {
            if (Bounces <= 0)
            {
                transform.position = wall.point;
                Despawn();
                return;
            }

            Bounces--;
            velocity = Vector2.Reflect(velocity, wall.normal);
            transform.position = wall.point + wall.normal * 0.05f;
            return;
        }

        transform.position = position + delta;
    }
}
