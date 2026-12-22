using UnityEngine;

/// <summary>
/// War Glaive: flies straight until it sticks in a wall, and spins there cutting whatever comes near.
/// <see cref="Recall"/> flies it back to the ball through everything between.
/// </summary>
public class GlaiveProjectile : BlessingProjectile
{
    private const float CatchDistance = 0.35f;

    private Transform thrower;
    private float speed;
    private bool stuck;
    private bool returning;
    private int hole;

    public void Throw(Transform owner, Vector2 dir, float throwSpeed)
    {
        thrower = owner;
        speed = throwSpeed;
        velocity = dir.normalized * throwSpeed;
        hole = RunState.CurrentHole;
    }

    public void Recall() => returning = true;

    protected override void Move(float dt)
    {
        if (thrower == null || RunState.CurrentHole != hole)
        {
            Despawn();
            return;
        }

        Vector2 position = transform.position;
        if (returning)
        {
            Vector2 way = (Vector2)thrower.position - position;
            if (way.magnitude < CatchDistance)
            {
                Despawn();
                return;
            }

            velocity = way.normalized * speed;
            transform.position = Vector2.MoveTowards(position, thrower.position, speed * dt);
            return;
        }

        if (stuck)
        {
            return;
        }

        Vector2 delta = velocity * dt;
        stuck = AbilityUtil.WallCast(position, delta, out RaycastHit2D wall);
        transform.position = stuck ? wall.point : position + delta;
    }
}
