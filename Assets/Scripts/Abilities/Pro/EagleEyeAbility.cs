using UnityEngine;

/// <summary>
/// Pro, passive: the aim line is longer and shows the shot's first bounce, and sinking a hole under
/// par pays extra gold for each stroke under (up to maxStrokes: rounds can end hundreds under par,
/// so an uncapped payout would dwarf every other reward).
/// Evolution, Hawkeye: two bounces, and a birdie or better heals.
/// It deals no damage, so a Rare or Epic card's bonus raises its gold.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Eagle Eye", fileName = "EagleEye")]
public class EagleEyeAbility : AbilityDefinition
{
    [Header("Eagle Eye")]
    [SerializeField] private int baseGold = 2;
    [SerializeField] private int goldPerLevel = 1;
    [Tooltip("Strokes under par that pay, per hole.")]
    [SerializeField] private int maxStrokes = 3;
    [Tooltip("The aim line's length, as a multiple of the normal one.")]
    [SerializeField] private float lineLength = 1.5f;

    [Header("Evolution: Hawkeye")]
    [SerializeField] private float hawkeyeLineLength = 1.9f;
    [SerializeField] private float birdieHeal = 10f;

    public int GoldPerStroke(int level) => baseGold + goldPerLevel * (level - 1);

    public override string BonusNoun => "gold";

    protected override string UpgradeText(int level, int next)
    {
        return Change("Gold per stroke under par", GoldPerStroke(level), GoldPerStroke(next)) +
               $"\n<size=80%><color=#9badb7>Up to {maxStrokes} strokes a hole</color></size>";
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        if (owner.TryGetComponent(out AimPreview preview))
        {
            preview.Bounces = IsEvolved(level) ? 2 : 1;
            preview.LengthMultiplier = IsEvolved(level) ? hawkeyeLineLength : lineLength;
        }
    }

    public override SinkBonus OnHoleSunk(BallAbilities owner, int level, int strokes, int par)
    {
        int under = Mathf.Min(par - strokes, maxStrokes);
        if (under <= 0)
        {
            return default;
        }

        return new SinkBonus
        {
            Gold = Mathf.RoundToInt(GoldPerStroke(level) * under * RunState.BlessingDamageMultiplier(this)),
            Heal = IsEvolved(level) ? birdieHeal : 0f,
        };
    }
}
