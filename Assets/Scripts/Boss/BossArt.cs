using UnityEngine;

/// <summary>
/// The Golf Cart boss's sprites (cart views, caddie, mines, dizzy stars, ram lane, explosion, boss
/// health bar), the other bosses' too, plus the Sprite Flash material its hit flashes need. Lives at Resources/BossArt and is
/// written by Tools/ArtGen (write_sprite_bank): don't edit it by hand.
/// </summary>
public class BossArt : SpriteBank
{
    public const string ResourcePath = "BossArt";

    [Tooltip("Sprite Flash material (hit flashes keep the dark outline).")]
    public Material flashMaterial;

    private static BossArt loaded;

    public static BossArt Default => loaded != null ? loaded : loaded = Resources.Load<BossArt>(ResourcePath);
}
