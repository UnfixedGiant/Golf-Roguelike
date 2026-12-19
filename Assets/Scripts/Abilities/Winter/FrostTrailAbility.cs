using UnityEngine;

/// <summary>
/// Winter: a moving ball leaves a trail of frost that slows and hurts enemies walking through it.
/// Evolution, Permafrost: the frost lasts twice as long, and enemies that stand in it freeze solid.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Frost Trail", fileName = "FrostTrail")]
public class FrostTrailAbility : AbilityDefinition
{
    [Header("Frost Trail")]
    [SerializeField] private Sprite[] patchFrames;
    [Tooltip("The ball drops frost only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 1.5f;
    [Tooltip("Distance between frost patches.")]
    [SerializeField] private float spacing = 0.45f;
    [SerializeField] private float patchRadius = 0.45f;
    [SerializeField] private float baseLifetime = 2.5f;
    [SerializeField] private float lifetimePerLevel = 0.5f;
    [Tooltip("How much speed a chilled enemy loses at level 1 (0.4 = 40%).")]
    [SerializeField] private float baseSlow = 0.4f;
    [SerializeField] private float slowPerLevel = 0.08f;
    [Tooltip("How long the chill lasts after an enemy leaves the frost.")]
    [SerializeField] private float chillSeconds = 1f;
    [Tooltip("Damage to an enemy standing in frost, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 4f;
    [SerializeField] private float damagePerLevel = 1.5f;
    [SerializeField] private float damageTick = 0.5f;

    [Header("Evolution: Permafrost")]
    [SerializeField] private float permafrostLifetime = 2f;
    [Tooltip("Seconds an enemy must stand in the frost before it freezes.")]
    [SerializeField] private float freezeAfter = 0.8f;
    [SerializeField] private float freezeSeconds = 1.5f;

    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Slow(int level) => Mathf.Min(0.9f, baseSlow + slowPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Slow", Slow(level) * 100f, Slow(next) * 100f, "0", "%") +
               "\n" + Change("Frost lasts", Lifetime(level), Lifetime(next), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        bool permafrost = IsEvolved(level);
        FrostTrail trail = owner.GetOrAdd<FrostTrail>();
        float lifetime = permafrost ? Lifetime(MaxLevel) * permafrostLifetime : Lifetime(level);
        trail.Configure(patchFrames, minSpeed, spacing, patchRadius, lifetime, Slow(level), chillSeconds, Damage(level), damageTick);
        trail.SetPermafrost(permafrost ? freezeAfter : 0f, freezeSeconds);
    }
}
