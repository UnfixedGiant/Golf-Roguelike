using System.Collections;
using UnityEngine;

/// <summary>
/// Void: an enemy the player kills leaves a vortex that drags the others in, hurting and marking them. Its
/// kills leave vortexes too.
/// Evolution, Event Horizon: vortexes that touch merge into a bigger, longer one, which bursts as it ends.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Black Hole", fileName = "BlackHole")]
public class BlackHoleAbility : AbilityDefinition
{
    [Header("Black Hole")]
    [SerializeField] private Sprite[] vortexFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private Sprite[] sigilFrames;
    [SerializeField] private float baseRadius = 1.2f;
    [SerializeField] private float radiusPerLevel = 0.2f;
    [SerializeField] private float baseSeconds = 1.5f;
    [SerializeField] private float secondsPerLevel = 0.25f;
    [SerializeField] private float baseDps = 10f;
    [SerializeField] private float dpsPerLevel = 2.5f;
    [Tooltip("How fast enemies are dragged in, in units per second.")]
    [SerializeField] private float pullSpeed = 2.5f;
    [Tooltip("Seconds between the kill and the vortex.")]
    [SerializeField] private float delay = 0.12f;

    [Header("Evolution: Event Horizon")]
    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private float horizonDps = 30f;
    [SerializeField] private float burstDamage = 60f;
    [Tooltip("Merged vortexes grow no bigger and last no longer than this.")]
    [SerializeField] private float maxRadius = 3.5f;
    [SerializeField] private float maxSeconds = 6f;

    // Event Horizon opens level 5's size of vortex: merging, more damage and the burst are the upgrade.
    private int Steps(int level) => Mathf.Min(level, MaxLevel) - 1;
    public float Radius(int level) => baseRadius + radiusPerLevel * Steps(level);
    public float Seconds(int level) => baseSeconds + secondsPerLevel * Steps(level);
    public float Dps(int level) => IsEvolved(level) ? horizonDps : baseDps + dpsPerLevel * Steps(level);

    protected override string UpgradeText(int level, int next)
    {
        return Change("Damage", Dps(level), Dps(next), "0.#", "/sec") +
               "\n" + Change("Radius", Radius(level), Radius(next), "0.0") +
               "\n" + Change("Lasts", Seconds(level), Seconds(next), "0.0#", " sec");
    }

    public override void OnEnemyKilled(BallAbilities owner, int level, HealthController enemy)
    {
        if (enemy != null && owner.Ball != null && !owner.Ball.IsFrozen && owner.isActiveAndEnabled)
        {
            owner.StartCoroutine(Open(owner, level, enemy.transform.position));
        }
    }

    /// <summary>A moment later: the kill may have come from another vortex, in the middle of its tick.</summary>
    private IEnumerator Open(BallAbilities owner, int level, Vector2 centre)
    {
        yield return new WaitForSeconds(delay);
        if (owner.Ball.IsFrozen)
        {
            yield break; // the hole ended meanwhile
        }

        bool horizon = IsEvolved(level);
        using (AbilityUtil.Attribute(this))
        {
            Vortexes vortexes = owner.GetOrAdd<Vortexes>();
            vortexes.Configure(vortexFrames, impactFrames, sigilFrames, pullSpeed, Dps(level));
            vortexes.SetHorizon(horizon ? burstDamage : 0f, burstFrames, maxRadius, maxSeconds);
            vortexes.Open(centre, Radius(level), Seconds(level));
        }
    }
}
