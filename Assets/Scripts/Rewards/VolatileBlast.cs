using UnityEngine;

/// <summary>
/// What a Volatile elite leaves behind: a flashing warning ring for a second, then a blast that
/// hurts the ball if it's still inside. The elite's chest drops once it has blown.
/// </summary>
public class VolatileBlast : MonoBehaviour
{
    public const float Delay = 1f;
    public const float Radius = 1.2f;
    public const float Damage = 10f;
    private const float BallRadius = 0.2f;

    private SpriteRenderer ring;
    private Sprite[] ringFrames;
    private float age;
    private Transform parent;
    private RoomController room;
    private Vector2 chestAt;

    public static VolatileBlast Create(Vector2 position, Transform parent, RoomController room, Vector2 chestAt)
    {
        GameObject go = new GameObject("Volatile Blast");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        VolatileBlast blast = go.AddComponent<VolatileBlast>();
        blast.parent = parent;
        blast.room = room;
        blast.chestAt = chestAt;
        blast.ring = go.AddComponent<SpriteRenderer>();
        blast.ring.sortingLayerName = "Ground";
        blast.ring.sortingOrder = 30;
        HudArt art = HudArt.Default;
        blast.ringFrames = art != null ? art.Frames("WarnRing") : null;
        if (blast.ringFrames != null && blast.ringFrames.Length > 0)
        {
            float native = blast.ringFrames[0].bounds.size.x;
            go.transform.localScale = Vector3.one * (Radius * 2f / Mathf.Max(0.01f, native));
            blast.ring.sprite = blast.ringFrames[0];
        }

        return blast;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (ringFrames != null && ringFrames.Length > 1)
        {
            // Flashes faster as it gets closer to going off.
            float rate = Mathf.Lerp(6f, 18f, age / Delay);
            ring.sprite = ringFrames[Mathf.FloorToInt(age * rate) % ringFrames.Length];
        }

        if (age >= Delay)
        {
            Blow();
        }
    }

    private void Blow()
    {
        Vector2 centre = transform.position;
        BossArt bossArt = BossArt.Default;
        Sprite[] boom = bossArt != null ? bossArt.Frames("Boom") : null;
        if (boom != null && boom.Length > 0)
        {
            AbilityUtil.SpawnSized(boom, centre, Radius * 2f, 18f);
        }

        GameFeel.Shake(0.25f);
        Ball ball = FindObjectOfType<Ball>();
        if (ball != null && !ball.IsOutOfReach && Vector2.Distance(ball.Body.position, centre) <= Radius + BallRadius
            && ball.TryGetComponent(out HealthController health))
        {
            health.TakeDamage(Damage);
        }

        RewardPickup.SpawnChest(chestAt, parent, room);
        Destroy(gameObject);
    }
}
