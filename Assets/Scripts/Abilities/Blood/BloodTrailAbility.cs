using UnityEngine;

/// <summary>
/// Blood: a moving ball leaves a trail of blood. Enemies standing in it bleed, and the ball drinks
/// back part of the damage as health.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Blood Trail", fileName = "BloodTrail")]
public class BloodTrailAbility : AbilityDefinition
{
    [Header("Blood Trail")]
    [SerializeField] private Sprite[] poolFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("The ball drops blood only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 1.5f;
    [Tooltip("Distance between pools of blood.")]
    [SerializeField] private float spacing = 0.45f;
    [SerializeField] private float patchRadius = 0.45f;
    [SerializeField] private float baseLifetime = 2.5f;
    [SerializeField] private float lifetimePerLevel = 0.3f;
    [Tooltip("Damage to an enemy standing in the blood, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 4f;
    [SerializeField] private float damagePerLevel = 1f;
    [SerializeField] private float damageTick = 0.5f;
    [Tooltip("Share of the trail's damage the ball heals (0.2 = 20%).")]
    [SerializeField] private float baseLifesteal = 0.2f;
    [SerializeField] private float lifestealPerLevel = 0.05f;
    [Tooltip("Most HP the ball can drink back per damage tick, however many enemies bleed.")]
    [SerializeField] private float baseHealCap = 1f;
    [SerializeField] private float healCapPerLevel = 0.25f;

    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Lifesteal(int level) => baseLifesteal + lifestealPerLevel * (level - 1);
    public float HealCap(int level) => baseHealCap + healCapPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Lifesteal", Lifesteal(level) * 100f, Lifesteal(next) * 100f, "0", "%") +
               "\n" + Change("Blood lasts", Lifetime(level), Lifetime(next), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<BloodTrail>().Configure(poolFrames, impactFrames, minSpeed, spacing, patchRadius, Lifetime(level),
                                               Damage(level), damageTick, Lifesteal(level), HealCap(level));
    }
}
