using UnityEngine;

/// <summary>
/// Winter: a moving ball leaves a trail of frost that slows and hurts enemies walking through it.
/// Evolution, Black Ice: the trail becomes real ice. Enemies on it slide out of control and are hurt when
/// they crash into walls or each other, and the ball rolls further on it too.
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

    [Header("Evolution: Black Ice")]
    [SerializeField] private Sprite[] iceFrames;
    [SerializeField] private Sprite[] crashFrames;
    [Tooltip("Ice lasts this many times as long as level 5 frost.")]
    [SerializeField] private float iceLifetime = 2f;
    [Tooltip("The ball's rolling drag on ice it laid earlier (0.35 = about a third).")]
    [SerializeField, Range(0.05f, 1f)] private float iceDrag = 0.35f;
    [Tooltip("How far an enemy skids, and for how long.")]
    [SerializeField] private float skidDistance = 3f;
    [SerializeField] private float skidSeconds = 0.5f;
    [Tooltip("Damage to an enemy that crashes, and to the one it crashes into.")]
    [SerializeField] private float crashDamage = 45f;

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
        bool ice = IsEvolved(level);
        FrostTrail trail = owner.GetOrAdd<FrostTrail>();
        if (ice)
        {
            trail.SetIce(iceDrag, skidDistance, skidSeconds, crashDamage, crashFrames);
        }

        trail.Configure(ice ? iceFrames : patchFrames, minSpeed, spacing, patchRadius,
                        ice ? Lifetime(MaxLevel) * iceLifetime : Lifetime(level), Slow(level), chillSeconds, Damage(level), damageTick);
    }
}
