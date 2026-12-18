using TMPro;
using UnityEngine;

/// <summary>
/// The look of the choice cards (favors, blessings, bonus holes), shared by every ChoiceScreen.
/// Lives at Resources/CardStyle. The card sprites are drawn by Tools/ArtGen (card_layers):
/// the accent layer is greyscale and gets tinted with each card's colour.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Card Style", fileName = "CardStyle")]
public class CardStyle : ScriptableObject
{
    public const string ResourcePath = "CardStyle";

    [Header("Text")]
    public TMP_FontAsset font;

    [Header("Card layers (34x54 art, drawn at ArtScale)")]
    public Sprite cardBase;
    public Sprite cardAccent;
    [Tooltip("The header band; tinted with a darkened accent (see ChoiceScreen.HeaderTint).")]
    public Sprite cardHeader;
    public Sprite cardGlow;

    [Header("Details")]
    public Sprite pipEmpty;
    public Sprite pipFull;
    public Sprite badgeNew;

    [Header("Icons (12x12; looked up by sprite name, e.g. Icon_PowerDrive)")]
    public Sprite[] icons;

    private static CardStyle loaded;

    public static CardStyle Default
    {
        get
        {
            if (loaded == null)
            {
                loaded = Resources.Load<CardStyle>(ResourcePath);
            }

            return loaded;
        }
    }

    /// <summary>The icon named <paramref name="spriteName"/>, or null.</summary>
    public Sprite Icon(string spriteName)
    {
        if (icons == null)
        {
            return null;
        }

        foreach (Sprite icon in icons)
        {
            if (icon != null && icon.name == spriteName)
            {
                return icon;
            }
        }

        return null;
    }

    /// <summary>Icon lookup that works before the style asset is loaded or when it is missing.</summary>
    public static Sprite FindIcon(string spriteName)
    {
        return Default != null ? Default.Icon(spriteName) : null;
    }
}
