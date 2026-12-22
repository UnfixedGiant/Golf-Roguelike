using UnityEngine;

/// <summary>
/// Holy: a halo that blocks the next hit completely and answers with a burst of holy light, then
/// takes a while to come back.
/// Evolution, Mirror Halo: a second ring a little way out turns enemy shots back at whoever fired them.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Halo Ward", fileName = "HaloWard")]
public class HaloWardAbility : AbilityDefinition
{
    [Header("Halo Ward")]
    [SerializeField] private Sprite[] haloFrames;
    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private float baseRecharge = 12f;
    [SerializeField] private float rechargePerLevel = 1.5f;
    [SerializeField] private float baseBurstDamage = 11f;
    [SerializeField] private float burstDamagePerLevel = 3f;
    [SerializeField] private float burstRadius = 1.6f;

    [Header("Evolution: Mirror Halo")]
    [SerializeField] private Sprite[] mirrorFrames;
    [SerializeField] private Sprite[] mirrorShotFrames;
    [SerializeField] private Sprite[] mirrorImpactFrames;
    [SerializeField] private float mirrorRadius = 1.1f;
    [Tooltip("Damage of a shot sent back.")]
    [SerializeField] private float mirrorDamage = 80f;

    public float Recharge(int level) => Mathf.Max(1f, baseRecharge - rechargePerLevel * (level - 1));
    public float BurstDamage(int level) => baseBurstDamage + burstDamagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Recharge", Recharge(level), Recharge(next), "0.#", " sec") +
               "\n" + Change("Burst damage", BurstDamage(level), BurstDamage(next));
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        HaloWard ward = owner.GetOrAdd<HaloWard>();
        ward.Configure(haloFrames, burstFrames, Recharge(level), BurstDamage(level), burstRadius);
        if (IsEvolved(level))
        {
            ward.SetMirror(mirrorFrames, mirrorRadius, mirrorDamage, mirrorShotFrames, mirrorImpactFrames);
        }
    }
}
