using UnityEngine;

/// <summary>
/// Weapon: every shot throws a boomerang at the nearest enemy (or along the shot if there is
/// none). It curves out, turns around and flies back to the ball, cutting enemies both ways.
/// Evolution, War Glaive: big glaives that stick in the first wall they hit and spin there. The next shot
/// recalls them through everything between, and throws new ones.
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
    [SerializeField] private float glaiveSpeed = 16f;
    [SerializeField] private float glaiveDamage = 42f;
    [Tooltip("Seconds a glaive stays stuck in a wall if no shot recalls it.")]
    [SerializeField] private float glaiveSeconds = 20f;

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
        HealthController target = AbilityUtil.NearestEnemy(origin, Range(level) + 2f, null, true);
        Vector2 aim = target != null ? (Vector2)target.transform.position - origin : launch;
        if (aim.sqrMagnitude < 0.0001f)
        {
            aim = Vector2.right;
        }

        if (IsEvolved(level))
        {
            foreach (GlaiveProjectile thrown in FindObjectsByType<GlaiveProjectile>(FindObjectsSortMode.None))
            {
                thrown.Recall();
            }
        }

        Volley(owner, level, aim);
    }

    /// <summary>Backwards, as the shot has just thrown one of its own.</summary>
    public override void SetOff(BallAbilities owner, int level, Vector2 launch) => Volley(owner, level, -launch);

    private void Volley(BallAbilities owner, int level, Vector2 aim)
    {
        Vector2 origin = owner.Body.position;
        int count = Count(level);
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * spreadDegrees;
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * aim.normalized;
            if (IsEvolved(level))
            {
                ThrowGlaive(owner.transform, origin, dir);
            }
            else
            {
                Throw(owner.transform, origin, dir, Range(level), Damage(level), i % 2 == 0);
            }
        }
    }

    private void ThrowGlaive(Transform owner, Vector2 origin, Vector2 dir)
    {
        GlaiveProjectile thrown = BlessingProjectile.Spawn<GlaiveProjectile>(origin, boomerangFrames);
        thrown.transform.localScale *= glaiveScale;
        thrown.Damage = glaiveDamage;
        thrown.HitRadius = 0.3f * glaiveScale;
        thrown.Lifetime = glaiveSeconds;
        thrown.Spin = spin;
        thrown.ImpactFrames = impactFrames;
        thrown.Throw(owner, dir, glaiveSpeed);
    }

    private void Throw(Transform owner, Vector2 origin, Vector2 dir, float range, float damage, bool curveLeft)
    {
        BoomerangProjectile boomerang = BlessingProjectile.Spawn<BoomerangProjectile>(origin, boomerangFrames);
        boomerang.Damage = damage;
        boomerang.HitRadius = 0.3f;
        boomerang.Lifetime = 4f + range * 0.3f;
        boomerang.RehitDelay = 0.35f;
        boomerang.Spin = spin;
        boomerang.ImpactFrames = impactFrames;
        boomerang.Throw(owner, dir, range, throwSpeed, curveLeft);
    }
}
