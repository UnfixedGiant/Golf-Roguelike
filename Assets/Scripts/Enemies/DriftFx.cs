using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A short-lived sprite that drifts in a straight line, plays its frames once over its life and
/// fades out at the end. Wind flags use it for the wind streaks of a gust (and the air they suck
/// in while winding up). Pooled, since a gust throws out a couple of dozen.
/// </summary>
public class DriftFx : MonoBehaviour
{
    private static readonly Stack<DriftFx> Pool = new Stack<DriftFx>();

    private SpriteRenderer sr;
    private Sprite[] frames;
    private Vector2 velocity;
    private float life;
    private float age;
    private Color colour;

    public static DriftFx Spawn(Sprite[] frames, Vector2 position, Vector2 velocity, float life,
                               string sortingLayer, int sortingOrder, float alpha = 1f)
    {
        if (frames == null || frames.Length == 0 || life <= 0f)
        {
            return null;
        }

        DriftFx fx = null;
        while (Pool.Count > 0 && fx == null)
        {
            fx = Pool.Pop(); // destroyed with a scene reload: skip
        }

        if (fx == null)
        {
            GameObject go = new GameObject("Flag Fx");
            fx = go.AddComponent<DriftFx>();
            fx.sr = go.AddComponent<SpriteRenderer>();
        }

        fx.frames = frames;
        fx.velocity = velocity;
        fx.life = life;
        fx.age = 0f;
        fx.colour = new Color(1f, 1f, 1f, alpha);
        fx.sr.sortingLayerName = sortingLayer;
        fx.sr.sortingOrder = sortingOrder;
        fx.sr.sprite = frames[0];
        fx.sr.color = fx.colour;
        fx.transform.position = position;
        float angle = velocity.sqrMagnitude > 0.0001f ? Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg : 0f;
        // Pixel art reads badly upside down: mirror leftward streaks instead of rotating past 90°.
        bool flip = Mathf.Abs(angle) > 90f;
        fx.sr.flipX = flip;
        fx.transform.rotation = Quaternion.Euler(0f, 0f, flip ? angle - 180f * Mathf.Sign(angle) : angle);
        fx.gameObject.SetActive(true);
        return fx;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= life)
        {
            gameObject.SetActive(false);
            Pool.Push(this);
            return;
        }

        float t = age / life;
        transform.position += (Vector3)(velocity * Time.deltaTime);
        sr.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(t * frames.Length))];
        Color c = colour;
        c.a *= t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
        sr.color = c;
    }
}
