using UnityEngine;

/// <summary>
/// Weapon: while enemies are near, swords rise out of the ball every few seconds and swoop onto
/// them.
/// Evolution, Thousand Swords: the swords stick in what they hit, and a few seconds later burst back out
/// through whatever is around.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Flying Sword", fileName = "FlyingSword")]
public class FlyingSwordAbility : AbilityDefinition
{
    [Header("Flying Sword")]
    [SerializeField] private Sprite[] swordFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 11f;
    [SerializeField] private float damagePerLevel = 2f;
    [SerializeField] private float baseInterval = 3f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [Tooltip("Swords only launch when an enemy is this close.")]
    [SerializeField] private float range = 7f;
    [SerializeField] private float speed = 9f;
    [SerializeField] private float turnDegreesPerSecond = 420f;

    [Header("Evolution: Thousand Swords")]
    [Tooltip("Seconds a sword stays stuck in an enemy before it bursts out.")]
    [SerializeField] private float stickSeconds = 3f;
    [SerializeField] private float burstDamage = 45f;
    [SerializeField] private float burstRange = 3f;

    // Odd levels after the first add a sword to each volley.
    public int Swords(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level, int next)
    {
        string text = Change("Every", Interval(level), Interval(next), "0.0", " sec") +
                      "\n" + Change("Damage", Damage(level), Damage(next));
        if (Swords(next) != Swords(level))
        {
            text = Change("Swords", Swords(level), Swords(next)) + "\n" + text;
        }

        return text;
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        SwordVolley volley = owner.GetOrAdd<SwordVolley>();
        int at = Mathf.Min(level, MaxLevel); // the volley itself stays at level 5
        volley.Configure(swordFrames, impactFrames, Swords(at), Damage(at), Interval(at), range, speed, turnDegreesPerSecond);
        if (IsEvolved(level))
        {
            volley.SetStick(stickSeconds, burstDamage, burstRange);
        }
    }

    public override void SetOff(BallAbilities owner, int level, Vector2 launch) => owner.GetOrAdd<SwordVolley>().SetOff();
}
