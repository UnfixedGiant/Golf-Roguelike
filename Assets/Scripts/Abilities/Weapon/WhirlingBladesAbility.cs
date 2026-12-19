using UnityEngine;

/// <summary>
/// Weapon: blades whirl around the ball in a wide, fast circle, cutting every enemy they pass.
/// Evolution, Blade Cyclone: a second, wider ring of blades spins the other way.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Whirling Blades", fileName = "WhirlingBlades")]
public class WhirlingBladesAbility : AbilityDefinition
{
    [Header("Whirling Blades")]
    [SerializeField] private Sprite[] bladeFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("Damage per cut at level 1; odd levels after that add Damage Step.")]
    [SerializeField] private float baseDamage = 7f;
    [SerializeField] private float damageStep = 3f;
    [Tooltip("Wider than Infernal Spinner's embers.")]
    [SerializeField] private float orbitRadius = 1.4f;
    [SerializeField] private float degreesPerSecond = 260f;
    [Tooltip("How close a blade must pass to cut an enemy.")]
    [SerializeField] private float hitRadius = 0.3f;
    [Tooltip("How fast each blade spins on its own (degrees a second).")]
    [SerializeField] private float bladeSpin = -720f;

    [Header("Evolution: Blade Cyclone")]
    [SerializeField] private int outerBlades = 8;
    [SerializeField] private float outerRadius = 1.9f;
    [SerializeField] private float outerDamageMultiplier = 1.6f;
    [Tooltip("The outer ring's speed as a share of the inner ring's (it turns the other way).")]
    [SerializeField] private float outerSpeedShare = 0.75f;

    // Levels alternate: even levels add a blade, odd levels add damage.
    public int BladeCount(int level) => 1 + level / 2;
    public float Damage(int level) => baseDamage + damageStep * ((level - 1) / 2);

    protected override string UpgradeText(int level, int next)
    {
        if (BladeCount(next) != BladeCount(level))
        {
            return Change("Blades", BladeCount(level), BladeCount(next));
        }

        return Change("Damage", Damage(level), Damage(next));
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<BladeOrbit>().Configure(bladeFrames, impactFrames, BladeCount(level), Damage(level), orbitRadius,
                                               degreesPerSecond, hitRadius, bladeSpin);
        if (IsEvolved(level))
        {
            owner.GetOrAdd<BladeOrbitOuter>().Configure(bladeFrames, impactFrames, outerBlades, Damage(level) * outerDamageMultiplier, outerRadius,
                                                        -degreesPerSecond * outerSpeedShare, hitRadius, -bladeSpin);
        }
    }
}
