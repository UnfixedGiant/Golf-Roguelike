using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Slides an enemy a set distance: Black Ice's skid and Deep Freeze's puck. Anything solid stops it and
/// hurts it, and so does another enemy, unless it bowls through them. Only enemies that walk can be slid:
/// planted ones, tunnelling gophers and bosses stay put. The caller stops the enemy first, for as long as
/// the slide, so its own movement doesn't fight the push.
/// </summary>
[DisallowMultipleComponent]
public class EnemyShove : MonoBehaviour
{
    private const float BodyRadius = 0.25f;
    private const float TouchRadius = 0.35f;
    private static readonly RaycastHit2D[] Hits = new RaycastHit2D[4];

    private Rigidbody2D body;
    private HealthController health;
    private static ContactFilter2D solid;
    private static bool solidReady;
    private Vector2 direction;
    private float speed;
    private float timeLeft;
    private float crashDamage;
    private AbilityDefinition source;
    private Sprite[] impactFrames;
    private bool bowls;
    private Action<HealthController> crashed;
    private readonly HashSet<HealthController> struck = new HashSet<HealthController>();
    private readonly List<HealthController> touching = new List<HealthController>();

    /// <summary>
    /// Slide <paramref name="enemy"/>; false if it's a kind that can't be moved. What it runs into takes
    /// <paramref name="damage"/>, and so does it when that stops it. With <paramref name="bowlsThrough"/> only
    /// something solid stops it. <paramref name="onCrash"/> runs after it was stopped short.
    /// </summary>
    public static bool Push(HealthController enemy, Vector2 direction, float distance, float seconds, float damage,
                            AbilityDefinition source, Sprite[] impactFrames, bool bowlsThrough = false,
                            Action<HealthController> onCrash = null)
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
        shove.crashDamage = damage;
        shove.source = source;
        shove.impactFrames = impactFrames;
        shove.bowls = bowlsThrough;
        shove.crashed = onCrash;
        shove.struck.Clear();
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
        bool stopped = Step(body, direction, step);

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        touching.Clear();
        touching.AddRange(AbilityUtil.EnemiesInRadius(body.position, TouchRadius, health));
        foreach (HealthController other in touching)
        {
            if (struck.Add(other))
            {
                Hurt(other);
                stopped |= !bowls;
            }
        }

        if (stopped)
        {
            enabled = false;
            GameFeel.Shake(0.12f);
            Hurt(health);
            crashed?.Invoke(health);
        }
    }

    /// <summary>With no blessing behind the push, the ball gets the credit.</summary>
    private void Hurt(HealthController target)
    {
        float before = target.CurrentHealth;
        if (AbilityUtil.Damage(target, crashDamage, impactFrames, source: source) && source == null)
        {
            AbilityUtil.RecordDamage(null, target, before);
        }
    }

    private void OnDisable() => timeLeft = 0f;
}
