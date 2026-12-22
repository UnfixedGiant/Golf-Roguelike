using UnityEngine;

/// <summary>
/// Holy: a small spirit follows the ball and shoots an arrow of light at the nearest enemy it can see,
/// whether the ball is rolling or resting.
/// Evolution, Seraph: three spirits, whose arrows pierce.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Guardian Angel", fileName = "GuardianAngel")]
public class GuardianAngelAbility : AbilityDefinition
{
    [Header("Guardian Angel")]
    [SerializeField] private Sprite[] spiritFrames;
    [SerializeField] private Sprite[] arrowFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 12f;
    [SerializeField] private float damagePerLevel = 4.5f;
    [SerializeField] private float baseInterval = 1.2f;
    [SerializeField] private float intervalPerLevel = 0.125f;
    [SerializeField] private float range = 7f;
    [SerializeField] private float speed = 14f;

    [Header("Evolution: Seraph")]
    [SerializeField] private int seraphSpirits = 3;
    [Tooltip("Enemies each arrow cuts through before it breaks.")]
    [SerializeField] private int seraphPierce = 2;

    // Seraph keeps level 5's damage and pace: the extra spirits and piercing are the upgrade.
    public float Damage(int level) => baseDamage + damagePerLevel * (Mathf.Min(level, MaxLevel) - 1);
    public float Interval(int level) => baseInterval - intervalPerLevel * (Mathf.Min(level, MaxLevel) - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next), "0.#") +
               "\n" + Change("Every", Interval(level), Interval(next), "0.0", " sec");
    }

    public override float TickInterval(int level) => Interval(level);
    public override float TickRange(int level) => range;

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<GuardianSpirits>().Configure(spiritFrames, IsEvolved(level) ? seraphSpirits : 1);
    }

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 ball = owner.Body.position;
        GuardianSpirits spirits = owner.GetOrAdd<GuardianSpirits>();
        for (int i = 0; i < spirits.Count; i++)
        {
            // A spirit can hang over a wall the ball is resting against: then the ball's own view is used.
            Vector2 from = spirits.Position(i);
            if (!AbilityUtil.HasLineOfSight(ball, from) || !AbilityUtil.CanSee(from, nearest))
            {
                from = ball;
            }

            StraightProjectile arrow = BlessingProjectile.Spawn<StraightProjectile>(from, arrowFrames);
            arrow.Damage = Damage(level);
            arrow.Lifetime = (range + 1f) / speed;
            arrow.Pierce = IsEvolved(level) ? seraphPierce : 1;
            arrow.ImpactFrames = impactFrames;
            arrow.Launch(((Vector2)nearest.transform.position - from).normalized * speed);
        }
    }
}
