using UnityEngine;

/// <summary>
/// Holy: every few seconds during a fight, a circle of light appears under the ball for a few
/// seconds. It burns enemies inside it and heals the ball while the ball is in one.
/// (It used to appear only where the ball came to rest; a timer makes it reliable while rolling.)
/// Evolution, Hallowed Ground: bigger circles that heal more and end in a burst of holy light.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Sanctuary", fileName = "Sanctuary")]
public class SanctuaryAbility : AbilityDefinition
{
    [Header("Sanctuary")]
    [SerializeField] private Sprite[] circleFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseRadius = 1.5f;
    [SerializeField] private float radiusPerLevel = 0.15f;
    [SerializeField] private float baseDuration = 4f;
    [SerializeField] private float durationPerLevel = 0.5f;
    [Tooltip("Seconds between circles.")]
    [SerializeField] private float interval = 3f;
    [Tooltip("Damage to each enemy inside, every tick.")]
    [SerializeField] private float baseDamage = 8f;
    [SerializeField] private float damagePerLevel = 2f;
    [Tooltip("HP the ball regains every tick while inside a circle (only during a fight).")]
    [SerializeField] private float baseHeal = 1f;
    [SerializeField] private float healPerLevel = 0.25f;
    [SerializeField] private float tickSeconds = 0.6f;
    [Tooltip("Circles only appear while an enemy is this close.")]
    [SerializeField] private float triggerRange = 8f;

    [Header("Evolution: Hallowed Ground")]
    [SerializeField] private float hallowedRadius = 1.3f;
    [SerializeField] private float hallowedHealMultiplier = 2f;
    [Tooltip("The closing burst's damage as a multiple of a tick's.")]
    [SerializeField] private float finaleMultiplier = 2f;
    [SerializeField] private Sprite[] finaleFrames;

    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float Duration(int level) => baseDuration + durationPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Heal(int level) => baseHeal + healPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Lasts", Duration(level), Duration(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => interval;
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        bool hallowed = IsEvolved(level);
        SanctuaryZone zone = owner.GetOrAdd<SanctuaryZone>();
        zone.SetFinale(hallowed ? Damage(level) * finaleMultiplier : 0f, finaleFrames);
        zone.Place(owner.Body.position, circleFrames, impactFrames,
                   hallowed ? Radius(MaxLevel) * hallowedRadius : Radius(level), Duration(level), Damage(level),
                   hallowed ? Heal(MaxLevel) * hallowedHealMultiplier : Heal(level), tickSeconds);
    }
}
