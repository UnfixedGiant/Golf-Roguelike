using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An angry swarm from a dropped beehive. For <see cref="Lifetime"/> seconds it flies after the
/// nearest enemy within <see cref="EnemySense"/> tiles, or the ball if there's none, and every
/// <see cref="Tick"/> seconds stings everything it's touching: enemies for the damage the hole sets
/// (it grows with enemy HP), the ball for <see cref="BallDamage"/>. Bees fly over walls and hazards.
/// </summary>
public class BeeSwarm : MonoBehaviour
{
    public const float Lifetime = 4f;
    public const float Tick = 0.5f;
    public const float EnemySense = 4f;
    public const float BallDamage = 4f;
    public const float Speed = 3.2f;
    public const float StingRadius = 0.6f;

    private float enemyDamage;
    private float bornAt;
    private float nextSting;
    private float nextRetarget;
    private Transform target;
    private Ball ball;
    private SpriteRenderer sr;
    private readonly List<HealthController> stung = new List<HealthController>();

    public static BeeSwarm Create(Transform parent, Vector2 position, Sprite[] frames, float enemyDamage)
    {
        GameObject go = new GameObject("Bee Swarm");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Player";
        sr.sortingOrder = 20;
        if (frames != null && frames.Length > 0)
        {
            go.AddComponent<SpriteLoop>().Setup(frames, 12f);
        }

        BeeSwarm swarm = go.AddComponent<BeeSwarm>();
        swarm.enemyDamage = enemyDamage;
        swarm.sr = sr;
        swarm.ball = FindAnyObjectByType<Ball>();
        swarm.bornAt = Time.time;
        swarm.nextSting = Time.time + Tick;
        return swarm;
    }

    private void Update()
    {
        float age = Time.time - bornAt;
        if (age >= Lifetime)
        {
            Destroy(gameObject);
            return;
        }

        // Thin out over the last half second.
        float fade = Mathf.Clamp01((Lifetime - age) / 0.5f);
        sr.color = new Color(1f, 1f, 1f, fade);

        Vector2 here = transform.position;
        if (Time.time >= nextRetarget || target == null || !target.gameObject.activeInHierarchy)
        {
            nextRetarget = Time.time + 0.4f;
            HealthController enemy = AbilityUtil.NearestEnemy(here, EnemySense);
            target = enemy != null ? enemy.transform : (ball != null ? ball.transform : null);
        }

        if (target != null)
        {
            Vector2 to = (Vector2)target.position - here;
            float wobble = Mathf.Sin(Time.time * 17f) * 0.6f;
            Vector2 step = to.sqrMagnitude > 0.0001f ? to.normalized : Vector2.zero;
            step += Vector2.Perpendicular(step) * wobble;
            transform.position = here + step * Speed * Time.deltaTime;
        }

        if (Time.time >= nextSting)
        {
            nextSting = Time.time + Tick;
            Sting(transform.position);
        }
    }

    private void Sting(Vector2 at)
    {
        stung.Clear();
        stung.AddRange(AbilityUtil.EnemiesInRadius(at, StingRadius));
        foreach (HealthController enemy in stung)
        {
            AbilityUtil.Damage(enemy, enemyDamage);
        }

        if (ball != null && !ball.IsOutOfReach && Vector2.Distance(at, ball.Body.position) <= StingRadius
            && ball.TryGetComponent(out HealthController health))
        {
            health.TakeDamage(BallDamage);
        }
    }
}
