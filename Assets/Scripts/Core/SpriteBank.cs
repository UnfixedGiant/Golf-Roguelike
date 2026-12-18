using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A list of sprites looked up by sprite name (ShopArt, BossArt). The assets are written by
/// Tools/ArtGen (write_sprite_bank), so regenerating the art keeps them in step: don't edit the
/// lists by hand.
/// </summary>
public abstract class SpriteBank : ScriptableObject
{
    public Sprite[] sprites;

    private Dictionary<string, Sprite> byName;
    private readonly Dictionary<string, Sprite[]> framesByPrefix = new Dictionary<string, Sprite[]>();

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
    /// gap. Null if there isn't even a frame 0. Cached (callers share the array: don't change it),
    /// so it's cheap to call every frame.
    /// </summary>
    public Sprite[] Frames(string prefix)
    {
        if (framesByPrefix.TryGetValue(prefix, out Sprite[] cached))
        {
            return cached;
        }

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

        Sprite[] result = frames.Count > 0 ? frames.ToArray() : null;
        framesByPrefix[prefix] = result;
        return result;
    }
}
