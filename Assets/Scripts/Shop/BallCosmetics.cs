using UnityEngine;

/// <summary>
/// Dresses the ball in what the player bought at the pro shop: the ball finish (roll and sink
/// frames, through BallVisuals.SetSkin), a hat (a sprite on the ball's visual, so it rides the
/// squash and stretch) and a trail (pooled particles dropped behind a moving ball). Re-applies
/// itself whenever the shop changes something, so the ball updates behind the shop screen.
/// Added at runtime by HoleManager (BallCosmetics.For).
/// </summary>
[RequireComponent(typeof(Ball))]
public class BallCosmetics : MonoBehaviour
{
    private const float TrailMinSpeed = 1.5f;
    /// <summary>A jump longer than this in one frame is a teleport, not movement: no trail across it.</summary>
    private const float TeleportDistance = 1.5f;

    private struct TrailStyle
    {
        public float Spacing;  // world units travelled between particles
        public float Fps;
        public float Jitter;   // random offset, world units

        public TrailStyle(float spacing, float fps, float jitter)
        {
            Spacing = spacing;
            Fps = fps;
            Jitter = jitter;
        }
    }

    private Ball ball;
    private BallVisuals visuals;
    private SpriteRenderer hat;

    private Sprite[][] trailVariants;
    private TrailStyle trailStyle;
    private int nextVariant;
    private float travelled;
    private Vector2 lastPosition;

    public static BallCosmetics For(Ball target)
    {
        BallCosmetics cosmetics = target.GetComponent<BallCosmetics>();
        return cosmetics != null ? cosmetics : target.gameObject.AddComponent<BallCosmetics>();
    }

    private void Awake()
    {
        ball = GetComponent<Ball>();
        visuals = GetComponent<BallVisuals>();
        lastPosition = transform.position;
    }

    private void OnEnable()
    {
        SaveData.OnShopChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        SaveData.OnShopChanged -= Apply;
    }

    /// <summary>Put on whatever is equipped now.</summary>
    public void Apply()
    {
        ShopArt art = ShopArt.Default;
        if (art == null || visuals == null)
        {
            return;
        }

        ShopItem skin = ShopCatalog.EquippedItem(ShopCategory.Ball);
        if (skin == null || skin.IsDefault)
        {
            visuals.SetSkin(null, null, null);
        }
        else
        {
            visuals.SetSkin(art.Frames($"Skin_{skin.Art}_X"), art.Frames($"Skin_{skin.Art}_Y"), art.Frames($"Skin_{skin.Art}_Sink"));
        }

        ShopItem hatItem = ShopCatalog.EquippedItem(ShopCategory.Hat);
        Sprite hatSprite = hatItem != null && !string.IsNullOrEmpty(hatItem.Art) ? art.Find("Hat_" + hatItem.Art) : null;
        if (hatSprite != null && hat == null && visuals.Visual != null)
        {
            GameObject go = new GameObject("Hat");
            go.transform.SetParent(visuals.Visual, false);
            hat = go.AddComponent<SpriteRenderer>();
        }

        if (hat != null)
        {
            hat.sprite = hatSprite;
            hat.gameObject.SetActive(hatSprite != null);
        }

        ShopItem trail = ShopCatalog.EquippedItem(ShopCategory.Trail);
        trailVariants = trail != null && !string.IsNullOrEmpty(trail.Art) ? TrailVariants(art, trail.Art) : null;
        trailStyle = StyleFor(trail != null ? trail.Art : "");
        travelled = 0f;
    }

    /// <summary>Every colour variant of a trail: Trail_[id]_0_0.., Trail_[id]_1_0.., ...</summary>
    public static Sprite[][] TrailVariants(ShopArt art, string trailId)
    {
        System.Collections.Generic.List<Sprite[]> variants = new System.Collections.Generic.List<Sprite[]>();
        for (int v = 0; ; v++)
        {
            Sprite[] frames = art.Frames($"Trail_{trailId}_{v}_");
            if (frames == null)
            {
                break;
            }

            variants.Add(frames);
        }

        return variants.Count > 0 ? variants.ToArray() : null;
    }

    private static TrailStyle StyleFor(string trailId)
    {
        switch (trailId)
        {
            case "Bubbles": return new TrailStyle(0.3f, 8f, 0.08f);
            case "Flame": return new TrailStyle(0.14f, 12f, 0.04f);
            case "Confetti": return new TrailStyle(0.18f, 9f, 0.1f);
            case "Rainbow": return new TrailStyle(0.07f, 10f, 0f);
            default: return new TrailStyle(0.22f, 10f, 0.08f); // Sparkle
        }
    }

    private void LateUpdate()
    {
        SpriteRenderer body = visuals != null ? visuals.Renderer : null;
        if (hat != null && hat.gameObject.activeSelf && body != null)
        {
            // Off while the ball is hidden (splash) or sinking into the cup.
            hat.enabled = body.enabled && !visuals.IsPlayingOneShot;
            hat.sortingLayerID = body.sortingLayerID;
            hat.sortingOrder = body.sortingOrder + 1;
        }

        UpdateTrail(body);
    }

    private void UpdateTrail(SpriteRenderer body)
    {
        Vector2 position = transform.position;
        Vector2 step = position - lastPosition;
        lastPosition = position;

        bool moving = ball.Body != null && ball.Body.velocity.magnitude >= TrailMinSpeed;
        if (trailVariants == null || body == null || !body.enabled || !moving || Time.timeScale <= 0f ||
            step.magnitude > TeleportDistance)
        {
            travelled = 0f;
            return;
        }

        float distance = step.magnitude;
        float from = trailStyle.Spacing - travelled; // how far along this step the next particle drops
        travelled += distance;
        while (travelled >= trailStyle.Spacing)
        {
            Vector2 at = position - step + step.normalized * Mathf.Min(from, distance) + Random.insideUnitCircle * trailStyle.Jitter;
            Spawn(at, body);
            travelled -= trailStyle.Spacing;
            from += trailStyle.Spacing;
        }
    }

    private void Spawn(Vector2 at, SpriteRenderer body)
    {
        Sprite[] frames = trailVariants[nextVariant % trailVariants.Length];
        nextVariant++;
        SpriteFx fx = SpriteFx.Spawn(frames, at, trailStyle.Fps, body.sortingLayerName, body.sortingOrder - 2);
        if (fx != null)
        {
            fx.transform.localScale = Vector3.one * BlessingProjectile.ArtScale; // the ball's pixel size
        }
    }
}
