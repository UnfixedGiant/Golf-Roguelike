using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Lightning: hard wall hits store charges on the ball, and its next enemy hit lets them all go at once
/// as a shock around that enemy. Charges carry over between shots, but not to the next hole.
/// Fire Explosion's counterpart: the wall loads the hit instead of going off itself.
/// Evolution, Capacitor: the shock jumps on to more enemies.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Overcharge", fileName = "Overcharge")]
public class OverchargeAbility : AbilityDefinition
{
    [Header("Overcharge")]
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField] private Sprite[] zapFrames;
    [Tooltip("Most charges held at level 1; every second level adds one.")]
    [SerializeField] private int baseCharges = 3;
    [Tooltip("Shock damage for each charge spent.")]
    [SerializeField] private float baseDamage = 20f;
    [SerializeField] private float damagePerLevel = 4f;
    [SerializeField] private float shockRadius = 1.5f;
    [Tooltip("The ball must hit the wall at least this fast.")]
    [SerializeField] private float minImpactSpeed = 5f;
    [Tooltip("Stops a ball scraping along a wall from filling up at once.")]
    [SerializeField] private float cooldown = 0.15f;

    [Header("Evolution: Capacitor")]
    [SerializeField] private int jumps = 3;
    [Tooltip("Damage of each jump as a share of the shock.")]
    [SerializeField] private float jumpShare = 0.6f;
    [SerializeField] private float jumpRange = 3.5f;
    [SerializeField] private float delayPerJump = 0.07f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public int MaxCharges(int level) => baseCharges + (Mathf.Min(level, MaxLevel) - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Shock", Damage(level), Damage(next), "0", " each");
        return MaxCharges(next) != MaxCharges(level) ? Change("Charges", MaxCharges(level), MaxCharges(next)) + "\n" + text : text;
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<StoredCharge>().Frames = chargeFrames;
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        StoredCharge store = owner.GetOrAdd<StoredCharge>();
        if (impactSpeed < minImpactSpeed || store.Charges >= MaxCharges(level) || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        store.Charges++;
        SpriteFx.Spawn(zapFrames, point, 20f, AbilityUtil.FxSortingLayer, 5);
    }

    public override SinkBonus OnHoleSunk(BallAbilities owner, int level, int strokes, int par)
    {
        owner.GetOrAdd<StoredCharge>().Charges = 0;
        return default;
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        StoredCharge store = owner.GetOrAdd<StoredCharge>();
        int charges = store.Charges;
        if (charges == 0)
        {
            return;
        }

        store.Charges = 0;
        float damage = Damage(level) * charges;
        float turn = Random.Range(0f, 360f);
        for (int i = 0; i < charges; i++) // a bolt for each charge, out to the edge of the shock
        {
            float angle = (turn + i * 360f / charges) * Mathf.Deg2Rad;
            LightningArc.Spawn(point, point + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * shockRadius);
        }

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(point, shockRadius, null, true));
        HashSet<HealthController> struck = new HashSet<HealthController>(targets) { enemy };
        foreach (HealthController target in targets)
        {
            AbilityUtil.Damage(target, damage, zapFrames);
        }

        GameFeel.Shake(0.06f * charges);
        if (IsEvolved(level) && owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(Jump(point, damage * jumpShare, struck));
        }
    }

    /// <summary>Capacitor: the shock leaps to the nearest enemy it hasn't hit, then on from there.</summary>
    private IEnumerator Jump(Vector2 from, float damage, HashSet<HealthController> struck)
    {
        for (int i = 0; i < jumps; i++)
        {
            yield return new WaitForSeconds(delayPerJump);
            HealthController next = AbilityUtil.EnemiesInRadius(from, jumpRange, null, true).Find(e => !struck.Contains(e));
            if (next == null)
            {
                yield break;
            }

            struck.Add(next);
            Vector2 to = next.transform.position;
            LightningArc.Spawn(from, to);
            AbilityUtil.Damage(next, damage, zapFrames, source: this);
            from = to;
        }
    }
}
