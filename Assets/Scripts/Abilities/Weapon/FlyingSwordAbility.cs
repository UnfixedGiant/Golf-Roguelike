using UnityEngine;

/// <summary>
/// Weapon: while enemies are near, swords rise out of the ball every few seconds and swoop onto
/// them.
/// Evolution, Thousand Swords: one more sword in every volley, and each one cuts through two enemies.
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
    [SerializeField] private int extraSwords = 1;
    [SerializeField] private int pierce = 2;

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
        bool thousand = IsEvolved(level);
        SwordVolley volley = owner.GetOrAdd<SwordVolley>();
        int evolved = MaxLevel; // the volley itself stays at level 5's damage and pace; the swords and piercing are the upgrade
        volley.Configure(swordFrames, impactFrames, thousand ? Swords(evolved) + extraSwords : Swords(level),
                         Damage(thousand ? evolved : level), Interval(thousand ? evolved : level), range, speed,
                         turnDegreesPerSecond);
        volley.SetPierce(thousand ? pierce : 1);
    }
}
