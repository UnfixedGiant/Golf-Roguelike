using UnityEngine;

/// <summary>
/// Blood: every kill sends a drop of blood back to the ball that heals it.
/// Evolution, Blood Feast: bigger drops, and blood the ball has no room for bursts out of it as spikes.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Bloodthirst", fileName = "Bloodthirst")]
public class BloodthirstAbility : AbilityDefinition
{
    [Header("Bloodthirst")]
    [SerializeField] private Sprite[] orbFrames;
    [SerializeField] private float baseHeal = 5f;
    [SerializeField] private float healPerLevel = 1.5f;

    [Header("Evolution: Blood Feast")]
    [SerializeField] private float feastHealMultiplier = 1.5f;
    [SerializeField] private Sprite[] spikeFrames;
    [SerializeField] private Sprite[] spikeImpactFrames;
    [SerializeField] private int spikes = 6;
    [SerializeField] private float spikeDamage = 14f;
    [SerializeField] private float spikeRange = 3.5f;
    [SerializeField] private float spikeSpeed = 11f;

    public float Heal(int level) => baseHeal + healPerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Heal per kill", Heal(level), Heal(next), "0.#", " HP");
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (owner.Health == null || owner.Ball == null || owner.Ball.IsFrozen)
        {
            return;
        }

        if (!IsEvolved(level))
        {
            BloodOrb.Spawn(enemy.transform.position, owner.transform, owner.Health, Heal(level), orbFrames);
            return;
        }

        BloodOrb orb = BloodOrb.Spawn(enemy.transform.position, owner.transform, owner.Health,
                                      Heal(MaxLevel) * feastHealMultiplier, orbFrames);
        orb.OnOverflow = (at, extra) => Spikes(at);
    }

    private void Spikes(Vector2 at)
    {
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < spikes; i++)
        {
            float angle = (offset + i * 360f / spikes) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile spike = BlessingProjectile.Spawn<StraightProjectile>(at + dir * 0.3f, spikeFrames);
            spike.Source = this;
            spike.Damage = spikeDamage;
            spike.Pierce = 1;
            spike.HitRadius = 0.25f;
            spike.Lifetime = spikeRange / spikeSpeed;
            spike.ImpactFrames = spikeImpactFrames;
            spike.Launch(dir * spikeSpeed);
        }
    }
}
