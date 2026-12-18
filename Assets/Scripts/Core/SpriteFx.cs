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
        fx.transform.position = new Vector3(position.x, position.y, 0f);
        fx.transform.rotation = Quaternion.identity;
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
