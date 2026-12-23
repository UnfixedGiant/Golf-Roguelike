using System;
using UnityEngine;

/// <summary>
/// Something to roll over and collect: an elite's chest, or a side room's reward hovering on a
/// glowing plate in the middle of the room once it's cleared. Collecting raises OnCollected;
/// RunRewards grants it (opening a chest or a hand pauses the game on the choice screen).
/// </summary>
public class RewardPickup : MonoBehaviour
{
    private const float CollectRadius = 0.6f;
    private const float AppearTime = 0.3f;

    public static event Action<RewardPickup> OnCollected;

    public RewardKind Kind { get; private set; }
    public RoomController Room { get; private set; }
    public bool Collected { get; private set; }
    /// <summary>A boss's chest: it holds a choice of relics.</summary>
    public bool Boss { get; private set; }

    private SpriteRenderer body;
    private SpriteRenderer plate;
    private Sprite[] chestFrames;
    private Sprite[] plateFrames;
    private Ball ball;
    private float age;
    private float collectedAt = -1f;
    private bool roomReward; // the side room's own reward (not an elite's chest dropped in it)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        OnCollected = null;
    }

    /// <summary>An elite's chest, or with <paramref name="boss"/> a boss's, at <paramref name="position"/>.</summary>
    public static RewardPickup SpawnChest(Vector2 position, Transform parent, RoomController room, bool boss = false)
    {
        RewardPickup chest = Spawn(RewardKind.Chest, position, parent, room, true);
        chest.Boss = boss;
        return chest;
    }

    /// <summary>A side room's reward on its plate.</summary>
    public static RewardPickup SpawnReward(RewardKind kind, Vector2 position, Transform parent, RoomController room)
    {
        return Spawn(kind, position, parent, room, false);
    }

    private static RewardPickup Spawn(RewardKind kind, Vector2 position, Transform parent, RoomController room, bool chest)
    {
        if (kind == RewardKind.None)
        {
            return null;
        }

        HudArt art = HudArt.Default;
        GameObject go = new GameObject(chest ? "Chest" : $"Reward ({kind})");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        RewardPickup pickup = go.AddComponent<RewardPickup>();
        pickup.Kind = kind;
        pickup.Room = room;
        pickup.roomReward = !chest && room != null;
        pickup.ball = FindObjectOfType<Ball>();

        GameObject bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(go.transform, false);
        pickup.body = bodyGo.AddComponent<SpriteRenderer>();
        pickup.body.sortingLayerName = "Enemy";
        pickup.body.sortingOrder = 1;

        if (chest)
        {
            pickup.chestFrames = art != null ? art.Frames("Chest") : null;
            pickup.body.sprite = pickup.chestFrames != null && pickup.chestFrames.Length > 0 ? pickup.chestFrames[0] : RoomRewards.Icon(kind);
        }
        else
        {
            GameObject plateGo = new GameObject("Plate");
            plateGo.transform.SetParent(go.transform, false);
            pickup.plate = plateGo.AddComponent<SpriteRenderer>();
            pickup.plate.sortingLayerName = "Ground";
            pickup.plate.sortingOrder = 20;
            pickup.plateFrames = art != null ? art.Frames("RewardPlate") : null;
            if (pickup.plateFrames != null && pickup.plateFrames.Length > 0)
            {
                pickup.plate.sprite = pickup.plateFrames[0];
            }

            pickup.body.sprite = RoomRewards.Icon(kind);
        }

        SpriteFx.Spawn(SpriteFxDust(), position, 14f, "Enemy", 3);
        pickup.Apply();
        return pickup;
    }

    private static Sprite[] SpriteFxDust()
    {
        BossArt bossArt = BossArt.Default;
        return bossArt != null ? bossArt.Frames("Dust-Sheet_") : null;
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (!Collected && ball != null && !ball.IsFrozen && age > AppearTime
            && Vector2.Distance(ball.Body.position, transform.position) <= CollectRadius)
        {
            Collect();
        }

        Apply();
        if (Collected && collectedAt >= 0f && age - collectedAt > 0.6f)
        {
            Destroy(gameObject);
        }
    }

    /// <summary>Take it now (the ball rolled over it, or the hole ended with it still lying there).</summary>
    public void Collect()
    {
        if (Collected)
        {
            return;
        }

        Collected = true;
        collectedAt = age;
        GameFeel.Shake(0.12f);
        if (roomReward)
        {
            Room.RewardCollected = true;
            foreach (RewardSign sign in Room.GetComponentsInChildren<RewardSign>())
            {
                sign.Fade();
            }
        }

        OnCollected?.Invoke(this);
    }

    private void Apply()
    {
        float k = Mathf.Clamp01(age / AppearTime);
        float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
        transform.localScale = Vector3.one * Mathf.Max(0.01f, back);

        if (chestFrames != null && chestFrames.Length >= 3)
        {
            body.sprite = !Collected ? chestFrames[Mathf.FloorToInt(age * 2.5f) % 4 == 0 ? 1 : 0] : chestFrames[2];
        }
        else if (plate != null)
        {
            // The icon bobs a pixel over its plate; the plate's glow pulses.
            float bob = Mathf.FloorToInt(age / 0.45f) % 2 == 0 ? 0f : 1f / 16f;
            body.transform.localPosition = new Vector3(0f, 0.25f + bob, 0f);
            if (plateFrames != null && plateFrames.Length > 1)
            {
                plate.sprite = plateFrames[Mathf.FloorToInt(age / 0.4f) % plateFrames.Length];
            }
        }

        if (Collected)
        {
            float t = Mathf.Clamp01((age - collectedAt) / 0.6f);
            body.transform.localPosition += new Vector3(0f, t * 0.02f, 0f);
            Color c = Color.white;
            c.a = 1f - t;
            body.color = c;
            if (plate != null)
            {
                plate.color = c;
            }
        }
    }
}
