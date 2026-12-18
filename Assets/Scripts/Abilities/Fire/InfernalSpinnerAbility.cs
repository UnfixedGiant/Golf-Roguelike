using UnityEngine;

/// <summary>Fire: embers circle the ball and burn enemies they pass through.</summary>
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

    // Levels alternate: even levels add an ember, odd levels add damage.
    public int EmberCount(int level) => 1 + level / 2;
    public float Damage(int level) => baseDamage + damageStep * ((level - 1) / 2);

    protected override string UpgradeText(int level)
    {
        if (EmberCount(level + 1) != EmberCount(level))
        {
            return Change("Embers", EmberCount(level), EmberCount(level + 1));
        }

        return Change("Damage", Damage(level), Damage(level + 1));
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<EmberOrbit>().Configure(emberFrames, impactFrames, EmberCount(level), Damage(level),
                                               orbitRadius, degreesPerSecond, hitRadius);
    }
}
