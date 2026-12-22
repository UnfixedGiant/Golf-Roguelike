using UnityEngine;

/// <summary>
/// Lightning: two nodes circle the ball with a beam crackling between them, straight through the ball.
/// Anything the beam sweeps over is shocked. Infernal Spinner's counterpart: longer reach, but the
/// beam comes round slowly.
/// Evolution, Arc Ring: four nodes, with the beams closing a square round the ball.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Tesla Coil", fileName = "TeslaCoil")]
public class TeslaCoilAbility : AbilityDefinition
{
    [Header("Tesla Coil")]
    [SerializeField] private Sprite[] nodeFrames;
    [SerializeField] private Sprite[] impactFrames;
    [Tooltip("Damage per second to an enemy that stays in a beam.")]
    [SerializeField] private float baseDps = 20f;
    [SerializeField] private float dpsPerLevel = 10f;
    [SerializeField] private float baseRadius = 1.4f;
    [SerializeField] private float radiusPerLevel = 0.1f;
    [SerializeField] private float degreesPerSecond = 120f;
    [SerializeField] private float beamHalfWidth = 0.15f;

    [Header("Evolution: Arc Ring")]
    [SerializeField] private int ringNodes = 4;
    [SerializeField] private float ringDps = 90f;

    public float Dps(int level) => IsEvolved(level) ? ringDps : baseDps + dpsPerLevel * (level - 1);
    public float Radius(int level) => baseRadius + radiusPerLevel * (Mathf.Min(level, MaxLevel) - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Dps(level), Dps(next), "0", "/sec") +
               "\n" + Change("Radius", Radius(level), Radius(next), "0.0");
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        TeslaCoil coil = owner.GetOrAdd<TeslaCoil>();
        coil.Configure(nodeFrames, impactFrames, IsEvolved(level) ? ringNodes : 2, Dps(level) * OrbitRing.RehitDelay,
                       Radius(level), degreesPerSecond, 0f);
        coil.SetBeams(beamHalfWidth);
    }
}
