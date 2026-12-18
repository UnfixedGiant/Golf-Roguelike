using UnityEngine;

/// <summary>Winter: a fast ball leaves a trail of frost that slows enemies walking through it.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Frost Trail", fileName = "FrostTrail")]
public class FrostTrailAbility : AbilityDefinition
{
    [Header("Frost Trail")]
    [SerializeField] private Sprite[] patchFrames;
    [Tooltip("The ball drops frost only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 2.5f;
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

    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Slow(int level) => Mathf.Min(0.9f, baseSlow + slowPerLevel * (level - 1));

    protected override string UpgradeText(int level)
    {
        return Change("Slow", Slow(level) * 100f, Slow(level + 1) * 100f, "0", "%") +
               "\n" + Change("Frost lasts", Lifetime(level), Lifetime(level + 1), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<FrostTrail>().Configure(patchFrames, minSpeed, spacing, patchRadius,
                                               Lifetime(level), Slow(level), chillSeconds);
    }
}
