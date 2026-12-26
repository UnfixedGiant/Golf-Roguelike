using UnityEngine;

/// <summary>
/// Fire: every few seconds during a fight the ground cracks under the ball, then erupts there.
/// Evolution, Volcano: it erupts three times, each blast wider, and what it catches burns.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Eruption", fileName = "Eruption")]
public class EruptionAbility : AbilityDefinition
{
    [Header("Eruption")]
    [SerializeField] private Sprite[] crackFrames;
    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private float baseInterval = 4f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [SerializeField] private float warning = 0.8f;
    [SerializeField] private float baseRadius = 1.5f;
    [SerializeField] private float radiusPerLevel = 0.15f;
    [SerializeField] private float baseDamage = 24f;
    [SerializeField] private float damagePerLevel = 8f;
    [Tooltip("Eruptions only start while an enemy is this close.")]
    [SerializeField] private float triggerRange = 7f;

    [Header("Evolution: Volcano")]
    [Tooltip("Each blast's size, as a multiple of the level 5 radius.")]
    [SerializeField] private float[] volcanoSizes = { 1f, 1.3f, 1.6f };
    [SerializeField] private float volcanoGap = 0.5f;
    [SerializeField] private float volcanoDamage = 45f;
    [Tooltip("Burn damage per tick (EnemyStatus.BurnTick), and how long it lasts.")]
    [SerializeField] private float burnDamage = 10f;
    [SerializeField] private float burnSeconds = 3f;

    public float Interval(int level) => baseInterval - intervalPerLevel * (level - 1);
    public float Radius(int level) => baseRadius + radiusPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next)) +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0#", " sec");
    }

    public override float TickInterval(int level) => Interval(Mathf.Min(level, MaxLevel));
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        bool volcano = IsEvolved(level);
        float radius = Radius(Mathf.Min(level, MaxLevel));
        EruptionVents vents = owner.GetOrAdd<EruptionVents>();
        vents.Configure(burstFrames, volcano ? volcanoDamage : Damage(level), volcano ? burnDamage : 0f, burnSeconds);
        for (int i = 0; i < (volcano ? volcanoSizes.Length : 1); i++)
        {
            vents.Crack(owner.Body.position, crackFrames, radius * (volcano ? volcanoSizes[i] : 1f), warning + volcanoGap * i);
        }
    }
}
