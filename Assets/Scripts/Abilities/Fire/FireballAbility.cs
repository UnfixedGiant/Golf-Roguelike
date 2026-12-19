using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire: every few seconds during a fight the ball hurls fireballs at the nearest enemies. Each
/// one explodes on contact (or at a wall, or where the enemy was) and burns everything around it.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Fireball", fileName = "Fireball")]
public class FireballAbility : AbilityDefinition
{
    [Header("Fireball")]
    [SerializeField] private Sprite[] fireballFrames;
    [SerializeField] private Sprite[] explosionFrames;
    [SerializeField] private float baseDamage = 24f;
    [SerializeField] private float damagePerLevel = 6f;
    [SerializeField] private float explosionRadius = 1.25f;
    [SerializeField] private float baseInterval = 2.6f;
    [SerializeField] private float intervalPerLevel = 0.2f;
    [Tooltip("Fireballs are only thrown at enemies this close.")]
    [SerializeField] private float range = 7f;
    [SerializeField] private float speed = 9f;
    [Tooltip("With more fireballs than enemies, the extras fan out this many degrees apart.")]
    [SerializeField] private float spreadDegrees = 18f;

    private readonly List<HealthController> targets = new List<HealthController>();

    // Odd levels after the first add a fireball.
    public int Count(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level)
    {
        string text = Change("Damage", Damage(level), Damage(level + 1)) +
                      "\n" + Change("Every", Interval(level), Interval(level + 1), "0.0", " sec");
        if (Count(level + 1) != Count(level))
        {
            text = Change("Fireballs", Count(level), Count(level + 1)) + "\n" + text;
        }

        return text;
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => range;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 origin = owner.Body.position;
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(origin, range, null, true));
        if (targets.Count == 0)
        {
            return;
        }

        int count = Count(level);
        for (int i = 0; i < count; i++)
        {
            // One fireball per enemy, nearest first; extras fan out around the nearest.
            HealthController target = targets[i % targets.Count];
            Vector2 toTarget = (Vector2)target.transform.position - origin;
            float distance = toTarget.magnitude;
            Vector2 dir = distance > 0.001f ? toTarget / distance : Vector2.right;
            if (i >= targets.Count)
            {
                float side = (i - targets.Count) % 2 == 0 ? 1f : -1f;
                dir = Quaternion.Euler(0f, 0f, side * spreadDegrees * (1 + (i - targets.Count) / 2)) * dir;
            }

            ExplodingProjectile fireball = BlessingProjectile.Spawn<ExplodingProjectile>(origin + dir * 0.3f, fireballFrames, 14f);
            fireball.HitRadius = 0.3f;
            // Explodes where the enemy stood if it moved out of the way.
            fireball.Lifetime = Mathf.Min(range, distance + 0.2f) / speed;
            fireball.ExplosionRadius = explosionRadius;
            fireball.ExplosionDamage = Damage(level);
            fireball.ExplosionFrames = explosionFrames;
            fireball.Launch(dir * speed);
        }
    }
}
