using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Void: a moment after the ball hits an enemy, the hit strikes again. If that enemy has died, it strikes
/// where it died.
/// Evolution, Reverberation: it echoes twice, hitting everything around.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Echo", fileName = "Echo")]
public class EchoAbility : AbilityDefinition
{
    [Header("Echo")]
    [SerializeField] private Sprite[] ringFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 16f;
    [SerializeField] private float damagePerLevel = 6f;
    [SerializeField] private float delay = 0.8f;
    [Tooltip("How far around the spot it strikes when the enemy has died.")]
    [SerializeField] private float deathRadius = 1f;

    [Header("Evolution: Reverberation")]
    [SerializeField] private int reverbEchoes = 2;
    [SerializeField] private float reverbDamage = 40f;
    [SerializeField] private float reverbRadius = 1.6f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public float Damage(int level) => IsEvolved(level) ? reverbDamage : baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next) => Change("Damage", Damage(level), Damage(next));

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(Echoes(owner.Ball, enemy, level));
        }
    }

    private IEnumerator Echoes(Ball ball, HealthController enemy, int level)
    {
        bool reverb = IsEvolved(level);
        Vector2 at = enemy.transform.position;
        for (int echo = reverb ? reverbEchoes : 1; echo > 0; echo--)
        {
            // Follow it while it lives, so the echo lands where it is or where it died.
            for (float waited = 0f; waited < delay; waited += Time.deltaTime)
            {
                if (enemy != null && !enemy.IsDead && enemy.isActiveAndEnabled)
                {
                    at = enemy.transform.position;
                }
                else
                {
                    enemy = null;
                }

                yield return null;
            }

            if (ball != null && ball.IsFrozen && !ball.IsCarried)
            {
                yield break; // sunk or in the water: the fight is over
            }

            Strike(enemy, at, Damage(level), reverb);
        }
    }

    private void Strike(HealthController enemy, Vector2 at, float damage, bool reverb)
    {
        bool alive = enemy != null && !enemy.IsDead && enemy.isActiveAndEnabled;
        float radius = reverb ? reverbRadius : deathRadius;
        AbilityUtil.SpawnSized(ringFrames, at, radius * 2f, 18f);
        if (alive && !reverb)
        {
            AbilityUtil.Damage(enemy, damage, impactFrames, source: this);
            return;
        }

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(at, radius, null, true));
        foreach (HealthController target in targets)
        {
            AbilityUtil.Damage(target, damage, impactFrames, source: this);
        }
    }
}
