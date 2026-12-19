using UnityEngine;

/// <summary>
/// Lightning: a moving ball leaves a crackling trail of static. Enemies standing in it are zapped,
/// and each zap arcs on to the enemies nearby.
/// Evolution, Live Wire: the static lasts longer, and the rolling ball itself arcs lightning into
/// enemies near it.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Static Trail", fileName = "StaticTrail")]
public class StaticTrailAbility : AbilityDefinition
{
    [Header("Static Trail")]
    [SerializeField] private Sprite[] sparkFrames;
    [SerializeField] private Sprite[] zapFrames;
    [Tooltip("The ball drops static only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 1.5f;
    [Tooltip("Distance between patches of static.")]
    [SerializeField] private float spacing = 0.45f;
    [SerializeField] private float patchRadius = 0.45f;
    [SerializeField] private float baseLifetime = 2.5f;
    [SerializeField] private float lifetimePerLevel = 0.3f;
    [Tooltip("Zap damage to an enemy standing in the static, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 4f;
    [SerializeField] private float damagePerLevel = 1f;
    [SerializeField] private float damageTick = 0.5f;
    [Tooltip("How far each arc can jump.")]
    [SerializeField] private float arcRange = 2.5f;
    [Tooltip("Arc damage as a share of the zap's (0.75 = three quarters).")]
    [SerializeField] private float arcFraction = 0.75f;

    [Header("Evolution: Live Wire")]
    [SerializeField] private float wireLifetime = 1.5f;
    [SerializeField] private float wireRange = 2.5f;
    [SerializeField] private float wireInterval = 0.25f;
    [Tooltip("The ball's own arc damage as a multiple of the trail's zap.")]
    [SerializeField] private float wireDamageMultiplier = 4f;

    // Odd levels after the first add an arc.
    public int Arcs(int level) => 1 + (level - 1) / 2;
    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next), "0.#") +
                      "\n" + Change("Static lasts", Lifetime(level), Lifetime(next), "0.0", " sec");
        if (Arcs(next) != Arcs(level))
        {
            text = Change("Arcs", Arcs(level), Arcs(next)) + "\n" + text;
        }

        return text;
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        bool wire = IsEvolved(level);
        StaticTrail trail = owner.GetOrAdd<StaticTrail>();
        float lifetime = wire ? Lifetime(MaxLevel) * wireLifetime : Lifetime(level);
        trail.Configure(sparkFrames, zapFrames, minSpeed, spacing, patchRadius, lifetime,
                        Damage(level), damageTick, Arcs(level), arcRange, arcFraction);
        trail.SetLiveWire(wire ? wireRange : 0f, wireInterval, Damage(level) * wireDamageMultiplier);
    }
}
