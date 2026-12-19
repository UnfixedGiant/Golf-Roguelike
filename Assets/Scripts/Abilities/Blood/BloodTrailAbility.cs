using UnityEngine;

/// <summary>
/// Blood: a moving ball leaves a trail of blood. Enemies standing in it bleed, and the ball drinks
/// back part of the damage as health.
/// Evolution, River of Blood: wider pools that last longer and drink more, and enemies that die in
/// the blood send a drop of it back to heal the ball.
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

    [Header("Evolution: River of Blood")]
    [SerializeField] private float riverRadius = 1.35f;
    [SerializeField] private float riverLifetime = 1.5f;
    [SerializeField] private float riverHealCap = 1.25f;
    [SerializeField] private float killHeal = 2f;
    [SerializeField] private float riverDamageMultiplier = 1.6f;
    [SerializeField] private Sprite[] orbFrames;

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
        bool river = IsEvolved(level);
        BloodTrail trail = owner.GetOrAdd<BloodTrail>();
        if (river)
        {
            trail.Configure(poolFrames, impactFrames, minSpeed, spacing, patchRadius * riverRadius,
                            Lifetime(MaxLevel) * riverLifetime, Damage(level) * riverDamageMultiplier, damageTick, Lifesteal(level),
                            HealCap(MaxLevel) * riverHealCap);
        }
        else
        {
            trail.Configure(poolFrames, impactFrames, minSpeed, spacing, patchRadius, Lifetime(level),
                            Damage(level), damageTick, Lifesteal(level), HealCap(level));
        }

        trail.SetKillHeal(river ? killHeal : 0f, orbFrames);
        trail.PatchScale = river ? riverRadius : 1f;
    }
}
