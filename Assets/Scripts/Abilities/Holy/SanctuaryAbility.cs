using UnityEngine;

/// <summary>
/// Holy: every few seconds during a fight, a circle of light appears under the ball for a few
/// seconds. It burns enemies inside it and heals the ball while the ball is in one.
/// (It used to appear only where the ball came to rest; a timer makes it reliable while rolling.)
/// Evolution, Sacred Geometry: the last three circles stay, joined by beams of light that hurt enemies
/// crossing them, and the triangle they make heals the ball anywhere inside.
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

    [Header("Evolution: Sacred Geometry")]
    [Tooltip("Damage to an enemy crossing a beam, every Beam Tick seconds.")]
    [SerializeField] private float beamDamage = 18f;
    [SerializeField] private float beamTick = 0.4f;
    [Tooltip("HP the ball regains every tick anywhere inside the triangle.")]
    [SerializeField] private float triangleHeal = 4f;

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
        SanctuaryZone zone = owner.GetOrAdd<SanctuaryZone>();
        if (IsEvolved(level))
        {
            zone.SetJoined(beamDamage, beamTick, triangleHeal);
        }

        int at = Mathf.Min(level, MaxLevel); // the circles themselves stay at level 5
        zone.Place(owner.Body.position, circleFrames, impactFrames, Radius(at), Duration(at), Damage(at), Heal(at), tickSeconds);
    }
}
