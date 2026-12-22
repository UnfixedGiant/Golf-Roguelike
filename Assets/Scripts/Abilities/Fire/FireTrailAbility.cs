using UnityEngine;

/// <summary>
/// Fire: a moving ball leaves a trail of flames that burns enemies walking through it.
/// Evolution, Powder Trail: the trail becomes a fuse. When the ball stops (or is hit again before it does),
/// it burns back along the path the ball rolled, with explosions as it goes.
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

    [Header("Evolution: Powder Trail")]
    [SerializeField] private Sprite[] powderFrames;
    [SerializeField] private Sprite[] blastFrames;
    [Tooltip("The longest the powder trail gets, in patches (the oldest go first).")]
    [SerializeField] private int maxPowder = 80;
    [SerializeField] private float blastDamage = 70f;
    [SerializeField] private float blastRadius = 1.3f;
    [Tooltip("One blast every this many patches (Spacing apart).")]
    [SerializeField] private int patchesPerBlast = 3;
    [Tooltip("Seconds the fuse takes to burn past one patch.")]
    [SerializeField] private float secondsPerPatch = 0.03f;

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
            trail.ConfigurePowder(powderFrames, blastFrames, minSpeed, spacing, maxPowder, blastDamage, blastRadius,
                                  patchesPerBlast, secondsPerPatch);
            return;
        }

        trail.Configure(flameFrames, impactFrames, minSpeed, spacing, patchRadius, Lifetime(level), Damage(level), damageTick);
    }

    public override void OnBallStopped(BallAbilities owner, int level) => Ignite(owner, level);
    public override void OnShot(BallAbilities owner, int level, Vector2 launch) => Ignite(owner, level);

    private void Ignite(BallAbilities owner, int level)
    {
        if (IsEvolved(level) && owner.isActiveAndEnabled)
        {
            owner.GetOrAdd<FireTrail>().Ignite();
        }
    }
}
