using UnityEngine;

/// <summary>
/// Fire: embers circle the ball and burn enemies they pass through.
/// Evolution, Ring of Fire: a closed ring of flames, wider and hotter, that flares out every few seconds.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Infernal Spinner", fileName = "InfernalSpinner")]
public class InfernalSpinnerAbility : AbilityDefinition
{
    [Header("Infernal Spinner")]
    [SerializeField] private Sprite[] emberFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("Damage per touch at level 1; odd levels after that add Damage Step.")]
    [SerializeField] private float baseDamage = 10f;
    [SerializeField] private float damageStep = 4f;
    [SerializeField] private float orbitRadius = 0.9f;
    [SerializeField] private float degreesPerSecond = 220f;
    [Tooltip("How close an ember must pass to burn an enemy.")]
    [SerializeField] private float hitRadius = 0.25f;

    [Header("Evolution: Ring of Fire")]
    [SerializeField] private int ringFlames = 14;
    [SerializeField] private float ringRadius = 1.25f;
    [SerializeField] private float ringDegreesPerSecond = 120f;
    [Tooltip("Ring damage as a multiple of the level 5 ember damage.")]
    [SerializeField] private float ringDamageMultiplier = 1.4f;
    [Tooltip("The ring flares out to this radius and back.")]
    [SerializeField] private float flareRadius = 2.4f;
    [SerializeField] private float flareEvery = 2.5f;

    // Levels alternate: even levels add an ember, odd levels add damage.
    public int EmberCount(int level) => 1 + level / 2;
    public float Damage(int level) => baseDamage + damageStep * ((level - 1) / 2);

    protected override string UpgradeText(int level, int next)
    {
        if (EmberCount(next) != EmberCount(level))
        {
            return Change("Embers", EmberCount(level), EmberCount(next));
        }

        return Change("Damage", Damage(level), Damage(next));
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        EmberOrbit orbit = owner.GetOrAdd<EmberOrbit>();
        if (IsEvolved(level))
        {
            orbit.Configure(emberFrames, impactFrames, ringFlames, Damage(MaxLevel) * ringDamageMultiplier,
                            ringRadius, ringDegreesPerSecond, hitRadius);
            orbit.SetFlare(flareRadius, flareEvery);
            return;
        }

        orbit.Configure(emberFrames, impactFrames, EmberCount(level), Damage(level),
                        orbitRadius, degreesPerSecond, hitRadius);
    }
}
