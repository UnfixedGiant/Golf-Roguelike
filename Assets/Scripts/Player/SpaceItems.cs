using System;
using UnityEngine;

/// <summary>What the Space key does in a run. Chosen at the clubhouse's Space Item stand and saved.</summary>
public enum SpaceItem
{
    /// <summary>Push the ball towards the mouse, on top of how it's rolling.</summary>
    Bump,
    /// <summary>Bring the ball to a dead stop where it is.</summary>
    Stop,
}

/// <summary>
/// The caddie items (used with Space): names, card text, icons (12x12, "Space_Bump" / "Space_Stop" in Resources/HudArt)
/// and which one is equipped (SaveData). Both share one cooldown on the ball (Ball.SpaceCooldown).
/// </summary>
public static class SpaceItems
{
    public static readonly SpaceItem[] All = { SpaceItem.Bump, SpaceItem.Stop };

    /// <summary>The equipped item (Bump on a new save, or if the saved name is unknown).</summary>
    public static SpaceItem Equipped
    {
        get => Enum.TryParse(SaveData.SpaceItem, out SpaceItem item) ? item : SpaceItem.Bump;
        set => SaveData.SpaceItem = value.ToString();
    }

    public static string Name(SpaceItem item)
    {
        return item == SpaceItem.Stop ? "Stop" : "Bump";
    }

    public static string Description(SpaceItem item)
    {
        return item == SpaceItem.Stop
            ? "Bring the ball to a dead stop where it is, ready for the next shot."
            : "Push the ball towards the mouse, on top of how it's already rolling.";
    }

    public static Color Accent(SpaceItem item)
    {
        return item == SpaceItem.Stop ? ChoiceScreen.Bad : ChoiceScreen.Sky;
    }

    public static Sprite Icon(SpaceItem item)
    {
        return HudArt.Default != null ? HudArt.Default.Find("Space_" + item) : null;
    }
}
