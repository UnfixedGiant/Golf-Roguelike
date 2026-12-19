using UnityEngine;

/// <summary>
/// Weapon: every shot throws a boomerang at the nearest enemy (or along the shot if there is
/// none). It curves out, turns around and flies back to the ball, cutting enemies both ways.
/// Evolution, War Glaive: bigger blades that fly further, and each one caught is thrown again at
/// the nearest enemy.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Boomerang", fileName = "Boomerang")]
public class BoomerangAbility : AbilityDefinition
{
    [Header("Boomerang")]
    [SerializeField] private Sprite[] boomerangFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 9f;
    [SerializeField] private float damagePerLevel = 2f;
    [SerializeField] private float baseRange = 3.5f;
    [SerializeField] private float rangePerLevel = 0.25f;
    [SerializeField] private float throwSpeed = 11f;
    [Tooltip("Extra boomerangs fan out this many degrees apart.")]
    [SerializeField] private float spreadDegrees = 30f;
    [SerializeField] private float spin = -900f;

    [Header("Evolution: War Glaive")]
    [SerializeField] private float glaiveScale = 1.5f;
    [SerializeField] private float glaiveRange = 1.5f;
    [SerializeField] private float glaiveDamageMultiplier = 1.3f;
    [Tooltip("Times a caught glaive is thrown again.")]
    [SerializeField] private int rethrows = 1;

    // Odd levels after the first add a boomerang.
    public int Count(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Range(int level) => baseRange + rangePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next)) +
                      "\n" + Change("Range", Range(level), Range(next), "0.0#");
        if (Count(next) != Count(level))
        {
            text = Change("Boomerangs", Count(level), Count(next)) + "\n" + text;
        }

        return text;
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        Vector2 origin = owner.Body.position;
        float range = Range(level);
        HealthController target = AbilityUtil.NearestEnemy(origin, range + 2f, null, true);
        Vector2 aim = target != null ? (Vector2)target.transform.position - origin : launch;
        if (aim.sqrMagnitude < 0.0001f)
        {
            aim = Vector2.right;
        }

        bool glaive = IsEvolved(level);
        int count = Count(level);
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spreadDegrees;
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * aim.normalized;
            Throw(owner.transform, origin, dir, glaive ? Range(MaxLevel) * glaiveRange : range,
                  glaive ? Damage(level) * glaiveDamageMultiplier : Damage(level), i % 2 == 0, glaive, glaive ? rethrows : 0);
        }
    }

    private void Throw(Transform owner, Vector2 origin, Vector2 dir, float range, float damage, bool curveLeft, bool glaive,
                       int throwsLeft)
    {
        BoomerangProjectile boomerang = BlessingProjectile.Spawn<BoomerangProjectile>(origin, boomerangFrames);
        boomerang.Source = this;
        boomerang.Damage = damage;
        boomerang.HitRadius = glaive ? 0.3f * glaiveScale : 0.3f;
        if (glaive)
        {
            boomerang.transform.localScale *= glaiveScale;
        }

        boomerang.Lifetime = 4f + range * 0.3f;
        boomerang.RehitDelay = 0.35f;
        boomerang.Spin = spin;
        boomerang.ImpactFrames = impactFrames;
        if (throwsLeft > 0)
        {
            // Caught: thrown straight back out at the nearest enemy, if there is one.
            boomerang.OnCaught = at =>
            {
                HealthController target = AbilityUtil.NearestEnemy(at, range + 2f, null, true);
                if (target != null && owner != null)
                {
                    Throw(owner, at, (Vector2)target.transform.position - at, range, damage, !curveLeft, true, throwsLeft - 1);
                }
            };
        }

        boomerang.Throw(owner, dir, range, throwSpeed, curveLeft);
    }
}
