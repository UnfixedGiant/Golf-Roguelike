using UnityEngine;

/// <summary>
/// Everything about how the ball looks (never how it moves):
///  - rolling animation driven by distance travelled, so frames always match speed
///  - spring-based squash and stretch (stretch with speed, squash on shots and impacts)
///  - dust puffs on shots and hard bounces, small shake on big wall hits
///  - a gold streak while it's fast enough to bowl through enemies unhurt
///  - ice chips behind it while the Slide ability is on
///  - a lob (Ball.Lob): the ball rises over its shadow and lands with a squash and dust
///  - one-shot animations that override rolling (sinking into the cup)
/// Damage flashing is handled by DamageFlash on the same object.
/// Works on a child "Visual" sprite so scaling it never touches the physics collider.
/// </summary>
[RequireComponent(typeof(Ball))]
public class BallVisuals : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Ball ball;
    [SerializeField] private Transform visual;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private HealthController health;

    [Header("Rolling")]
    [Tooltip("Frames for rolling left/right; played forwards when moving right.")]
    [SerializeField] private Sprite[] rollX;
    [Tooltip("Frames for rolling up/down; played forwards when moving up.")]
    [SerializeField] private Sprite[] rollY;
    [Tooltip("World distance per animation frame.")]
    [SerializeField] private float unitsPerFrame = 0.09f;

    [Header("Squash & Stretch")]
    [SerializeField] private float maxStretch = 0.18f;
    [SerializeField] private float speedForMaxStretch = 14f;
    [SerializeField] private float shotSquash = 0.3f;
    [SerializeField] private float impactSquash = 0.035f;
    [SerializeField] private float maxImpactSquash = 0.4f;
    [SerializeField] private float springStiffness = 320f;
    [SerializeField] private float springDamping = 16f;

    [Header("Impacts")]
    [SerializeField] private Sprite[] dustFrames;
    [SerializeField] private float dustFps = 18f;
    [SerializeField] private float dustMinImpact = 2.5f;
    [SerializeField] private float shakeMinImpact = 8f;
    [SerializeField] private float wallShake = 0.25f;

    [Header("Taking Damage")]
    [SerializeField] private float hurtShake = 0.5f;
    [SerializeField] private float hurtHitStop = 0.08f;

    private float squash;           // >0 stretched along the axis, <0 squashed
    private float squashVelocity;
    private bool axisIsX = true;
    private float axisLockTimer;
    private float rollDistanceX;
    private float rollDistanceY;
    private bool lastRollWasX = true;
    private Vector3 baseScale = Vector3.one;
    private Vector3 basePosition;
    private SpriteRenderer shadow;
    private TrailRenderer streak;
    private Vector3 streakFrom;
    private Sprite[] slideFrames;
    private float nextSlideChip;

    // One-shot override animation (e.g. sinking into the cup).
    private Sprite[] oneShotFrames;
    private float oneShotFps;
    private float oneShotTime;
    private bool hideAfterOneShot;

    // The scene's own frames, restored when a shop skin is taken off.
    private Sprite[] defaultRollX;
    private Sprite[] defaultRollY;

    public bool IsPlayingOneShot => oneShotFrames != null;

    /// <summary>The squashed and stretched sprite transform (hats ride on it).</summary>
    public Transform Visual => visual;
    public SpriteRenderer Renderer => spriteRenderer;

    /// <summary>A shop ball finish's sinking frames; null = the cup's own.</summary>
    public Sprite[] SinkFrames { get; private set; }

    private void Reset()
    {
        ball = GetComponent<Ball>();
        health = GetComponent<HealthController>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            visual = spriteRenderer.transform;
        }
    }

    private void Awake()
    {
        if (ball == null) ball = GetComponent<Ball>();
        if (health == null) health = GetComponent<HealthController>();
        if (visual == null && spriteRenderer != null) visual = spriteRenderer.transform;
        if (visual != null)
        {
            baseScale = visual.localScale;
            basePosition = visual.localPosition;
        }


        // A missing (null) frame would blank the ball for part of every roll; drop any.
        rollX = WithoutNulls(rollX);
        rollY = WithoutNulls(rollY);
        dustFrames = WithoutNulls(dustFrames);
        defaultRollX = rollX;
        defaultRollY = rollY;
        CreateStreak();
    }

    private const float StreakSeconds = 0.14f;
    /// <summary>Further than this in one frame is a teleport or a blink: no streak across it.</summary>
    private const float StreakMaxStep = 1.5f;

    private void CreateStreak()
    {
        streak = new GameObject("Bowl Streak").AddComponent<TrailRenderer>();
        streak.transform.SetParent(transform, false);
        streak.sharedMaterial = LightningArc.LineMaterial;
        streak.time = StreakSeconds;
        streak.minVertexDistance = 0.1f;
        streak.startWidth = 0.5f; // wider than the shop's trails, which are drawn over it
        streak.endWidth = 0.1f;
        streak.startColor = new Color32(0xfb, 0xf2, 0x36, 0xe0);
        streak.endColor = new Color32(0xdf, 0x71, 0x26, 0x00);
        streak.sortingLayerID = spriteRenderer.sortingLayerID;
        streak.sortingOrder = spriteRenderer.sortingOrder - 3;
        streak.emitting = false;
        streakFrom = transform.position;
    }

    /// <summary>Shows exactly when the ball wins a touch on speed alone (PlayerDamage.Overpowers).</summary>
    private void UpdateStreak()
    {
        if ((transform.position - streakFrom).sqrMagnitude > StreakMaxStep * StreakMaxStep)
        {
            streak.Clear();
        }

        streakFrom = transform.position;
        streak.emitting = !ball.IsAirborne && ball.Body.velocity.magnitude >= EnemyDifficulty.BowlThroughSpeed;
    }

    private void UpdateSlide()
    {
        if (!ball.IsSliding || ball.IsAirborne || Time.time < nextSlideChip)
        {
            return;
        }

        nextSlideChip = Time.time + 0.07f;
        slideFrames = slideFrames ?? HudArt.Default.Frames("IceChips");
        SpriteFx.Spawn(slideFrames, transform.position, 14f, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder - 1);
    }

    /// <summary>
    /// Swap in a ball finish from the pro shop (4 roll-x, 4 roll-y and the sink frames).
    /// Nulls put the scene's original ball back.
    /// </summary>
    public void SetSkin(Sprite[] skinRollX, Sprite[] skinRollY, Sprite[] skinSink)
    {
        skinRollX = WithoutNulls(skinRollX);
        skinRollY = WithoutNulls(skinRollY);
        bool valid = skinRollX != null && skinRollX.Length > 0 && skinRollY != null && skinRollY.Length > 0;
        rollX = valid ? skinRollX : defaultRollX;
        rollY = valid ? skinRollY : defaultRollY;
        SinkFrames = valid ? WithoutNulls(skinSink) : null;

        if (oneShotFrames == null && spriteRenderer != null)
        {
            Sprite[] frames = lastRollWasX ? rollX : rollY;
            if (frames != null && frames.Length > 0)
            {
                spriteRenderer.sprite = frames[0];
            }
        }
    }

    private static Sprite[] WithoutNulls(Sprite[] frames)
    {
        return frames == null ? null : System.Array.FindAll(frames, f => f != null);
    }

    private void OnEnable()
    {
        ball.OnShot += HandleShot;
        ball.OnBumped += HandleShot;
        ball.OnRedirected += HandleShot;
        ball.OnBraked += HandleBrake;
        ball.OnLanded += HandleLanded;
        ball.OnBounce += HandleBounce;
        if (health != null) health.OnDamaged.AddListener(HandleHurt);
    }

    private void OnDisable()
    {
        ball.OnShot -= HandleShot;
        ball.OnBumped -= HandleShot;
        ball.OnRedirected -= HandleShot;
        ball.OnBraked -= HandleBrake;
        ball.OnLanded -= HandleLanded;
        ball.OnBounce -= HandleBounce;
        if (health != null) health.OnDamaged.RemoveListener(HandleHurt);
    }

    private void Update()
    {
        if (visual == null || spriteRenderer == null)
        {
            return;
        }

        UpdateLoft();
        UpdateStreak();
        UpdateSlide();
        if (oneShotFrames != null)
        {
            UpdateOneShot();
            return;
        }

        Vector2 velocity = ball.Body.velocity;
        UpdateRoll(velocity);
        UpdateSquash(velocity);
    }

    /// <summary>Lift the sprite off the ground while the ball flies, with a shadow left where it really is.</summary>
    private void UpdateLoft()
    {
        visual.localPosition = basePosition + transform.InverseTransformVector(Vector3.up * ball.Loft);
        if (shadow == null)
        {
            if (!ball.IsAirborne)
            {
                return;
            }

            shadow = new GameObject("Lob Shadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(transform, false);
            shadow.sprite = HudArt.Default.Find("LobShadow");
            shadow.sortingLayerName = "Ability"; // over enemies and props, under the ball
        }

        shadow.enabled = ball.IsAirborne;
    }

    private void HandleLanded(float speed)
    {
        axisIsX = false;
        axisLockTimer = 0.1f;
        squash = -maxImpactSquash;
        squashVelocity = 0f;
    }

    /// <summary>Play frames once instead of the rolling animation, optionally hiding the ball after.</summary>
    public void PlayOneShot(Sprite[] frames, float fps, bool hideWhenDone)
    {
        frames = WithoutNulls(frames);
        if (frames == null || frames.Length == 0)
        {
            spriteRenderer.enabled = !hideWhenDone;
            return;
        }

        oneShotFrames = frames;
        oneShotFps = Mathf.Max(1f, fps);
        oneShotTime = 0f;
        hideAfterOneShot = hideWhenDone;
        squash = 0f;
        squashVelocity = 0f;
        visual.localScale = baseScale;
        spriteRenderer.sprite = frames[0];
    }

    /// <summary>Cancel any one-shot and make the ball visible again (new hole, respawn).</summary>
    public void ShowBall()
    {
        oneShotFrames = null;
        spriteRenderer.enabled = true;
        squash = 0f;
        squashVelocity = 0f;
        visual.localScale = baseScale;
        if (rollX != null && rollX.Length > 0)
        {
            spriteRenderer.sprite = rollX[0];
        }
    }

    private void UpdateOneShot()
    {
        oneShotTime += Time.deltaTime;
        int frame = Mathf.FloorToInt(oneShotTime * oneShotFps);

        if (frame < oneShotFrames.Length)
        {
            spriteRenderer.sprite = oneShotFrames[frame];
            return;
        }

        spriteRenderer.sprite = oneShotFrames[oneShotFrames.Length - 1];
        if (hideAfterOneShot)
        {
            spriteRenderer.enabled = false;
        }

        oneShotFrames = null;
    }

    private void UpdateRoll(Vector2 velocity)
    {
        Vector2 moved = velocity * Time.deltaTime;

        if (velocity.sqrMagnitude > 0.0001f)
        {
            lastRollWasX = Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y);
        }

        rollDistanceX += moved.x;
        rollDistanceY += moved.y;

        Sprite[] frames = lastRollWasX ? rollX : rollY;
        float distance = lastRollWasX ? rollDistanceX : rollDistanceY;

        if (frames == null || frames.Length == 0)
        {
            return;
        }

        int index = Mathf.FloorToInt(distance / unitsPerFrame);
        index = ((index % frames.Length) + frames.Length) % frames.Length;
        spriteRenderer.sprite = frames[index];
    }

    private void UpdateSquash(Vector2 velocity)
    {
        float dt = Time.deltaTime;
        float speed = velocity.magnitude;

        axisLockTimer -= dt;
        if (axisLockTimer <= 0f && speed > 0.5f)
        {
            axisIsX = Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y);
        }

        float target = Mathf.Clamp01(speed / speedForMaxStretch) * maxStretch;

        // Damped spring towards the speed-based stretch: impacts overshoot and wobble back.
        float accel = (target - squash) * springStiffness - squashVelocity * springDamping;
        squashVelocity += accel * dt;
        squash += squashVelocity * dt;
        squash = Mathf.Clamp(squash, -0.6f, 0.6f);

        float along = 1f + squash;
        float across = 1f / along; // keep the area roughly constant
        visual.localScale = axisIsX
            ? new Vector3(baseScale.x * along, baseScale.y * across, baseScale.z)
            : new Vector3(baseScale.x * across, baseScale.y * along, baseScale.z);
        visual.localScale *= 1f + 0.3f * ball.Loft; // closer to the camera
    }

    private void HandleShot(Vector2 launch)
    {
        axisIsX = Mathf.Abs(launch.x) >= Mathf.Abs(launch.y);
        axisLockTimer = 0.06f;
        squash = -shotSquash;
        squashVelocity = 0f;

        if (dustFrames != null && dustFrames.Length > 0)
        {
            Vector2 behind = (Vector2)transform.position - launch.normalized * 0.15f;
            SpriteFx.Spawn(dustFrames, behind, dustFps, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder - 1);
        }
    }

    /// <summary>The Stop item: squash along the way it was rolling and kick up dust in front.</summary>
    private void HandleBrake(Vector2 velocity)
    {
        axisIsX = Mathf.Abs(velocity.x) >= Mathf.Abs(velocity.y);
        axisLockTimer = 0.06f;
        squash = -shotSquash;
        squashVelocity = 0f;

        if (dustFrames != null && dustFrames.Length > 0)
        {
            Vector2 ahead = (Vector2)transform.position + velocity.normalized * 0.15f;
            SpriteFx.Spawn(dustFrames, ahead, dustFps, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder - 1);
        }
    }

    private void HandleBounce(Collision2D coll)
    {
        float impact = coll.relativeVelocity.magnitude;
        if (impact < 0.5f || coll.contactCount == 0)
        {
            return;
        }

        ContactPoint2D contact = coll.GetContact(0);

        // Squash along the contact normal, proportional to how hard we hit.
        axisIsX = Mathf.Abs(contact.normal.x) >= Mathf.Abs(contact.normal.y);
        axisLockTimer = 0.1f;
        squash = -Mathf.Min(impact * impactSquash, maxImpactSquash);
        squashVelocity = 0f;

        if (impact >= dustMinImpact && dustFrames != null && dustFrames.Length > 0)
        {
            // Behind the ball and pushed into the wall, so the puff never covers the (small) ball.
            Vector2 puff = contact.point - contact.normal * 0.12f;
            SpriteFx.Spawn(dustFrames, puff, dustFps, spriteRenderer.sortingLayerName, spriteRenderer.sortingOrder - 1);
        }

        if (impact >= shakeMinImpact)
        {
            GameFeel.Shake(wallShake * Mathf.Clamp01(impact / (ball.MaxPower + 0.01f)));
        }
    }

    private void HandleHurt()
    {
        GameFeel.Shake(hurtShake);
        GameFeel.HitStop(hurtHitStop);
    }
}
