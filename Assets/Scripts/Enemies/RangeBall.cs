using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A range ball fired by the BallMachine (and the Gopher Queen's dirt clods). Flies straight, bounces
/// off walls and solid props a set number of times, and hurts the player's ball on touch (then it's
/// spent), unless one of its blessings turns the shot back (ShotShields). Pooled.
/// </summary>
public class RangeBall : MonoBehaviour
{
    private const float Radius = 0.12f;

    private static readonly Stack<RangeBall> Pool = new Stack<RangeBall>();
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[1];
    private static Ball ball;
    private static float ballRadius;

    private SpriteRenderer sr;
    private Sprite[] frames;
    private Vector2 velocity;
    private float damage;
    private float life;
    private float age;
    private int bouncesLeft;
    private Component shooter;

    public static void Fire(Sprite[] frames, Vector2 position, Vector2 velocity, float damage, float life, int bounces,
                            Component shooter = null)
    {
        if (frames == null || frames.Length == 0)
        {
            return;
        }

        if (ball == null)
        {
            ball = FindAnyObjectByType<Ball>();
            Collider2D c = ball != null ? ball.GetComponent<Collider2D>() : null;
            ballRadius = c != null ? c.bounds.extents.x : 0.2f;
        }

        RangeBall shot = null;
        while (Pool.Count > 0 && shot == null)
        {
            shot = Pool.Pop(); // destroyed with a scene reload: skip
        }

        if (shot == null)
        {
            GameObject go = new GameObject("Range Ball");
            shot = go.AddComponent<RangeBall>();
            shot.sr = go.AddComponent<SpriteRenderer>();
            shot.sr.sortingLayerName = "Ability";
            shot.sr.sortingOrder = 2;
            // Drawn at the player's ball scale, so a range ball never looks bigger than the real one.
            go.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        }

        shot.frames = frames;
        shot.velocity = velocity;
        shot.damage = damage;
        shot.life = life;
        shot.age = 0f;
        shot.bouncesLeft = bounces;
        shot.shooter = shooter;
        shot.sr.sprite = frames[0];
        shot.sr.color = Color.white;
        shot.transform.position = position;
        shot.gameObject.SetActive(true);
    }

    /// <summary>Every shot of <paramref name="shooter"/>'s still in the air is gone (a beaten boss's).</summary>
    public static void DropFrom(Component shooter)
    {
        foreach (RangeBall shot in FindObjectsByType<RangeBall>(FindObjectsSortMode.None))
        {
            if (shot.shooter == shooter)
            {
                shot.Despawn();
            }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        if (age >= life)
        {
            Despawn();
            return;
        }

        sr.Loop(frames, age, 12f);

        Vector2 position = transform.position;
        Vector2 step = velocity * dt;
        float distance = step.magnitude;
        if (distance > 0f && Physics2D.CircleCast(position, Radius, step / distance, Geometry.WallFilter, Hits, distance) > 0)
        {
            if (bouncesLeft <= 0)
            {
                Despawn();
                return;
            }

            bouncesLeft--;
            position = Hits[0].centroid + Hits[0].normal * 0.01f;
            velocity = Vector2.Reflect(velocity, Hits[0].normal);
        }
        else
        {
            position += step;
        }

        transform.position = position;
        if (ShotShields.Catch(position, velocity, shooter, frames))
        {
            Despawn();
            return;
        }

        TouchBall(position);
    }

    private void TouchBall(Vector2 position)
    {
        if (ball == null || ball.IsOutOfReach || !ball.isActiveAndEnabled
            || (ball.Body.position - position).sqrMagnitude > (ballRadius + Radius) * (ballRadius + Radius))
        {
            return;
        }

        HealthController health = ball.GetComponent<HealthController>();
        Vector2 push = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : (ball.Body.position - position).normalized;
        if (health != null && health.TakeDamage(damage))
        {
            ball.Body.velocity += push * 2.5f;
            GameFeel.Shake(0.15f);
        }

        Despawn();
    }

    private void Despawn()
    {
        if (!gameObject.activeSelf)
        {
            return;
        }

        gameObject.SetActive(false);
        Pool.Push(this);
    }
}
