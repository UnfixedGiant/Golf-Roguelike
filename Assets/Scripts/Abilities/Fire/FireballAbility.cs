using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fire: every few seconds during a fight the ball hurls fireballs at the nearest enemies. Each
/// one explodes on contact (or at a wall, or where the enemy was) and burns everything around it.
/// Evolution, Meteor Shower: meteors fall out of the sky onto every enemy in range (over walls,
/// so nothing dodges behind cover), with bigger blasts.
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

    [Header("Evolution: Meteor Shower")]
    [SerializeField] private int maxMeteors = 6;
    [SerializeField] private float meteorRadius = 1.3f;
    [SerializeField] private float meteorSpeed = 13f;
    [Tooltip("How high above its target a meteor starts; each one after the first starts a bit higher.")]
    [SerializeField] private float meteorHeight = 4.5f;
    [SerializeField] private float meteorStagger = 0.7f;
    [SerializeField] private float meteorScale = 1.6f;

    private readonly List<HealthController> targets = new List<HealthController>();

    // Odd levels after the first add a fireball.
    public int Count(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next)) +
                      "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
        if (Count(next) != Count(level))
        {
            text = Change("Fireballs", Count(level), Count(next)) + "\n" + text;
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

        if (IsEvolved(level))
        {
            Meteors(level);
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

    private void Meteors(int level)
    {
        int count = Mathf.Min(maxMeteors, targets.Count);
        for (int i = 0; i < count; i++)
        {
            Vector2 at = targets[i].transform.position;
            // Slanted a little, so it reads as falling rather than sliding down the screen.
            Vector2 sky = at + new Vector2(meteorHeight * 0.35f, meteorHeight + i * meteorStagger);
            Vector2 fall = at - sky;
            ExplodingProjectile meteor = BlessingProjectile.Spawn<ExplodingProjectile>(sky, fireballFrames, 14f);
            meteor.transform.localScale *= meteorScale;
            meteor.Falling = true;
            meteor.Lifetime = fall.magnitude / meteorSpeed;
            meteor.ExplosionRadius = meteorRadius;
            meteor.ExplosionDamage = Damage(level);
            meteor.ExplosionFrames = explosionFrames;
            meteor.Shake = 0.14f;
            meteor.Launch(fall.normalized * meteorSpeed);
        }
    }
}
