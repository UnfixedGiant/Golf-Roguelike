using System.Collections.Generic;
using UnityEngine;

/// <summary>The charges Overcharge has stored on the ball, added by OverchargeAbility.</summary>
public class StoredCharge : ChargeSparks { }

/// <summary>
/// Base for charges held on the ball (Overcharge, Lightning Rod): one spark circling it for each, hidden
/// while the ball is out of play. Each blessing has its own subclass, so the ball can hold both.
/// </summary>
public abstract class ChargeSparks : MonoBehaviour
{
    private const float Radius = 0.42f;
    private const float DegreesPerSecond = 200f;
    private const float Fps = 12f;

    public Sprite[] Frames;
    public int Charges;

    private readonly List<SpriteRenderer> sparks = new List<SpriteRenderer>();
    private Ball ball;

    private void Awake()
    {
        ball = GetComponent<Ball>();
    }

    protected virtual void LateUpdate()
    {
        while (sparks.Count < Charges)
        {
            SpriteRenderer sr = new GameObject("Stored Charge").AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Player"; // drawn over the ball
            sr.sortingOrder = 11;
            sparks.Add(sr);
        }

        bool inPlay = ball == null || !ball.IsFrozen || ball.IsCarried;
        for (int i = 0; i < sparks.Count; i++)
        {
            sparks[i].enabled = inPlay && i < Charges;
            if (sparks[i].enabled)
            {
                float angle = (Time.time * DegreesPerSecond + i * 360f / Charges) * Mathf.Deg2Rad;
                sparks[i].transform.position = (Vector2)transform.position + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Radius;
                sparks[i].sprite = Frames[(Mathf.FloorToInt(Time.time * Fps) + i) % Frames.Length];
            }
        }
    }

    private void OnDestroy()
    {
        foreach (SpriteRenderer spark in sparks)
        {
            if (spark != null)
            {
                Destroy(spark.gameObject);
            }
        }
    }
}
