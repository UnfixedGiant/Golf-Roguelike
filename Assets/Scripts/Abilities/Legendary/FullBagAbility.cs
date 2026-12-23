using UnityEngine;

/// <summary>Legendary Weapon: every shot also sets off all the Weapon blessings owned (AbilityDefinition.SetOff).</summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Legendaries/Full Bag", fileName = "FullBag")]
public class FullBagAbility : LegendaryAbility
{
    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        foreach (AbilityDefinition blessing in owner.Owned)
        {
            if (blessing.Element == BlessingElement.Weapon)
            {
                using (AbilityUtil.Attribute(blessing))
                {
                    blessing.SetOff(owner, owner.GetLevel(blessing), launch);
                }
            }
        }
    }
}
