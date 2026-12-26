using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Void: a dark moon circles wide of the ball, hurting what it touches and dragging it along.
/// Evolution, Eclipse: three moons, and every few seconds during a fight they burst around the ball, marking
/// what they catch.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Dark Moon", fileName = "DarkMoon")]
public class DarkMoonAbility : AbilityDefinition
{
    [Header("Dark Moon")]
    [SerializeField] private Sprite[] moonFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 14f;
    [SerializeField] private float damagePerLevel = 4f;
    [SerializeField] private float orbitRadius = 1.8f;
    [SerializeField] private float degreesPerSecond = 220f;
    [SerializeField] private float hitRadius = 0.35f;
    [SerializeField] private int secondMoonLevel = 4;
    [SerializeField] private float pullSpeed = 2.5f;
    [SerializeField] private float pullSeconds = 0.25f;

    [Header("Evolution: Eclipse")]
    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private Sprite[] sigilFrames;
    [SerializeField] private int eclipseMoons = 3;
    [SerializeField] private float burstInterval = 3f;
    [SerializeField] private float burstDamage = 80f;
    [SerializeField] private float burstRadius = 2.5f;
    [Tooltip("The moons only burst while an enemy is this close.")]
    [SerializeField] private float burstTriggerRange = 5f;

    private readonly List<HealthController> targets = new List<HealthController>();

    public int Moons(int level) => IsEvolved(level) ? eclipseMoons : (level >= secondMoonLevel ? 2 : 1);
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Damage", Damage(level), Damage(next));
        return Moons(next) != Moons(level) ? Change("Moons", Moons(level), Moons(next)) + "\n" + text : text;
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        DarkMoonOrbit orbit = owner.GetOrAdd<DarkMoonOrbit>();
        orbit.Configure(moonFrames, impactFrames, Moons(level), Damage(level), orbitRadius, degreesPerSecond, hitRadius);
        orbit.SetPull(pullSpeed, pullSeconds);
    }

    public override float TickInterval(int level) => IsEvolved(level) ? burstInterval : 0f;
    public override float TickRange(int level) => burstTriggerRange;

    public override void OnTick(BallAbilities owner, int level, HealthController nearest)
    {
        Vector2 at = owner.Body.position;
        AbilityUtil.SpawnSized(burstFrames, at, burstRadius * 2f, 18f);
        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        targets.Clear();
        targets.AddRange(AbilityUtil.EnemiesInRadius(at, burstRadius, null, true));
        foreach (HealthController enemy in targets)
        {
            EnemyStatus.Of(enemy).Mark(EnemyStatus.BaseMark, EnemyStatus.BaseMarkSeconds, this, sigilFrames);
            AbilityUtil.Damage(enemy, burstDamage, impactFrames);
        }

        GameFeel.Shake(0.12f);
    }
}
