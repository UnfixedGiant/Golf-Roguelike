using UnityEngine;

/// <summary>Winter: ice crystals circle the ball, cutting and chilling the enemies they touch.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Frost Orbit", fileName = "FrostOrbit")]
public class FrostOrbitAbility : AbilityDefinition
{
    [Header("Frost Orbit")]
    [SerializeField] private Sprite[] crystalFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("Damage per touch at level 1; odd levels after that add Damage Step.")]
    [SerializeField] private float baseDamage = 6f;
    [SerializeField] private float damageStep = 2f;
    [SerializeField] private float orbitRadius = 1.05f;
    [SerializeField] private float degreesPerSecond = 180f;
    [Tooltip("How close a crystal must pass to touch an enemy.")]
    [SerializeField] private float hitRadius = 0.28f;
    [Tooltip("How much speed a touched enemy loses at level 1 (0.35 = 35%).")]
    [SerializeField] private float baseSlow = 0.35f;
    [SerializeField] private float slowPerLevel = 0.06f;
    [SerializeField] private float chillSeconds = 1.5f;

    // Levels alternate like Infernal Spinner: even levels add a crystal, odd levels add damage.
    public int CrystalCount(int level) => 1 + level / 2;
    public float Damage(int level) => baseDamage + damageStep * ((level - 1) / 2);
    public float Slow(int level) => Mathf.Min(0.9f, baseSlow + slowPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        string first = CrystalCount(next) != CrystalCount(level)
            ? Change("Crystals", CrystalCount(level), CrystalCount(next))
            : Change("Damage", Damage(level), Damage(next));
        return first + "\n" + Change("Slow", Slow(level) * 100f, Slow(next) * 100f, "0", "%");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        FrostOrbit orbit = owner.GetOrAdd<FrostOrbit>();
        orbit.SetChill(Slow(level), chillSeconds);
        orbit.Configure(crystalFrames, impactFrames, CrystalCount(level), Damage(level), orbitRadius,
                        degreesPerSecond, hitRadius);
    }
}
