using UnityEngine;

/// <summary>Blood: getting hurt makes a ring of blood spikes burst out of the ball.</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Blood Spikes", fileName = "BloodSpikes")]
public class BloodSpikesAbility : AbilityDefinition
{
    [Header("Blood Spikes")]
    [SerializeField] private Sprite[] spikeFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private int baseSpikes = 6;
    [SerializeField] private int spikesPerLevel = 2;
    [SerializeField] private float baseDamage = 12f;
    [SerializeField] private float damagePerLevel = 3f;
    [SerializeField] private float range = 4f;
    [SerializeField] private float speed = 11f;
    [SerializeField] private float cooldown = 0.3f;

    public int Spikes(int level) => baseSpikes + spikesPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level)
    {
        return Change("Spikes", Spikes(level), Spikes(level + 1)) +
               "\n" + Change("Damage", Damage(level), Damage(level + 1));
    }

    public override void OnPlayerHurt(BallAbilities owner, int level)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        int count = Spikes(level);
        float offset = Random.Range(0f, 360f / count); // so back-to-back bursts don't line up
        for (int i = 0; i < count; i++)
        {
            float angle = (offset + i * 360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile spike = BlessingProjectile.Spawn<StraightProjectile>(owner.Body.position + dir * 0.3f, spikeFrames);
            spike.Damage = Damage(level);
            spike.Pierce = 1;
            spike.HitRadius = 0.25f;
            spike.Lifetime = range / speed;
            spike.ImpactFrames = impactFrames;
            spike.Launch(dir * speed);
        }

        GameFeel.Shake(0.15f);
    }
}
