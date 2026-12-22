using System.Collections.Generic;
using UnityEngine;

/// <summary>Something round the ball that turns enemy shots back (Crystal Bulwark, Mirror Halo).</summary>
public interface IShotShield
{
    Vector2 Centre { get; }
    /// <summary>How far out it catches shots; 0 while it can't.</summary>
    float Reach { get; }
    /// <summary>Send a shot caught at <paramref name="at"/> back along <paramref name="back"/>. <paramref name="shotFrames"/>: its sprites, if it has any.</summary>
    void Reflect(Vector2 at, Vector2 back, Sprite[] shotFrames);
}

/// <summary>The one place enemy shots ask whether the ball turns them back: range balls, clods, beams and debris.</summary>
public static class ShotShields
{
    private static readonly List<IShotShield> Shields = new List<IShotShield>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() => Shields.Clear();

    public static void Add(IShotShield shield) => Shields.Add(shield);
    public static void Remove(IShotShield shield) => Shields.Remove(shield);

    /// <summary>
    /// A shot moving along <paramref name="travel"/> is at <paramref name="at"/>: true if a shield caught it, so
    /// the caller drops it. It goes back at <paramref name="shooter"/>, or the way it came without one.
    /// </summary>
    public static bool Catch(Vector2 at, Vector2 travel, Component shooter, Sprite[] shotFrames = null)
    {
        foreach (IShotShield shield in Shields)
        {
            if ((at - shield.Centre).sqrMagnitude < shield.Reach * shield.Reach)
            {
                Vector2 back = shooter != null && shooter.gameObject.activeInHierarchy ? (Vector2)shooter.transform.position - at : -travel;
                shield.Reflect(at, back.normalized, shotFrames);
                return true;
            }
        }

        return false;
    }
}
