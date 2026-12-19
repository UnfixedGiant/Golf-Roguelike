using UnityEngine;

/// <summary>
/// Fire: a moving ball leaves a trail of flames that burns enemies walking through it.
/// Evolution, Scorched Earth: wider flames that last twice as long and set enemies on fire.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Fire Trail", fileName = "FireTrail")]
public class FireTrailAbility : AbilityDefinition
{
    [Header("Fire Trail")]
    [SerializeField] private Sprite[] flameFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("The ball drops flames only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 1.5f;
    [Tooltip("Distance between flames.")]
    [SerializeField] private float spacing = 0.45f;
    [SerializeField] private float patchRadius = 0.45f;
    [SerializeField] private float baseLifetime = 2f;
    [SerializeField] private float lifetimePerLevel = 0.4f;
    [Tooltip("Damage to an enemy standing in the flames, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 5f;
    [SerializeField] private float damagePerLevel = 1.5f;
    [SerializeField] private float damageTick = 0.5f;

    [Header("Evolution: Scorched Earth")]
    [SerializeField] private float scorchedLifetime = 2f;
    [SerializeField] private float scorchedRadius = 1.35f;
    [Tooltip("Burn damage per tick as a share of the trail damage.")]
    [SerializeField] private float burnShare = 0.6f;
    [SerializeField] private float burnSeconds = 2.5f;

    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Flames last", Lifetime(level), Lifetime(next), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        FireTrail trail = owner.GetOrAdd<FireTrail>();
        if (IsEvolved(level))
        {
            trail.Configure(flameFrames, impactFrames, minSpeed, spacing, patchRadius * scorchedRadius,
                            Lifetime(MaxLevel) * scorchedLifetime, Damage(level), damageTick);
            trail.SetBurn(Damage(level) * burnShare, burnSeconds);
            trail.PatchScale = scorchedRadius;
            return;
        }

        trail.Configure(flameFrames, impactFrames, minSpeed, spacing, patchRadius, Lifetime(level), Damage(level), damageTick);
    }
}
