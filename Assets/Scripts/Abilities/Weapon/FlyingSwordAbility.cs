using UnityEngine;

/// <summary>
/// Weapon: while enemies are near, swords rise out of the ball every few seconds and swoop onto
/// them.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Flying Sword", fileName = "FlyingSword")]
public class FlyingSwordAbility : AbilityDefinition
{
    [Header("Flying Sword")]
    [SerializeField] private Sprite[] swordFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float baseDamage = 15f;
    [SerializeField] private float damagePerLevel = 3f;
    [SerializeField] private float baseInterval = 3f;
    [SerializeField] private float intervalPerLevel = 0.3f;
    [Tooltip("Swords only launch when an enemy is this close.")]
    [SerializeField] private float range = 7f;
    [SerializeField] private float speed = 9f;
    [SerializeField] private float turnDegreesPerSecond = 420f;

    // Odd levels after the first add a sword to each volley.
    public int Swords(int level) => 1 + (level - 1) / 2;
    public float Damage(int level) => baseDamage + damagePerLevel * (level - 1);
    public float Interval(int level) => Mathf.Max(0.5f, baseInterval - intervalPerLevel * (level - 1));

    protected override string UpgradeText(int level)
    {
        string text = Change("Every", Interval(level), Interval(level + 1), "0.0", " sec") +
                      "\n" + Change("Damage", Damage(level), Damage(level + 1));
        if (Swords(level + 1) != Swords(level))
        {
            text = Change("Swords", Swords(level), Swords(level + 1)) + "\n" + text;
        }

        return text;
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<SwordVolley>().Configure(swordFrames, impactFrames, Swords(level), Damage(level),
                                                Interval(level), range, speed, turnDegreesPerSecond);
    }
}
