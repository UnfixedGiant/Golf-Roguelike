using UnityEngine;

/// <summary>
/// Weapon: a hard wall hit flings a fan of shurikens back off the wall. They ricochet off walls,
/// so bank shots fill a room with blades.
/// Evolution, Shuriken Storm: a wide spray of shurikens that ricochet three times and pierce more.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Shuriken", fileName = "Shuriken")]
public class ShurikenAbility : AbilityDefinition
{
    [Header("Shuriken")]
    [SerializeField] private Sprite[] shurikenFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 8f;
    [SerializeField] private float damagePerLevel = 2f;
    [SerializeField] private float minImpactSpeed = 2.5f;
    [SerializeField] private float speed = 10f;
    [SerializeField] private float lifetime = 1.4f;
    [SerializeField] private float fanDegrees = 35f;
    [SerializeField] private float cooldown = 0.25f;

    [Header("Evolution: Shuriken Storm")]
    [SerializeField] private int stormShurikens = 7;
    [SerializeField] private int stormRicochets = 3;
    [SerializeField] private float stormFanDegrees = 24f;
    [SerializeField] private int stormPierce = 4;
    [SerializeField] private float stormLifetime = 3f;

    // Odd levels after the first add a shuriken and a ricochet.
    public int Count(int level) => 2 + (level - 1) / 2;
    public int Bounces(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next));
        if (Count(next) != Count(level))
        {
            text = Change("Shurikens", Count(level), Count(next)) +
                   "\n" + Change("Ricochets", Bounces(level), Bounces(next)) + "\n" + text;
        }

        return text;
    }

    public override void OnWallHit(BallAbilities owner, int level, Vector2 point, float impactSpeed)
    {
        if (impactSpeed < minImpactSpeed || !owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        // The ball's centre sits off the wall along its normal, so this points back into the room.
        Vector2 outwards = owner.Body.position - point;
        if (outwards.sqrMagnitude < 0.0001f)
        {
            outwards = -owner.Body.velocity;
        }

        bool storm = IsEvolved(level);
        int count = storm ? stormShurikens : Count(level);
        float fan = storm ? stormFanDegrees : fanDegrees;
        for (int i = 0; i < count; i++)
        {
            float angle = (i - (count - 1) * 0.5f) * fan;
            Vector2 dir = Quaternion.Euler(0f, 0f, angle) * outwards.normalized;
            StraightProjectile star = BlessingProjectile.Spawn<StraightProjectile>(point + dir * 0.25f, shurikenFrames, 16f);
            star.Damage = Damage(level);
            star.HitRadius = 0.25f;
            star.Lifetime = storm ? stormLifetime : lifetime;
            star.Pierce = storm ? stormPierce : 2;
            star.Bounces = storm ? stormRicochets : Bounces(level);
            star.Spin = 720f;
            star.ImpactFrames = impactFrames;
            star.Launch(dir * speed);
        }
    }
}
