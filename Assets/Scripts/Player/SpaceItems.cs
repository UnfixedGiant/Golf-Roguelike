using System;
using UnityEngine;

/// <summary>What the Space key does in a run. Chosen in the clubhouse from the Inventory and saved.</summary>
public enum SpaceItem
{
    /// <summary>Push the ball towards the mouse, on top of how it's rolling.</summary>
    Bump,
    /// <summary>Bring the ball to a dead stop where it is.</summary>
    Stop,
    /// <summary>For a second, the next hit on the ball does nothing and knocks the attacker back.</summary>
    Block,
    /// <summary>Slow everything down for a moment.</summary>
    DeepBreath,
    /// <summary>Put the ball back where the last shot was taken.</summary>
    Drop,
}

/// <summary>
/// The abilities (used with Space): names, card text, cooldowns, icons (12x12, "Space_Bump" etc. in Resources/HudArt)
/// and which one is equipped (SaveData). All but Bump and Stop are unlocked by achievements.
/// </summary>
public static class SpaceItems
{
    public static readonly SpaceItem[] All = { SpaceItem.Bump, SpaceItem.Stop, SpaceItem.Block, SpaceItem.DeepBreath, SpaceItem.Drop };

    /// <summary>Deep Breath: the game's speed, and for how many real seconds.</summary>
    public const float BreathScale = 0.4f;
    public const float BreathSeconds = 1.5f;

    /// <summary>The ones the player can pick.</summary>
    public static SpaceItem[] Unlocked => Array.FindAll(All, Achievements.IsUnlocked);

    /// <summary>The equipped ability (Bump on a new save, or if the saved one is unknown or locked).</summary>
    public static SpaceItem Equipped
    {
        get => Enum.TryParse(SaveData.SpaceItem, out SpaceItem item) && Achievements.IsUnlocked(item) ? item : SpaceItem.Bump;
        set => SaveData.SpaceItem = value.ToString();
    }

    public static string Name(SpaceItem item)
    {
        return item == SpaceItem.DeepBreath ? "Deep Breath" : item.ToString();
    }

    /// <summary>Seconds before it can be used again (Ball.SpaceCooldown adds the Second Caddie relic).</summary>
    public static float Cooldown(SpaceItem item)
    {
        switch (item)
        {
            case SpaceItem.Block: return 8f;
            case SpaceItem.DeepBreath: return 12f;
            case SpaceItem.Drop: return 10f;
            default: return 5f;
        }
    }

    public static string Description(SpaceItem item)
    {
        switch (item)
        {
            case SpaceItem.Stop: return "Bring the ball to a dead stop where it is, ready for the next shot.";
            case SpaceItem.Block: return "For 1 sec, the next hit on the ball does nothing and knocks the attacker back.";
            case SpaceItem.DeepBreath: return $"Slow everything but your aim to {BreathScale * 100f:0}% speed for {BreathSeconds:0.#} sec.";
            case SpaceItem.Drop: return "Put the ball back where you took the last shot, at rest. Not a stroke.";
            default: return "Push the ball towards the mouse, on top of how it's already rolling.";
        }
    }

    public static Color Accent(SpaceItem item)
    {
        switch (item)
        {
            case SpaceItem.Stop: return ChoiceScreen.Bad;
            case SpaceItem.Block: return ChoiceScreen.Steel;
            case SpaceItem.DeepBreath: return ChoiceScreen.Ice;
            case SpaceItem.Drop: return ChoiceScreen.Good;
            default: return ChoiceScreen.Sky;
        }
    }

    public static Sprite Icon(SpaceItem item)
    {
        return HudArt.Default != null ? HudArt.Default.Find("Space_" + item) : null;
    }
}
