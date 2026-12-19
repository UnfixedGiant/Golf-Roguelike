using UnityEngine;

/// <summary>
/// Course sprites that the generator looks up by name: the Forest's newer obstacles (mushrooms,
/// logs, creeks, beehives, warrens), wall furniture, the tee sign, ground decals, and the bank
/// edges round water and sand. Lives at Resources/CourseArt and is written by Tools/ArtGen
/// (write_sprite_bank): don't edit it by hand.
/// </summary>
public class CourseArt : SpriteBank
{
    public const string ResourcePath = "CourseArt";

    private static CourseArt loaded;

    public static CourseArt Default
    {
        get
        {
            if (loaded == null)
            {
                loaded = Resources.Load<CourseArt>(ResourcePath);
            }

            return loaded;
        }
    }
}
