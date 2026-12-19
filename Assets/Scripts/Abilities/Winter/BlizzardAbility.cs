using UnityEngine;

/// <summary>
/// Winter: every few seconds during a fight, a snowstorm swirls up under the ball for a few
/// seconds. Enemies caught in it are slowed hard and take damage.
/// Evolution, Whiteout: bigger storms that travel with the ball.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Blizzard", fileName = "Blizzard")]
public class BlizzardAbility : AbilityDefinition
{
    [Header("Blizzard")]
    [SerializeField] private Sprite[] stormFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseRadius = 1.7f;
    [SerializeField] private float radiusPerLevel = 0.15f;
    [SerializeField] private float baseDuration = 3.5f;
    [SerializeField] private float durationPerLevel = 0.5f;
    [Tooltip("Seconds between storms.")]
    [SerializeField] private float interval = 3.5f;
    [Tooltip("Damage to each enemy inside, every tick.")]
    [SerializeField] private float baseDamage = 5f;
    [SerializeField] private float damagePerLevel = 1.5f;
    [SerializeField] private float tickSeconds = 0.5f;
    [Tooltip("How much speed an enemy inside loses at level 1 (0.5 = 50%).")]
    [SerializeField] private float baseSlow = 0.5f;
    [SerializeField] private float slowPerLevel = 0.06f;
    [Tooltip("How long the chill lasts after an enemy leaves the storm.")]
    [SerializeField] private float chillSeconds = 0.8f;
    [Tooltip("Storms only form while an enemy is this close.")]
    [SerializeField] private float triggerRange = 8f;

    [Header("Evolution: Whiteout")]
    [SerializeField] private float whiteoutRadius = 1.6f;
    [Tooltip("Storm damage as a multiple of the level-based damage (the storm rides with the ball, so enemies spend less time in it).")]
    [SerializeField] private float whiteoutDamageMultiplier = 1.5f;

    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float Duration(int level) => baseDuration + durationPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Slow(int level) => Mathf.Min(0.9f, baseSlow + slowPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Slow", Slow(level) * 100f, Slow(next) * 100f, "0", "%") +
               "\n" + Change("Lasts", Duration(level), Duration(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => interval;
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        bool whiteout = IsEvolved(level);
        BlizzardZone zone = owner.GetOrAdd<BlizzardZone>();
        zone.FollowBall = whiteout;
        zone.Place(owner.Body.position, stormFrames, impactFrames, whiteout ? Radius(MaxLevel) * whiteoutRadius : Radius(level),
                   Duration(level), whiteout ? Damage(level) * whiteoutDamageMultiplier : Damage(level), tickSeconds,
                   Slow(level), chillSeconds);
    }
}
