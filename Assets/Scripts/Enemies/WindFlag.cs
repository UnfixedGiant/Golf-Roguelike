using UnityEngine;

/// <summary>
/// Wind flag: puffs itself up (sucking air in from the cone it is about to blow down, so the
/// telegraph shows where), then blows a gust at the ball. A ball inside the cone with nothing
/// solid in between gets a kick and keeps being pushed away while the gust lasts, and the first
/// touch of each gust hurts. Gusts stop at walls, gates and solid props.
/// </summary>
public class WindFlag : PlantedEnemy
{
    [Header("Gust")]
    [SerializeField] private float range = 5f;
    [Tooltip("Half the cone's opening angle, in degrees.")]
    [SerializeField] private float halfAngle = 25f;
    [SerializeField] private float gustDuration = 0.75f;
    [Tooltip("Speed added at once when the gust first catches the ball.")]
    [SerializeField] private float kick = 4f;
    [Tooltip("Push while the ball stays in the gust (units/s²), at point-blank range.")]
    [SerializeField] private float pushAcceleration = 16f;
    [Tooltip("Push and kick at the far end of the cone, as a fraction of point-blank.")]
    [SerializeField, Range(0f, 1f)] private float farStrength = 0.45f;
    [SerializeField] private float damage = 6f;
    [SerializeField] private float hitShake = 0.2f;

    [Header("Streaks")]
    [SerializeField] private Sprite[] streakFrames;
    [SerializeField] private float streakSpeed = 10f;
    [SerializeField] private float streakInterval = 0.03f;
    [SerializeField] private float inhaleInterval = 0.07f;

    private Vector2 gustDirection = Vector2.right;
    private float gustTimer;
    private float streakTimer;
    private bool caughtBall;

    protected override void BeginWindup()
    {
        streakTimer = 0f;
    }

    protected override void UpdateWindup(float dt)
    {
        // Track the ball while puffing up; the cone is fixed when the gust starts.
        gustDirection = AimAtBall();

        streakTimer -= dt;
        if (streakTimer > 0f)
        {
            return;
        }

        streakTimer = inhaleInterval;
        Vector2 dir = RandomInCone();
        float distance = Mathf.Min(Random.Range(1.8f, 3f), WallDistance(Muzzle, dir, range));
        float life = 0.22f;
        DriftFx.Spawn(streakFrames, Muzzle + dir * distance, -dir * (distance / life), life, "Ability", 3, 0.8f);
    }

    protected override void BeginAttack()
    {
        FaceTowards(BallPosition - (Vector2)transform.position);
        gustDirection = AimAtBall();
        gustTimer = gustDuration;
        streakTimer = 0f;
        caughtBall = false;
        GameFeel.Shake(0.08f);
    }

    protected override bool UpdateAttack(float dt)
    {
        gustTimer -= dt;
        streakTimer -= dt;
        while (streakTimer <= 0f)
        {
            streakTimer += streakInterval;
            Vector2 dir = RandomInCone();
            Vector2 start = Muzzle + dir * Random.Range(0.1f, 0.6f);
            float reach = WallDistance(start, dir, range);
            DriftFx.Spawn(streakFrames, start, dir * streakSpeed, Mathf.Max(0.05f, reach / streakSpeed), "Ability", 3);
        }

        return gustTimer > 0f;
    }

    private void FixedUpdate()
    {
        if (State != FlagState.Attack || Ball == null || Ball.IsOutOfReach || Health.IsDead)
        {
            return;
        }

        float speed = EnemyStatus.SpeedOf(this);
        if (speed <= 0f)
        {
            return;
        }

        Vector2 muzzle = Muzzle;
        Vector2 toBall = BallPosition - muzzle;
        float distance = toBall.magnitude;
        if (distance > range + BallRadius || distance < 0.001f)
        {
            return;
        }

        // Inside the cone (a little wider near the muzzle, where the ball itself is wide).
        float slack = Mathf.Atan2(BallRadius, distance) * Mathf.Rad2Deg;
        if (Vector2.Angle(gustDirection, toBall) > halfAngle + slack || !HasLineOfSight(muzzle, BallPosition))
        {
            return;
        }

        Vector2 away = toBall / distance;
        float strength = Mathf.Lerp(1f, farStrength, Mathf.Clamp01(distance / range)) * speed;
        Rigidbody2D body = Ball.Body;

        if (!caughtBall)
        {
            caughtBall = true;
            body.velocity += away * kick * strength;
            HealthController ballHealth = Ball.GetComponent<HealthController>();
            if (ballHealth != null && ballHealth.TakeDamage(damage))
            {
                EliteEnemy.Leech(this, damage);
                GameFeel.HitStop(0.03f);
            }

            GameFeel.Shake(hitShake);
        }

        body.AddForce(away * pushAcceleration * strength * body.mass);
    }

    private Vector2 AimAtBall()
    {
        Vector2 toBall = BallPosition - Muzzle;
        return toBall.sqrMagnitude > 0.0001f ? toBall.normalized : new Vector2(Facing, 0f);
    }

    private Vector2 RandomInCone()
    {
        float a = Random.Range(-halfAngle, halfAngle) * Mathf.Deg2Rad;
        float c = Mathf.Cos(a);
        float s = Mathf.Sin(a);
        return new Vector2(gustDirection.x * c - gustDirection.y * s, gustDirection.x * s + gustDirection.y * c);
    }
}
