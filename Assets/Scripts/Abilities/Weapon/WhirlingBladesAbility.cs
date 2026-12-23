using UnityEngine;

/// <summary>
/// Weapon: blades whirl around the ball in a wide, fast circle, cutting every enemy they pass.
/// Evolution, Blade Tempest: on every shot the blades fly ahead along the aim line, then swirl back to the
/// ball.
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

    [Header("Evolution: Blade Tempest")]
    [SerializeField] private int tempestBlades = 6;
    [SerializeField] private float tempestDamage = 45f;
    [Tooltip("How far ahead of the ball a shot sends the blades, and how long they take to go and come back.")]
    [SerializeField] private float flyDistance = 5f;
    [SerializeField] private float flySeconds = 1.1f;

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
        bool tempest = IsEvolved(level);
        owner.GetOrAdd<BladeOrbit>().Configure(bladeFrames, impactFrames, tempest ? tempestBlades : BladeCount(level),
                                               tempest ? tempestDamage : Damage(level), orbitRadius, degreesPerSecond,
                                               hitRadius, bladeSpin);
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        if (IsEvolved(level))
        {
            SetOff(owner, level, launch);
        }
    }

    public override void SetOff(BallAbilities owner, int level, Vector2 launch)
    {
        owner.GetOrAdd<BladeOrbit>().Fly(launch, flyDistance, flySeconds);
    }
}
