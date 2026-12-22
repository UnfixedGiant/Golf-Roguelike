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
    private ContactFilter2D solid;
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
        if (enemy == null || enemy.IsDead || seconds <= 0f || !enemy.TryGetComponent(out Rigidbody2D body)
            || (enemy.GetComponent<TeeEnemy>() == null && enemy.GetComponent<UmbrellaCaddie>() == null
                && enemy.GetComponent<AngryGoose>() == null && enemy.GetComponent<Marshal>() == null
                && enemy.GetComponent<RakeKnight>() == null && enemy.GetComponent<RoboMower>() == null))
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

    private void Awake()
    {
        solid = new ContactFilter2D { useTriggers = false };
        solid.SetLayerMask(LayerMask.GetMask("Wall"));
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
        int count = Physics2D.CircleCast(body.position, BodyRadius, direction, solid, Hits, step);
        for (int i = 0; i < count; i++)
        {
            // Already touching a wall it's being pushed along or away from: not a crash.
            if (Vector2.Dot(Hits[i].normal, direction) > -0.3f)
            {
                continue;
            }

            enabled = false;
            body.position += direction * Hits[i].distance;
            GameFeel.Shake(0.12f);
            AbilityUtil.Damage(health, wallDamage, impactFrames, source: source);
            return;
        }

        body.position += direction * step;
    }

    private void OnDisable() => timeLeft = 0f;
}
