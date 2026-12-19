using UnityEngine;

/// <summary>
/// One of a pair of rabbit burrows in a room (Forest). A ball rolling over one drops in and pops out
/// of the other <see cref="TunnelSeconds"/> later, with the same speed and direction (at least
/// <see cref="MinExitSpeed"/>), and the pair rests for <see cref="RestSeconds"/> so it can't loop.
/// Enemies ignore burrows.
/// </summary>
public class Warren : MonoBehaviour
{
    public const float TunnelSeconds = 0.4f;
    public const float RestSeconds = 1f;
    public const float MinExitSpeed = 2.5f;
    /// <summary>The ball's centre must come this close to drop in.</summary>
    private const float DropRadius = 0.32f;

    private Warren partner;
    private float readyAt;
    private Sprite[] puffFrames;

    /// <summary>The pair of burrows at <paramref name="a"/> and <paramref name="b"/>.</summary>
    public static void CreatePair(Transform parent, Vector2 a, Vector2 b, Sprite holeSprite, Sprite[] puff)
    {
        Warren first = CreateHole(parent, a, holeSprite, puff);
        Warren second = CreateHole(parent, b, holeSprite, puff);
        first.partner = second;
        second.partner = first;
    }

    private static Warren CreateHole(Transform parent, Vector2 position, Sprite sprite, Sprite[] puff)
    {
        GameObject go = new GameObject("Burrow");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = ObstacleUtil.SortingLayer;
        sr.sortingOrder = 4; // flat on the turf, under the ball
        CircleCollider2D trigger = go.AddComponent<CircleCollider2D>();
        trigger.isTrigger = true;
        trigger.radius = 0.3f;
        Warren warren = go.AddComponent<Warren>();
        warren.puffFrames = puff;
        return warren;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (partner == null || Time.time < readyAt || !other.CompareTag("Player"))
        {
            return;
        }

        Ball ball = other.attachedRigidbody != null ? other.attachedRigidbody.GetComponent<Ball>() : other.GetComponent<Ball>();
        if (ball == null || ball.IsFrozen || Vector2.Distance(ball.Body.position, transform.position) > DropRadius)
        {
            return;
        }

        Vector2 velocity = ball.Body.velocity;
        if (velocity.magnitude < MinExitSpeed)
        {
            Vector2 heading = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Random.insideUnitCircle.normalized;
            velocity = heading * MinExitSpeed;
        }

        if (!ball.Burrow(partner.transform.position, velocity, TunnelSeconds))
        {
            return;
        }

        readyAt = partner.readyAt = Time.time + TunnelSeconds + RestSeconds;
        Puff(transform.position);
        partner.Invoke(nameof(PuffHere), TunnelSeconds);
    }

    private void PuffHere()
    {
        Puff(transform.position);
    }

    private void Puff(Vector2 at)
    {
        if (puffFrames != null && puffFrames.Length > 0)
        {
            SpriteFx.Spawn(puffFrames, at, 16f, "Player", 3);
        }
    }
}
