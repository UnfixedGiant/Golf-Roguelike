using UnityEngine;

/// <summary>
/// Throws an enemy back a set distance (Thundering Fore). Anything solid in the way stops it, and
/// hurts it. Only enemies that walk can be thrown: planted ones, tunnelling gophers and bosses stay
/// put. The caller stuns the enemy first, for longer than the shove, so its own movement doesn't
/// fight the push.
/// </summary>
[DisallowMultipleComponent]
public class EnemyShove : MonoBehaviour
{
    private const float BodyRadius = 0.25f;
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[4];

    private Rigidbody2D body;
    private HealthController health;
    private static ContactFilter2D solid;
    private static bool solidReady;
    private Vector2 direction;
    private float speed;
    private float timeLeft;
    private float wallDamage;
    private AbilityDefinition source;
    private Sprite[] impactFrames;

    /// <summary>Throw <paramref name="enemy"/>; false if it's a kind that can't be moved.</summary>
    public static bool Push(HealthController enemy, Vector2 direction, float distance, float seconds, float wallDamage,
                            AbilityDefinition source, Sprite[] impactFrames)
    {
        if (enemy == null || enemy.IsDead || seconds <= 0f || !CanMove(enemy) || !enemy.TryGetComponent(out Rigidbody2D body))
        {
            return false;
        }

        EnemyShove shove = enemy.TryGetComponent(out EnemyShove existing) ? existing : enemy.gameObject.AddComponent<EnemyShove>();
        shove.body = body;
        shove.health = enemy;
        shove.direction = direction.normalized;
        shove.speed = distance / seconds;
        shove.timeLeft = seconds;
        shove.wallDamage = wallDamage;
        shove.source = source;
        shove.impactFrames = impactFrames;
        shove.enabled = true;
        return true;
    }

    /// <summary>Is it a kind that walks, so it can be pushed or pulled about?</summary>
    public static bool CanMove(HealthController enemy)
    {
        return enemy.GetComponent<TeeEnemy>() != null || enemy.GetComponent<UmbrellaCaddie>() != null
            || enemy.GetComponent<AngryGoose>() != null || enemy.GetComponent<Marshal>() != null
            || enemy.GetComponent<RakeKnight>() != null || enemy.GetComponent<RoboMower>() != null;
    }

    /// <summary>Move an enemy's body one step, stopping at anything solid. True if it ran into something.</summary>
    public static bool Step(Rigidbody2D body, Vector2 direction, float step)
    {
        if (!solidReady)
        {
            solid = new ContactFilter2D { useTriggers = false };
            solid.SetLayerMask(LayerMask.GetMask("Wall"));
            solidReady = true;
        }

        int count = Physics2D.CircleCast(body.position, BodyRadius, direction, solid, Hits, step);
        for (int i = 0; i < count; i++)
        {
            // Already touching a wall it's being pushed along or away from: not a crash.
            if (Vector2.Dot(Hits[i].normal, direction) <= -0.3f)
            {
                body.position += direction * Hits[i].distance;
                return true;
            }
        }

        body.position += direction * step;
        return false;
    }

    private void FixedUpdate()
    {
        if (timeLeft <= 0f || body == null || health == null || health.IsDead)
        {
            enabled = false;
            return;
        }

        float step = speed * Mathf.Min(Time.fixedDeltaTime, timeLeft);
        timeLeft -= Time.fixedDeltaTime;
        if (Step(body, direction, step))
        {
            enabled = false;
            GameFeel.Shake(0.12f);
            AbilityUtil.Damage(health, wallDamage, impactFrames, source: source);
        }
    }

    private void OnDisable() => timeLeft = 0f;
}
