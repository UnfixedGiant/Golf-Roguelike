/// <summary>
/// A legendary blessing: one for each element, in Resources/Legendaries (AbilityLibrary.Legendaries). It can turn
/// up on a level-up once the run owns BallAbilities.LegendaryNeeds blessings of its element, and a run gets one.
/// It has a single level, no rarity, family or evolution, and sits outside the blessing slots.
/// </summary>
public abstract class LegendaryAbility : AbilityDefinition
{
    /// <summary>How far from the ball "every enemy in sight" reaches: about the edge of the screen.</summary>
    protected const float Sight = 9f;

    public override bool IsLegendary => true;
    protected override string UpgradeText(int level, int next) => "";
}
