using UnityEngine;

/// <summary>
/// Holy: a halo that blocks the next hit completely and answers with a burst of holy light, then
/// takes a while to come back.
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

    public float Recharge(int level) => Mathf.Max(1f, baseRecharge - rechargePerLevel * (level - 1));
    public float BurstDamage(int level) => baseBurstDamage + burstDamagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Recharge", Recharge(level), Recharge(next), "0.#", " sec") +
               "\n" + Change("Burst damage", BurstDamage(level), BurstDamage(next));
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<HaloWard>().Configure(haloFrames, burstFrames, Recharge(level), BurstDamage(level), burstRadius);
    }
}
