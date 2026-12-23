using UnityEngine;

/// <summary>
/// Weapon: a fast ball scatters caltrops behind it. Enemies on them are hurt and slowed.
/// Evolution, Bed of Nails: caltrops stay down until the room is cleared, and hurt twice as often.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Caltrops", fileName = "Caltrops")]
public class CaltropsAbility : AbilityDefinition
{
    [Header("Caltrops")]
    [SerializeField] private Sprite[] caltropFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("The ball drops caltrops only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 3f;
    [Tooltip("Distance between caltrops.")]
    [SerializeField] private float baseSpacing = 0.6f;
    [SerializeField] private float spacingPerLevel = 0.0625f;
    [Tooltip("How far from the ball's path a caltrop can land.")]
    [SerializeField] private float scatter = 0.2f;
    [SerializeField] private float touchRadius = 0.25f;
    [SerializeField] private float drawScale = 0.6f;
    [SerializeField] private float baseLifetime = 4f;
    [SerializeField] private float lifetimePerLevel = 0.75f;
    [Tooltip("Damage to an enemy on a caltrop, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 10f;
    [SerializeField] private float damagePerLevel = 4f;
    [SerializeField] private float damageTick = 1f;
    [Tooltip("How much speed a hurt enemy loses (0.3 = 30%), and for how long.")]
    [SerializeField] private float slow = 0.3f;
    [SerializeField] private float slowSeconds = 1f;
    [Tooltip("Most caltrops on the ground at level 1; the oldest goes first.")]
    [SerializeField] private int baseLimit = 20;
    [SerializeField] private int limitPerLevel = 5;

    [Header("Evolution: Bed of Nails")]
    [SerializeField] private int nailsLimit = 80;
    [SerializeField] private float nailsDamageTick = 0.5f;

    // Bed of Nails keeps level 5's damage and spacing: staying down and hurting twice as often are the upgrade.
    private int Steps(int level) => Mathf.Min(level, MaxLevel) - 1;
    public float Spacing(int level) => baseSpacing - spacingPerLevel * Steps(level);
    public float Lifetime(int level) => IsEvolved(level) ? Mathf.Infinity : baseLifetime + lifetimePerLevel * Steps(level);
    public float Damage(int level) => baseDamage + damagePerLevel * Steps(level);
    public int Limit(int level) => IsEvolved(level) ? nailsLimit : baseLimit + limitPerLevel * Steps(level);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Caltrops", Limit(level), Limit(next)) +
               "\n" + Change("They last", Lifetime(level), Lifetime(next), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        CaltropTrail trail = owner.GetOrAdd<CaltropTrail>();
        trail.PatchScale = drawScale;
        trail.Configure(caltropFrames, impactFrames, minSpeed, Spacing(level), touchRadius, Lifetime(level),
                        Damage(level), IsEvolved(level) ? nailsDamageTick : damageTick, scatter, Limit(level), slow, slowSeconds);
    }

    public override void SetOff(BallAbilities owner, int level, Vector2 launch) => owner.GetOrAdd<CaltropTrail>().ScatterRing();
}
