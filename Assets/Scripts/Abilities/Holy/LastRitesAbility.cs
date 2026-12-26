using System.Collections;
using UnityEngine;

/// <summary>
/// Holy: a slain enemy's soul flies at another enemy, waiting a moment for one to come into sight.
/// Evolution, Ascension: two souls a kill, and each hit heals the ball.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Last Rites", fileName = "LastRites")]
public class LastRitesAbility : AbilityDefinition
{
    [Header("Last Rites")]
    [SerializeField] private Sprite[] soulFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 25f;
    [SerializeField] private float damagePerLevel = 10f;
    [SerializeField] private float range = 8f;
    [SerializeField] private float waitSeconds = 3f;
    [SerializeField] private float speed = 9f;
    [Tooltip("Degrees per second a soul can turn.")]
    [SerializeField] private float turnRate = 540f;

    [Header("Evolution: Ascension")]
    [SerializeField] private float ascensionDamage = 90f;
    [SerializeField] private float ascensionHeal = 1f;

    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Damage(level), Damage(next));
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (enemy == null || owner.Ball == null || owner.Ball.IsFrozen || !owner.isActiveAndEnabled)
        {
            return;
        }

        bool ascension = IsEvolved(level);
        for (int i = 0; i < (ascension ? 2 : 1); i++)
        {
            // Two souls peel apart, one to each side.
            float side = ascension ? (i == 0 ? 60f : -60f) : 30f;
            owner.StartCoroutine(Soul(owner, enemy.transform.position, level, side));
        }
    }

    private IEnumerator Soul(BallAbilities owner, Vector2 at, int level, float side)
    {
        // A new hole (or any other teleport) drops a soul still waiting.
        bool lost = false;
        System.Action<Vector2, Vector2> moved = (from, to) => lost = true;
        owner.Ball.OnTeleported += moved;

        SpriteRenderer waiting = SpriteAnim.NewSprite("Soul", null, AbilityUtil.FxSortingLayer, 4);
        waiting.transform.position = at;
        waiting.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;

        HealthController target = null;
        for (float time = 0f; target == null && time < waitSeconds && !lost && !owner.Ball.IsFrozen; time += Time.deltaTime)
        {
            waiting.Loop(soulFrames, Time.time, 10f);
            yield return null; // first, so the kill that freed it is over before it strikes
            target = AbilityUtil.NearestEnemy(at, range, null, true);
        }

        owner.Ball.OnTeleported -= moved;
        Destroy(waiting.gameObject);
        if (target == null || lost || owner.Ball.IsFrozen)
        {
            yield break;
        }

        bool ascension = IsEvolved(level);
        Vector2 way = Quaternion.Euler(0f, 0f, side) * ((Vector2)target.transform.position - at);
        HomingProjectile soul = BlessingProjectile.Spawn<HomingProjectile>(at, soulFrames, 10f).Launch(way, speed, turnRate, target);
        soul.Source = this;
        soul.Damage = ascension ? ascensionDamage : Damage(level);
        soul.HitRadius = 0.3f;
        soul.Lifetime = 3f;
        soul.Pierce = 1;
        soul.ImpactFrames = impactFrames;
        if (ascension)
        {
            soul.HitEffect = _ => Heal(owner);
        }
    }

    private void Heal(BallAbilities owner)
    {
        if (owner != null && !owner.Health.IsDead && !owner.Ball.IsFrozen)
        {
            owner.Health.AddHealth(ascensionHeal);
        }
    }
}
