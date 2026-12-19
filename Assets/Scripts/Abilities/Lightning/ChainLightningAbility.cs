using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Lightning: hitting an enemy sends a bolt jumping on to the enemies nearest it.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Chain Lightning", fileName = "ChainLightning")]
public class ChainLightningAbility : AbilityDefinition
{
    [Header("Chain Lightning")]
    [SerializeField] private Sprite[] zapFrames;
    [SerializeField] private float baseDamage = 16f;
    [SerializeField] private float damagePerLevel = 4f;
    [Tooltip("Jumps at level 1; every level adds one.")]
    [SerializeField] private int baseJumps = 1;
    [Tooltip("How far each jump can reach.")]
    [SerializeField] private float jumpRange = 3f;
    [SerializeField] private float delayPerJump = 0.07f;

    public int Jumps(int level) => baseJumps + (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Jumps", Jumps(level), Jumps(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next));
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        owner.StartCoroutine(Chain(enemy, Jumps(level), Damage(level)));
    }

    private IEnumerator Chain(HealthController first, int jumps, float damage)
    {
        if (first == null)
        {
            yield break;
        }

        HashSet<HealthController> struck = new HashSet<HealthController> { first };
        Vector2 from = first.transform.position;

        for (int j = 0; j < jumps; j++)
        {
            HealthController next = null;
            foreach (HealthController candidate in AbilityUtil.EnemiesInRadius(from, jumpRange, null, true))
            {
                if (!struck.Contains(candidate))
                {
                    next = candidate; // the list is nearest first
                    break;
                }
            }

            if (next == null)
            {
                yield break;
            }

            struck.Add(next);
            Vector2 to = next.transform.position;
            LightningArc.Spawn(from, to);
            AbilityUtil.Damage(next, damage, zapFrames);
            from = to;

            yield return new WaitForSeconds(delayPerJump);
        }
    }
}
