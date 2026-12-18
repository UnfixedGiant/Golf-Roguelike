using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared helpers for blessings: finding enemies, dealing damage, effects.</summary>
public static class AbilityUtil
{
    public const string FxSortingLayer = "Ability";

    private static readonly Collider2D[] Hits = new Collider2D[64];
    private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[8];

    /// <summary>An enemy died to the player's damage: the ball, a blessing or an explosion.</summary>
    public static event Action<HealthController> EnemyKilled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        EnemyKilled = null;
    }

    /// <summary>Call after the player's damage lands; raises EnemyKilled if it was the killing blow.</summary>
    public static void ReportIfKilled(HealthController target)
    {
        if (target != null && target.IsDead)
        {
            EnemyKilled?.Invoke(target);
        }
    }

    /// <summary>The first wall (a solid collider tagged Wall) along a short move, for projectiles.</summary>
    public static bool WallCast(Vector2 from, Vector2 delta, out RaycastHit2D wall)
    {
        wall = default;
        float distance = delta.magnitude;
        if (distance <= 0f)
        {
            return false;
        }

        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Raycast(from, delta / distance, filter, RayHits, distance);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (RayHits[i].collider.CompareTag("Wall") && RayHits[i].distance < best)
            {
                best = RayHits[i].distance;
                wall = RayHits[i];
            }
        }

        return best < float.MaxValue;
    }

    private static readonly List<HealthController> Found = new List<HealthController>();

    /// <summary>
    /// Living enemies (objects tagged Enemy with a HealthController) whose colliders touch the
    /// circle, nearest first. The list is reused: copy it if you need to keep it.
    /// </summary>
    public static List<HealthController> EnemiesInRadius(Vector2 centre, float radius, HealthController exclude = null)
    {
        Found.Clear();
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.OverlapCircle(centre, radius, filter, Hits);

        for (int i = 0; i < count; i++)
        {
            Collider2D hit = Hits[i];
            GameObject go = hit.attachedRigidbody != null ? hit.attachedRigidbody.gameObject : hit.gameObject;
            if (!go.CompareTag("Enemy"))
            {
                continue;
            }

            HealthController health = go.GetComponent<HealthController>();
            if (health == null || health.IsDead || health == exclude || Found.Contains(health))
            {
                continue;
            }

            Found.Add(health);
        }

        Found.Sort((a, b) =>
            ((Vector2)a.transform.position - centre).sqrMagnitude.CompareTo(((Vector2)b.transform.position - centre).sqrMagnitude));
        return Found;
    }

    /// <summary>Nearest living enemy within range, or null.</summary>
    public static HealthController NearestEnemy(Vector2 centre, float radius, HealthController exclude = null)
    {
        List<HealthController> found = EnemiesInRadius(centre, radius, exclude);
        return found.Count > 0 ? found[0] : null;
    }

    /// <summary>
    /// Damage an enemy with a blessing and play an impact effect. Returns true if the damage landed.
    /// Blessing damage ignores the enemy's invincibility frames and doesn't start new ones, so
    /// callers must limit how often they hit the same enemy (rehit delays, ticks, cooldowns).
    /// </summary>
    public static bool Damage(HealthController target, float amount, Sprite[] impactFrames = null, float fps = 20f)
    {
        if (target == null || !target.TakeDamage(amount, true))
        {
            return false;
        }

        ReportIfKilled(target);

        if (impactFrames != null && impactFrames.Length > 0)
        {
            SpriteFx.Spawn(impactFrames, target.transform.position, fps, FxSortingLayer, 5);
        }

        return true;
    }

    /// <summary>One-shot effect scaled so its frame width covers <paramref name="worldDiameter"/>.</summary>
    public static SpriteFx SpawnSized(Sprite[] frames, Vector2 position, float worldDiameter, float fps)
    {
        SpriteFx fx = SpriteFx.Spawn(frames, position, fps, FxSortingLayer, 4);
        if (fx != null && frames[0] != null)
        {
            float native = frames[0].bounds.size.x;
            if (native > 0f)
            {
                fx.transform.localScale = Vector3.one * (worldDiameter / native);
            }
        }

        return fx;
    }
}
