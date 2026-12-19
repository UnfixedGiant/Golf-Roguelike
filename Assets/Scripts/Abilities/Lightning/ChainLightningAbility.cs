using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: hitting an enemy sends a bolt jumping on to the enemies nearest it.
/// Evolution, Forked Lightning: every jump forks into two bolts, so it spreads through a crowd.
/// </summary>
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

    [Header("Evolution: Forked Lightning")]
    [SerializeField] private int forks = 2;
    [Tooltip("Most enemies one forked bolt can strike.")]
    [SerializeField] private int maxForkedHits = 10;

    public int Jumps(int level) => baseJumps + (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Jumps", Jumps(level), Jumps(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next));
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (IsEvolved(level))
        {
            owner.StartCoroutine(Fork(enemy, Damage(level)));
            return;
        }

        owner.StartCoroutine(Chain(enemy, Jumps(level), Damage(level)));
    }

    /// <summary>Forked Lightning: each struck enemy sends bolts to the two nearest it hasn't hit, wave by wave.</summary>
    private IEnumerator Fork(HealthController first, float damage)
    {
        if (first == null)
        {
            yield break;
        }

        HashSet<HealthController> struck = new HashSet<HealthController> { first };
        List<Vector2> frontier = new List<Vector2> { first.transform.position };
        List<Vector2> next = new List<Vector2>();
        List<HealthController> found = new List<HealthController>();
        int hits = 0;

        while (frontier.Count > 0 && hits < maxForkedHits)
        {
            next.Clear();
            foreach (Vector2 from in frontier)
            {
                found.Clear();
                found.AddRange(AbilityUtil.EnemiesInRadius(from, jumpRange, null, true));
                int forked = 0;
                for (int i = 0; i < found.Count && forked < forks && hits < maxForkedHits; i++)
                {
                    HealthController target = found[i];
                    if (target == null || target.IsDead || struck.Contains(target))
                    {
                        continue;
                    }

                    struck.Add(target);
                    Vector2 to = target.transform.position;
                    LightningArc.Spawn(from, to);
                    AbilityUtil.Damage(target, damage, zapFrames, source: this);
                    next.Add(to);
                    forked++;
                    hits++;
                }
            }

            List<Vector2> swap = frontier;
            frontier = next;
            next = swap;
            yield return new WaitForSeconds(delayPerJump);
        }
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
