using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guardian Angel's spirits, added to the ball by GuardianAngelAbility. They drift after the ball,
/// hovering above it, and are hidden while it is out of play. The ability fires their arrows.
/// </summary>
public class GuardianSpirits : MonoBehaviour
{
    private const float Fps = 8f;
    private const float Hover = 0.75f;
    private const float FanDegrees = 65f;
    private const float FollowRate = 9f;

    private readonly List<SpriteRenderer> spirits = new List<SpriteRenderer>();
    private Sprite[] frames;
    private Ball ball;
    private bool wasInPlay;

    public int Count => spirits.Count;
    public Vector2 Position(int index) => spirits[index].transform.position;

    private void Awake()
    {
        ball = GetComponent<Ball>();
    }

    public void Configure(Sprite[] spiritFrames, int count)
    {
        frames = spiritFrames;
        while (spirits.Count < count)
        {
            SpriteRenderer sr = new GameObject("Guardian Spirit").AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Player"; // drawn over the ball
            sr.sortingOrder = 12;
            sr.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
            sr.transform.position = transform.position;
            spirits.Add(sr);
        }

        while (spirits.Count > count)
        {
            Destroy(spirits[spirits.Count - 1].gameObject);
            spirits.RemoveAt(spirits.Count - 1);
        }
    }

    private void LateUpdate()
    {
        bool inPlay = ball == null || !ball.IsFrozen || ball.IsCarried;
        // Straight to the ball when it comes back into play (a new hole, or out of the water).
        float follow = wasInPlay ? 1f - Mathf.Exp(-FollowRate * Time.deltaTime) : 1f;
        wasInPlay = inPlay;
        for (int i = 0; i < spirits.Count; i++)
        {
            spirits[i].enabled = inPlay;
            if (!inPlay)
            {
                continue;
            }

            float angle = (i - (spirits.Count - 1) * 0.5f) * FanDegrees * Mathf.Deg2Rad;
            Vector2 place = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * Hover;
            place.y += Mathf.Sin(Time.time * 3f + i * 2f) * 0.06f;
            Transform t = spirits[i].transform;
            t.position = Vector2.Lerp(t.position, (Vector2)transform.position + place, follow);
            spirits[i].sprite = frames[(Mathf.FloorToInt(Time.time * Fps) + i) % frames.Length];
        }
    }

    private void OnDestroy()
    {
        foreach (SpriteRenderer spirit in spirits)
        {
            if (spirit != null)
            {
                Destroy(spirit.gameObject);
            }
        }
    }
}
