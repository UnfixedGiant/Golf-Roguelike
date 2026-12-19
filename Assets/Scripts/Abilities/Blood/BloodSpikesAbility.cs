using System.Collections;
using UnityEngine;

/// <summary>
/// Blood: getting hurt makes a ring of blood spikes burst out of the ball.
/// Evolution, Iron Maiden: two rings, one after the other, and spikes that land heal the ball a little.
/// </summary>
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

    [Header("Evolution: Iron Maiden")]
    [SerializeField] private float secondRingDelay = 0.2f;
    [SerializeField] private float healPerHit = 1f;
    [Tooltip("Most HP one hurt can give back through spike hits.")]
    [SerializeField] private float maxHealPerHurt = 6f;

    public int Spikes(int level) => baseSpikes + spikesPerLevel * (level - 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Spikes", Spikes(level), Spikes(next)) +
               "\n" + Change("Damage", Damage(level), Damage(next));
    }

    public override void OnPlayerHurt(BallAbilities owner, int level)
    {
        if (!owner.TryUseCooldown(this, cooldown))
        {
            return;
        }

        int count = Spikes(level);
        float offset = Random.Range(0f, 360f / count); // so back-to-back bursts don't line up
        if (!IsEvolved(level))
        {
            Ring(owner, count, offset, Damage(level), null);
            return;
        }

        // Iron Maiden: hits heal the ball, up to a cap shared by both rings.
        float[] healed = { 0f };
        HealthController health = owner.Health;
        System.Action<HealthController> drink = enemy =>
        {
            if (health != null && !health.IsDead && healed[0] < maxHealPerHurt)
            {
                healed[0] += health.AddHealth(Mathf.Min(healPerHit, maxHealPerHurt - healed[0]));
            }
        };

        Ring(owner, count, offset, Damage(level), drink);
        if (owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(SecondRing(owner, count, offset + 180f / count, Damage(level), drink));
        }
    }

    private IEnumerator SecondRing(BallAbilities owner, int count, float offset, float damage, System.Action<HealthController> drink)
    {
        yield return new WaitForSeconds(secondRingDelay);
        Ring(owner, count, offset, damage, drink);
    }

    private void Ring(BallAbilities owner, int count, float offset, float damage, System.Action<HealthController> onHit)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (offset + i * 360f / count) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            StraightProjectile spike = BlessingProjectile.Spawn<StraightProjectile>(owner.Body.position + dir * 0.3f, spikeFrames);
            spike.Source = this;
            spike.Damage = damage;
            spike.Pierce = 1;
            spike.HitRadius = 0.25f;
            spike.Lifetime = range / speed;
            spike.ImpactFrames = impactFrames;
            spike.HitEffect = onHit;
            spike.Launch(dir * speed);
        }

        GameFeel.Shake(0.15f);
    }
}
