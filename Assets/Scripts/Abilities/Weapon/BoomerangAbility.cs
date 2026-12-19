using UnityEngine;

/// <summary>
/// Weapon: every shot throws a boomerang at the nearest enemy (or along the shot if there is
/// none). It curves out, turns around and flies back to the ball, cutting enemies both ways.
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

    // Odd levels after the first add a boomerang.
    public int Count(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Range(int level) => baseRange + rangePerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        string text = Change("Damage", Damage(level), Damage(level + 1)) +
                      "\n" + Change("Range", Range(level), Range(level + 1), "0.0#");
        if (Count(level + 1) != Count(level))
        {
            text = Change("Boomerangs", Count(level), Count(level + 1)) + "\n" + text;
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

        int count = Count(level);
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spreadDegrees;
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * aim.normalized;
            BoomerangProjectile boomerang = BlessingProjectile.Spawn<BoomerangProjectile>(origin, boomerangFrames);
            boomerang.Damage = Damage(level);
            boomerang.HitRadius = 0.3f;
            boomerang.Lifetime = 4f;
            boomerang.RehitDelay = 0.35f;
            boomerang.Spin = spin;
            boomerang.ImpactFrames = impactFrames;
            boomerang.Throw(owner.transform, dir, range, throwSpeed, i % 2 == 0);
        }
    }
}
