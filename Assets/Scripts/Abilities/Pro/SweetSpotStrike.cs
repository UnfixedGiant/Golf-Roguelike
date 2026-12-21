using UnityEngine;

/// <summary>
/// Sweet Spot's state on the ball, added by SweetSpotAbility: how many boosted hits this shot has
/// left, and the ring that shows it. The bonus is lost when the ball stops, is hit again, or is put
/// somewhere else (water, a new hole); a rabbit warren keeps it.
/// </summary>
public class SweetSpotStrike : MonoBehaviour
{
    private const float Fps = 12f;

    private Ball ball;
    private SpriteRenderer aura;
    private Sprite[] frames;
    private int hitsLeft;

    public bool IsArmed => hitsLeft > 0;
    public float LaunchSpeed { get; private set; }

    private void Awake()
    {
        ball = GetComponent<Ball>();
        if (ball != null)
        {
            ball.OnStopped += Disarm;
            ball.OnTeleported += HandleTeleported;
        }
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnStopped -= Disarm;
            ball.OnTeleported -= HandleTeleported;
        }

        if (aura != null)
        {
            Destroy(aura.gameObject);
        }
    }

    public void Configure(Sprite[] auraFrames)
    {
        frames = auraFrames;
        if (aura != null || frames == null || frames.Length == 0)
        {
            return;
        }

        // Its own object, so the ball's squash never bends the ring.
        GameObject go = new GameObject("Sweet Spot Aura");
        go.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        aura = go.AddComponent<SpriteRenderer>();
        aura.sortingLayerName = AbilityUtil.FxSortingLayer;
        aura.enabled = false;
    }

    /// <summary>A shot was taken: <paramref name="hits"/> boosted hits (0 = not a full-power shot).</summary>
    public void Arm(int hits, float launchSpeed)
    {
        hitsLeft = hits;
        LaunchSpeed = launchSpeed;
    }

    /// <summary>An enemy was hit: use up one boosted hit. False if there was none.</summary>
    public bool Use()
    {
        if (hitsLeft <= 0)
        {
            return false;
        }

        hitsLeft--;
        return true;
    }

    private void Disarm() => hitsLeft = 0;

    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        if (!ball.IsWarping)
        {
            Disarm();
        }
    }

    private void LateUpdate()
    {
        if (aura == null)
        {
            return;
        }

        aura.enabled = IsArmed && ball != null && !ball.IsFrozen;
        if (aura.enabled)
        {
            aura.sprite = frames[Mathf.FloorToInt(Time.time * Fps) % frames.Length];
            aura.transform.position = transform.position;
        }
    }
}
