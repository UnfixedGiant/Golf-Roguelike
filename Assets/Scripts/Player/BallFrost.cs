using UnityEngine;

/// <summary>
/// Frost on the ball (Glacier): winter enemies' hits fill it, and it drains after a moment without any. Full, it
/// freezes the ball solid for a while: no shots, it slides freely, and it takes less damage. Fire blessings
/// slow the build-up and a hot spring clears it. Added to the ball by the first frosty hit.
/// </summary>
public class BallFrost : MonoBehaviour
{
    public const float Full = 100f;
    public const float FreezeSeconds = 1.5f;
    public const float FrozenDamageTaken = 0.7f;
    private const float DrainDelay = 2f;
    private const float DrainPerSecond = 20f;
    private const float FireCut = 0.15f; // per Fire blessing
    private const float MaxFireCut = 0.45f;

    private Ball ball;
    private HealthController health;
    private BallAbilities blessings;
    private SpriteRenderer ring;
    private SpriteRenderer shell;
    private Sprite[] ringFrames;
    private float drainAt;
    private float thawAt;

    public float Amount { get; private set; }

    public static void Add(Ball ball, float amount)
    {
        (ball.TryGetComponent(out BallFrost frost) ? frost : ball.gameObject.AddComponent<BallFrost>()).Gain(amount);
    }

    public static void Clear(Ball ball)
    {
        if (ball.TryGetComponent(out BallFrost frost))
        {
            frost.Thaw();
        }
    }

    private void Awake()
    {
        ball = GetComponent<Ball>();
        health = GetComponent<HealthController>();
        blessings = GetComponent<BallAbilities>();
        ringFrames = HudArt.Default.Frames("FrostRing");
        ring = MakePart("Frost Ring", 9);
        shell = MakePart("Frost Shell", 8);
        shell.sprite = HudArt.Default.Find("FrostShell");
        health.DamageFilters.Add(Harden);
        ball.OnTeleported += HandleTeleported;
    }

    private void OnDestroy()
    {
        health.DamageFilters.Remove(Harden);
        ball.OnTeleported -= HandleTeleported;
    }

    private SpriteRenderer MakePart(string partName, int order)
    {
        SpriteRenderer sr = new GameObject(partName).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(transform, false);
        sr.sortingLayerName = "Player";
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    private float Harden(float damage) => ball.IsIced ? damage * FrozenDamageTaken : damage;

    /// <summary>A new hole or a splash starts clean; short hops (a warren, Drop) keep the frost.</summary>
    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        if (!ball.IsWarping)
        {
            Thaw();
        }
    }

    private void Gain(float amount)
    {
        if (ball.IsIced)
        {
            return;
        }

        int fire = blessings != null ? blessings.CountOf(BlessingElement.Fire) : 0;
        Amount += amount * (1f - Mathf.Min(fire * FireCut, MaxFireCut));
        drainAt = Time.time + DrainDelay;
        if (Amount >= Full)
        {
            Amount = Full;
            ball.IsIced = true;
            thawAt = Time.time + FreezeSeconds;
            GameFeel.Shake(0.25f);
        }
    }

    private void Thaw()
    {
        Amount = 0f;
        ball.IsIced = false;
    }

    private void Update()
    {
        if (ball.IsIced)
        {
            if (Time.time >= thawAt)
            {
                Thaw();
            }
        }
        else if (Time.time >= drainAt)
        {
            Amount = Mathf.MoveTowards(Amount, 0f, DrainPerSecond * Time.deltaTime);
        }
    }

    private void LateUpdate()
    {
        bool inPlay = !ball.IsFrozen;
        ring.enabled = inPlay && Amount > 0f;
        shell.enabled = inPlay && ball.IsIced;
        if (ring.enabled)
        {
            ring.sprite = ringFrames[Mathf.Min((int)(Amount / Full * ringFrames.Length), ringFrames.Length - 1)];
            ring.transform.rotation = shell.transform.rotation = Quaternion.identity; // the ball may spin
        }
    }
}
