using UnityEngine;

/// <summary>
/// Fire: embers circle the ball and burn enemies they pass through.
/// Evolution, Ring of Fire: the embers are gone. Every few seconds a ring of flame bursts out of the ball
/// instead, hitting everything it passes once and setting it on fire.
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
    [SerializeField] private Sprite[] ringFrames;
    [SerializeField] private int ringFlames = 24;
    [SerializeField] private float ringRadius = 4f;
    [Tooltip("Seconds a ring takes to spread that far.")]
    [SerializeField] private float ringSeconds = 0.6f;
    [SerializeField] private float ringEvery = 2.5f;
    [SerializeField] private float ringDamage = 60f;
    [Tooltip("Burn damage per tick (EnemyStatus.BurnTick), and how long it lasts.")]
    [SerializeField] private float burnDamage = 8f;
    [SerializeField] private float burnSeconds = 2.5f;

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
        // Ring of Fire has no embers: they all go into the bursts.
        owner.GetOrAdd<EmberOrbit>().Configure(emberFrames, impactFrames, IsEvolved(level) ? 0 : EmberCount(level), Damage(level),
                                               orbitRadius, degreesPerSecond, hitRadius);
    }

    public override float TickInterval(int level) => IsEvolved(level) ? ringEvery : 0f;
    public override float TickRange(int level) => ringRadius;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        GameFeel.Shake(0.1f);
        AbilityUtil.ReportFireBlast(owner.Body.position, ringRadius);
        RingBurst.Spawn(owner.Body.position, ringFrames, ringFlames, ringRadius, ringSeconds, enemy =>
        {
            AbilityUtil.Damage(enemy, ringDamage, impactFrames, source: this);
            if (!enemy.IsDead)
            {
                EnemyStatus.Of(enemy).Burn(burnDamage, burnSeconds, this);
            }
        });
    }
}
