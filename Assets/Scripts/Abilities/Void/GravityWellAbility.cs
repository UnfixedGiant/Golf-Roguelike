using UnityEngine;

/// <summary>
/// Void: every few seconds during a fight a well opens under the ball. It drags enemies in, then collapses,
/// hurting and marking everything inside.
/// Evolution, Singularity: a huge, longer well that leaves a smaller one behind when it collapses.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Gravity Well", fileName = "GravityWell")]
public class GravityWellAbility : AbilityDefinition
{
    [Header("Gravity Well")]
    [SerializeField] private Sprite[] wellFrames;
    [SerializeField] private Sprite[] collapseFrames;
    [SerializeField] private Sprite[] sigilFrames;
    [SerializeField] private float baseInterval = 4f;
    [SerializeField] private float intervalPerLevel = 0.375f;
    [SerializeField] private float baseRadius = 2f;
    [SerializeField] private float radiusPerLevel = 0.25f;
    [Tooltip("Damage to each enemy inside when the well collapses.")]
    [SerializeField] private float baseDamage = 20f;
    [SerializeField] private float damagePerLevel = 7f;
    [SerializeField] private float pullSeconds = 1.5f;
    [Tooltip("How fast enemies are dragged in, in units per second.")]
    [SerializeField] private float pullSpeed = 3f;
    [Tooltip("Wells only open while an enemy is this close.")]
    [SerializeField] private float triggerRange = 5f;

    [Header("Evolution: Singularity")]
    [SerializeField] private float singularityRadius = 4f;
    [SerializeField] private float singularitySeconds = 3f;
    [SerializeField] private float singularityDamage = 100f;
    [Tooltip("The well left behind: its size and damage as a share of the big one's. It lasts Pull Seconds.")]
    [SerializeField] private float remnantShare = 0.5f;

    public float Interval(int level) => baseInterval - intervalPerLevel * (Mathf.Min(level, MaxLevel) - 1);
    public float Radius(int level) => IsEvolved(level) ? singularityRadius : baseRadius + radiusPerLevel * (level - 1);
    public float Damage(int level) => IsEvolved(level) ? singularityDamage : baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Radius", Radius(level), Radius(next), "0.0#") +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        bool singularity = IsEvolved(level);
        GravityWells wells = owner.GetOrAdd<GravityWells>();
        wells.Configure(wellFrames, collapseFrames, sigilFrames, pullSpeed, Damage(level),
                        singularity ? remnantShare : 0f, pullSeconds);
        wells.Open(owner.Body.position, Radius(level), singularity ? singularitySeconds : pullSeconds);
    }
}
