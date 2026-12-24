using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One-shot sprite animation (dust, sparks, splashes...). Pooled, so it is cheap to spawn often.
/// Usage: SpriteFx.Spawn(frames, position, fps, "Ability", 5);
/// </summary>
public class SpriteFx : MonoBehaviour
{
    private static readonly Stack<SpriteFx> Pool = new Stack<SpriteFx>();
    private static Transform poolRoot;

    private SpriteRenderer sr;
    private Sprite[] frames;
    private float fps;
    private float time;

    public static SpriteFx Spawn(Sprite[] frames, Vector2 position, float fps = 16f,
                                 string sortingLayer = "Default", int sortingOrder = 0,
                                 bool flipX = false)
    {
        if (frames == null || frames.Length == 0)
        {
            return null;
        }

        SpriteFx fx = Pool.Count > 0 ? Pool.Pop() : Create();
        fx.transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0f), Quaternion.identity);
        fx.transform.localScale = Vector3.one; // pooled: a sized effect may have scaled it
        fx.frames = frames;
        fx.fps = Mathf.Max(1f, fps);
        fx.time = 0f;
        fx.sr.sprite = frames[0];
        fx.sr.flipX = flipX;
        fx.sr.sortingLayerName = sortingLayer;
        fx.sr.sortingOrder = sortingOrder;
        fx.gameObject.SetActive(true);
        return fx;
    }

    private static SpriteFx Create()
    {
        if (poolRoot == null)
        {
            poolRoot = new GameObject("[SpriteFx Pool]").transform;
        }

        GameObject go = new GameObject("SpriteFx");
        go.transform.SetParent(poolRoot, false);
        SpriteFx fx = go.AddComponent<SpriteFx>();
        fx.sr = go.AddComponent<SpriteRenderer>();
        return fx;
    }

    private void Update()
    {
        time += Time.deltaTime;
        int frame = Mathf.FloorToInt(time * fps);

        if (frame >= frames.Length)
        {
            gameObject.SetActive(false);
            Pool.Push(this);
            return;
        }

        sr.sprite = frames[frame];
    }

    private void OnDestroy()
    {
        // Scene unload destroys pooled objects; forget them.
        Pool.Clear();
    }
}

public static class SpriteAnim
{
    /// <summary>A new object with just a sprite renderer, under <paramref name="parent"/> (null: loose in the scene).</summary>
    public static SpriteRenderer NewSprite(string name, Transform parent, string sortingLayer, int sortingOrder)
    {
        SpriteRenderer sr = new GameObject(name).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(parent, false);
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    /// <summary>Show the frame of a looping animation at <paramref name="time"/> (no frames: leaves the sprite alone).</summary>
    public static void Loop(this SpriteRenderer sr, Sprite[] frames, float time, float fps)
    {
        if (frames != null && frames.Length > 0)
        {
            sr.sprite = frames[Mathf.FloorToInt(time * fps) % frames.Length];
        }
    }
}
