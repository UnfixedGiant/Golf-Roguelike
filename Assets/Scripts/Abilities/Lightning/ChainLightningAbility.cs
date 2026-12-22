using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: hitting an enemy sends a bolt jumping on to the enemies nearest it.
/// Evolution, Linked Current: the enemies it strikes stay linked for a while. Damage to one is shared with
/// the others, and enemies that cross a link are zapped.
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

    [Header("Evolution: Linked Current")]
    [SerializeField] private float linkSeconds = 4f;
    [Tooltip("How much of the damage one linked enemy takes is dealt to each of the others.")]
    [SerializeField, Range(0f, 1f)] private float linkShare = 0.5f;
    [Tooltip("Damage to an enemy that crosses an arc, twice a second.")]
    [SerializeField] private float crossDamage = 25f;

    public int Jumps(int level) => baseJumps + (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Jumps", Jumps(level), Jumps(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next));
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        owner.StartCoroutine(Chain(owner, enemy, level));
    }

    private IEnumerator Chain(BallAbilities owner, HealthController first, int level)
    {
        if (first == null)
        {
            yield break;
        }

        List<HealthController> struck = new List<HealthController> { first };
        Vector2 from = first.transform.position;

        for (int j = 0; j < Jumps(level); j++)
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
                break;
            }

            struck.Add(next);
            Vector2 to = next.transform.position;
            LightningArc.Spawn(from, to);
            AbilityUtil.Damage(next, Damage(level), zapFrames, source: this);
            from = to;

            yield return new WaitForSeconds(delayPerJump);
        }

        if (IsEvolved(level))
        {
            LinkedCurrent net = owner.GetOrAdd<LinkedCurrent>();
            net.Share = linkShare;
            net.ZapDamage = crossDamage;
            net.ZapFrames = zapFrames;
            net.Source = this;
            net.Link(struck, linkSeconds);
        }
    }
}
