using System;
using UnityEngine;

/// <summary>
/// The pro shop's doormat: fires once when the ball rolls onto it (at any speed), then again only
/// after the ball has left the mat.
/// </summary>
public class ShopDoor : MonoBehaviour
{
    private Ball ball;
    private Rect area;
    private bool inside;

    public event Action OnBallEntered;

    public void Setup(Ball target, Rect worldArea)
    {
        ball = target;
        area = worldArea;
    }

    private void FixedUpdate()
    {
        if (ball == null || ball.IsFrozen)
        {
            return;
        }

        bool now = area.Contains(ball.Body.position);
        if (now && !inside)
        {
            OnBallEntered?.Invoke();
        }

        inside = now;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(area.center, area.size);
    }
}
