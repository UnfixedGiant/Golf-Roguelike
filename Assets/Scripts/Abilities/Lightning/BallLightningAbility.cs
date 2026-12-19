using UnityEngine;

/// <summary>
/// Lightning: every few seconds during a fight a slow orb of lightning drifts out of the ball
/// towards the enemies, zapping everything near it as it goes.
/// Evolution, Plasma Swarm: three orbs at a time, each zapping one more enemy for longer.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Ball Lightning", fileName = "BallLightning")]
public class BallLightningAbility : AbilityDefinition
{
    [Header("Ball Lightning")]
    [SerializeField] private Sprite[] orbFrames;
    [SerializeField] private Sprite[] zapFrames;
    [Tooltip("Damage per zap at level 1.")]
    [SerializeField] private float baseDamage = 9f;
    [SerializeField] private float damagePerLevel = 2.5f;
    [SerializeField] private float baseInterval = 3.5f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [SerializeField] private float baseLifetime = 3f;
    [SerializeField] private float lifetimePerLevel = 0.3f;
    [Tooltip("Orbs are only released while an enemy is this close.")]
    [SerializeField] private float triggerRange = 7f;
    [SerializeField] private float zapRadius = 2.2f;
    [SerializeField] private float zapInterval = 0.4f;
    [SerializeField] private float driftSpeed = 3f;
    [SerializeField] private float turnDegreesPerSecond = 140f;

    [Header("Evolution: Plasma Swarm")]
    [SerializeField] private int swarmOrbs = 2;
    [SerializeField] private float swarmSpreadDegrees = 50f;
    [SerializeField] private int swarmExtraTargets = 0;

    // Odd levels after the first let each zap hit one more enemy.
    public int Targets(int level) => 2 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));
    public float Lifetime(int level) => baseLifetime + lifetimePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage",Damage(level), Damage(next), "0.#") +
                      "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
        if (Targets(next) != Targets(level))
        {
            text = Change("Targets", Targets(level), Targets(next)) + "\n" + text;
        }

        return text;
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => triggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 origin = owner.Body.position;
        Vector2 dir = (Vector2)nearest.transform.position - origin;
        if (dir.sqrMagnitude < 0.0001f)
        {
            dir = Vector2.right;
        }

        dir = dir.normalized;
        bool swarm = IsEvolved(level);
        int count = swarm ? swarmOrbs : 1;
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * swarmSpreadDegrees;
            Vector2 heading = Quaternion.Euler(0f, 0f, angle) * dir;
            BallLightningProjectile orb = BlessingProjectile.Spawn<BallLightningProjectile>(origin + heading * 0.3f, orbFrames, 10f);
            orb.Lifetime = Lifetime(level);
            orb.Spin = 0f;
            orb.ZapRadius = zapRadius;
            orb.ZapDamage = Damage(level);
            orb.ZapInterval = zapInterval;
            orb.ZapTargets = Targets(level) + (swarm ? swarmExtraTargets : 0);
            orb.ZapFrames = zapFrames;
            orb.Launch(heading, driftSpeed, turnDegreesPerSecond);
        }
    }
}
