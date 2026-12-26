using UnityEngine;

/// <summary>
/// Holy: a moving ball leaves patches of light that hurt enemies standing in them.
/// Evolution, Promised Land: the path lasts longer, and rolling back over it heals the ball.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Pilgrim's Path", fileName = "PilgrimsPath")]
public class PilgrimsPathAbility : AbilityDefinition
{
    [Header("Pilgrim's Path")]
    [SerializeField] private Sprite[] lightFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("The ball drops light only while moving at least this fast.")]
    [SerializeField] private float minSpeed = 1.5f;
    [Tooltip("Distance between patches.")]
    [SerializeField] private float spacing = 0.45f;
    [SerializeField] private float patchRadius = 0.45f;
    [SerializeField] private float baseLifetime = 2f;
    [SerializeField] private float lifetimePerLevel = 0.4f;
    [Tooltip("Damage to an enemy standing in the light, every Damage Tick seconds.")]
    [SerializeField] private float baseDamage = 8f;
    [SerializeField] private float damagePerLevel = 3.5f;
    [SerializeField] private float damageTick = 1.2f;

    [Header("Evolution: Promised Land")]
    [SerializeField] private float promisedLifetime = 7f;
    [Tooltip("HP per heal, and the most HP one shot can give back.")]
    [SerializeField] private float heal = 1f;
    [SerializeField] private float healPerShot = 10f;

    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Light lasts", Lifetime(level), Lifetime(next), "0.0", " sec");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        bool promised = IsEvolved(level);
        owner.GetOrAdd<PilgrimTrail>().Configure(lightFrames, impactFrames, minSpeed, spacing, patchRadius,
            promised ? promisedLifetime : Lifetime(level), Damage(level), damageTick, promised ? heal : 0f, healPerShot);
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch) => owner.GetOrAdd<PilgrimTrail>().NewShot();
}
