using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Animates painted tiles (water ripples, slope arrows) by swapping every copy of one tile for the
/// next frame with Tilemap.SwapTile, so a whole pond costs one call per frame.
/// Paint every animated cell with frame 0 of its sequence and register the sequence with Add.
/// </summary>
public class TileAnimator : MonoBehaviour
{
    private Tilemap map;
    private float fps = 4f;
    private readonly List<TileBase[]> sequences = new List<TileBase[]>();
    private readonly List<int> current = new List<int>();
    private float timer;

    public void Setup(Tilemap tilemap, float framesPerSecond)
    {
        map = tilemap;
        fps = Mathf.Max(0.1f, framesPerSecond);
    }

    /// <summary>Animate cells painted with frames[0]. Adding the same sequence twice does nothing.</summary>
    public void Add(TileBase[] frames)
    {
        if (frames == null || frames.Length < 2 || sequences.Contains(frames))
        {
            return;
        }

        sequences.Add(frames);
        current.Add(0);
    }

    public bool IsPlaying(TileBase[] frames) => sequences.Contains(frames);

    /// <summary>The frame a playing sequence is on: paint cells added later with it, to keep them in step.</summary>
    public TileBase Current(TileBase[] frames) => frames[current[sequences.IndexOf(frames)]];

    /// <summary>Forget all sequences (call when the tilemap is cleared for a new hole).</summary>
    public void Clear()
    {
        sequences.Clear();
        current.Clear();
        timer = 0f;
    }

    private void Update()
    {
        if (map == null || sequences.Count == 0)
        {
            return;
        }

        timer += Time.deltaTime;
        if (timer < 1f / fps)
        {
            return;
        }

        timer -= 1f / fps;
        for (int i = 0; i < sequences.Count; i++)
        {
            TileBase[] frames = sequences[i];
            int next = (current[i] + 1) % frames.Length;
            map.SwapTile(frames[current[i]], frames[next]);
            current[i] = next;
        }
    }
}
