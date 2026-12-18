using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Every pro shop sprite (ball finishes, hats, trails, slot art, upgrade icons), looked up by
/// sprite name. Lives at Resources/ShopArt and is written by Tools/ArtGen (write_sprite_bank), so
/// regenerating the art keeps it in step: don't edit the list by hand.
/// </summary>
public class ShopArt : ScriptableObject
{
    public const string ResourcePath = "ShopArt";

    public Sprite[] sprites;

    private Dictionary<string, Sprite> byName;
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

    /// <summary>The sprite called <paramref name="spriteName"/>, or null.</summary>
    public Sprite Find(string spriteName)
    {
        if (byName == null)
        {
            byName = new Dictionary<string, Sprite>();
            if (sprites != null)
            {
                foreach (Sprite sprite in sprites)
                {
                    if (sprite != null)
                    {
                        byName[sprite.name] = sprite;
                    }
                }
            }
        }

        return byName.TryGetValue(spriteName, out Sprite found) ? found : null;
    }

    /// <summary>
    /// Numbered frames <paramref name="prefix"/>0, <paramref name="prefix"/>1, ... up to the first
    /// gap. Null if there isn't even a frame 0.
    /// </summary>
    public Sprite[] Frames(string prefix)
    {
        List<Sprite> frames = new List<Sprite>();
        for (int i = 0; ; i++)
        {
            Sprite frame = Find(prefix + i);
            if (frame == null)
            {
                break;
            }

            frames.Add(frame);
        }

        return frames.Count > 0 ? frames.ToArray() : null;
    }

    public static Sprite Get(string spriteName)
    {
        return Default != null ? Default.Find(spriteName) : null;
    }
}
