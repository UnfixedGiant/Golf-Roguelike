using UnityEngine;

/// <summary>
/// Every pro shop sprite (ball finishes, hats, trails, slot art, upgrade icons), looked up by
/// sprite name. Lives at Resources/ShopArt and is written by Tools/ArtGen (write_sprite_bank), so
/// regenerating the art keeps it in step: don't edit the list by hand.
/// </summary>
public class ShopArt : SpriteBank
{
    public const string ResourcePath = "ShopArt";

    private static ShopArt loaded;

    public static ShopArt Default
    {
        get
        {
            if (loaded == null)
            {
                loaded = Resources.Load<ShopArt>(ResourcePath);
            }

            return loaded;
        }
    }

    public static Sprite Get(string spriteName)
    {
        return Default != null ? Default.Find(spriteName) : null;
    }
}
