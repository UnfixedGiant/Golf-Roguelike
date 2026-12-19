using UnityEngine;

/// <summary>
/// HUD sprites that code builds at runtime (the minimap's frame and icons). Lives at
/// Resources/HudArt and is written by Tools/ArtGen (write_sprite_bank): don't edit it by hand.
/// </summary>
public class HudArt : SpriteBank
{
    public const string ResourcePath = "HudArt";

    private static HudArt loaded;

    public static HudArt Default
    {
        get
        {
            if (loaded == null)
            {
                loaded = Resources.Load<HudArt>(ResourcePath);
            }

            return loaded;
        }
    }
}
