using UnityEngine;

/// <summary>
/// Holy: where the ball comes to rest, a circle of light appears for a few seconds. It burns
/// enemies inside it and heals the ball while the ball sits in it.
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
    [Tooltip("Damage to each enemy inside, every tick.")]
    [SerializeField] private float baseDamage = 6f;
    [SerializeField] private float damagePerLevel = 2f;
    [Tooltip("HP the ball regains every tick while inside, as long as an enemy is nearby (no healing between fights).")]
    [SerializeField] private float baseHeal = 1f;
    [SerializeField] private float healPerLevel = 0.25f;
    [SerializeField] private float tickSeconds = 0.6f;

    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float Duration(int level) => baseDuration + durationPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Heal(int level) => baseHeal + healPerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        return Change("Damage", Damage(level), Damage(level + 1), "0.#") +
               "\n" + Change("Lasts", Duration(level), Duration(level + 1), "0.0", " sec");
    }

    public override void OnBallStopped(BallAbilities owner, int level)
    {
        if (owner.Ball == null || owner.Ball.IsFrozen)
        {
            return;
        }

        owner.GetOrAdd<SanctuaryZone>().Place(owner.Body.position, circleFrames, impactFrames, Radius(level),
                                              Duration(level), Damage(level), Heal(level), tickSeconds);
    }
}
