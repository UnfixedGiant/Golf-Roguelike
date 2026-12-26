using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Golf ball movement.
/// - Slingshot aiming: press anywhere, pull back, release. Right click / Esc cancels.
/// - Power follows an ease-in curve so short putts are easy to control.
/// - Low drag while rolling fast, extra braking at low speed, then a clean snap to a stop.
/// - A shot released while the ball is still settling is buffered and fires once it is ready.
/// - A kill by the ball itself makes it ready at once, however fast it's rolling.
/// - Space uses the equipped ability (SpaceItems, picked in the clubhouse): Bump pushes the ball towards the
///   mouse, Stop brings it to a dead stop, and so on. None is a stroke; each has its own cooldown.
/// - The equipped club (Clubs, picked in the clubhouse) changes the shot: the Driver hits harder, the Iron
///   holds its pace after a kill, and the Wedge lobs the ball (<see cref="Lob"/>).
/// Visuals, abilities and the aim preview live in BallVisuals, BallAbilities and AimPreview.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class Ball : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody2D rb;

    [Header("Shot")]
    [Tooltip("Launch speed (units per second) of a full-power shot.")]
    [SerializeField] private float maxPower = 14f;
    [Tooltip("How far the mouse must be pulled back (world units) for a full-power shot.")]
    [SerializeField] private float maxDragDistance = 3f;
    [Tooltip("Pulls shorter than this are ignored, so a plain click never fires a shot.")]
    [SerializeField] private float minDragDistance = 0.25f;
    [Tooltip("Maps pull distance (0-1) to shot power (0-1). Ease-in gives finer control over short putts.")]
    [SerializeField] private AnimationCurve powerCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 0.5f),
        new Keyframe(1f, 1f, 1.6f, 0f));
    [Tooltip("Lowest power once past the dead zone, so the smallest shot still moves the ball.")]
    [SerializeField, Range(0f, 1f)] private float minPower01 = 0.06f;

    [Header("Rolling")]
    [SerializeField] private float rollingDrag = 0.6f;
    [Tooltip("Below this speed extra braking blends in so the ball settles instead of creeping.")]
    [SerializeField] private float settleSpeed = 1.2f;
    [SerializeField] private float settleDrag = 3.5f;
    [Tooltip("Below this speed the ball snaps to a full stop.")]
    [SerializeField] private float stopSpeed = 0.12f;
    [Tooltip("Below this speed the ball has all but stopped and can always be hit.")]
    [SerializeField] private float restSpeed = 0.5f;
    [Tooltip("A ball still rolling slower than this can be hit again, once the rolling-shot cooldown has passed " +
             "(a full shot launches at 14, so 3 is about a fifth of full speed).")]
    [SerializeField] private float readySpeed = 3f;
    [Tooltip("Seconds after a shot before a still-rolling ball can be hit again, so weak taps can't be spammed.")]
    [SerializeField] private float rollingShotCooldown = 1f;
    [Tooltip("On The Move favor: raises the rolling-shot speed to this (0 = no favor).")]
    [SerializeField] private float rollingShotSpeed = 0f;

    [Header("Input")]
    [Tooltip("A shot released while the ball is still settling fires as soon as it is ready, if that happens within this many seconds.")]
    [SerializeField] private float inputBufferTime = 0.4f;

    [Header("Space Item")]
    [Tooltip("Key that uses the ability picked in the clubhouse. It isn't a stroke.")]
    [SerializeField] private KeyCode spaceKey = KeyCode.Space;
    [Tooltip("Speed (units per second) a bump adds towards the mouse (a full shot launches at 14).")]
    [SerializeField] private float bumpSpeed = 4f;

    // Aim state, read by AimPreview / CameraRig / BallVisuals.
    public bool IsAiming { get; private set; }
    public Vector2 AimDirection { get; private set; } = Vector2.right;
    public float AimPower01 { get; private set; }

    /// <summary>
    /// Can the ball be hit right now? Always once it has all but stopped. While it's still rolling,
    /// once it's slower than RollingReadySpeed and the rolling-shot cooldown since the last shot has
    /// passed (so a weak tap can't be followed by another every frame). On The Move raises the speed.
    /// The ball's own kill (or a One-Timer's bounce) skips the wait, for one shot.
    /// </summary>
    public bool IsReady
    {
        get
        {
            if (IsAirborne || IsIced)
            {
                return false;
            }

            float speed = rb.velocity.magnitude;
            if (killReady || speed <= restSpeed)
            {
                return true;
            }

            float cooldown = rollingShotCooldown * (HasDriverWait ? Clubs.DriverCooldown : Club == Club.HockeyStick ? Clubs.HockeyCooldown : 1f)
                * (ClubUpgrades.Has(ClubUpgrade.LongPutter) ? ClubUpgrades.LongPutterCooldown : 1f);
            return speed <= RollingReadySpeed && Time.time >= lastShotTime + cooldown;
        }
    }

    public bool IsStopped { get; private set; } = true;
    /// <summary>Out of play: frozen by the hole (SetFrozen), underground in a rabbit warren (Burrow), or carried off (StartCarry).</summary>
    public bool IsFrozen => frozen || burrowed || IsCarried;
    /// <summary>A Magpie has it. Out of play, but Bump and Stop still work (they break it free) and blessings keep firing.</summary>
    public bool IsCarried { get; private set; }
    /// <summary>Frozen solid by frost (BallFrost sets it): it can't be shot, and slides as if on ice.</summary>
    public bool IsIced { get; set; }
    /// <summary>
    /// Flying over the ground (<see cref="Lob"/>): enemies, their attacks, surfaces, the cup and low props all miss it.
    /// Only walls and tall props still stop it.
    /// </summary>
    public bool IsAirborne { get; private set; }
    /// <summary>Nothing on the ground can touch it: out of play, or in the air.</summary>
    public bool IsOutOfReach => IsFrozen || IsAirborne;
    /// <summary>How high it's flying, in world units (0 on the ground).</summary>
    public float Loft
    {
        get
        {
            if (!IsAirborne)
            {
                return 0f;
            }

            float left = Mathf.Max(0f, flightLeft - (Time.time - Time.fixedTime)); // smooth between physics steps
            return loftHeight * Mathf.Sin(Mathf.PI * Mathf.Clamp01(left / flightTime));
        }
    }

    /// <summary>True while the ball is moved by a short hop (a warren): the camera glides instead of snapping.</summary>
    public bool IsWarping { get; private set; }
    public int Strokes { get; private set; }
    public float MaxPower => maxPower;
    /// <summary>Power (0-1) from which a shot counts as full power (Sweet Spot, the Pure Strike achievement).</summary>
    public const float FullPower = 0.9f;
    /// <summary>Power (0-1) the last shot was pulled back to, before surfaces and favors.</summary>
    public float LastShotPower01 { get; private set; }
    public Rigidbody2D Body => rb;

    // Hooks for upgrades (favors). Surfaces have their own multipliers below, so the two never fight.
    public float PowerMultiplier { get; set; } = 1f;
    public float DragMultiplier { get; set; } = 1f;
    /// <summary>A rolling ball slower than this can be hit again (after the cooldown): the base speed or the favor's.</summary>
    public float RollingReadySpeed => RollingReadySpeedWith(rollingShotSpeed);
    /// <summary>What RollingReadySpeed would be with this much from On The Move (its card shows it).</summary>
    public float RollingReadySpeedWith(float favorSpeed) =>
        Mathf.Max(readySpeed, favorSpeed) * (HasDriverWait ? Clubs.DriverReadySpeed : Club == Club.HockeyStick ? Clubs.HockeyReadySpeed : 1f)
        * (ClubUpgrades.Has(ClubUpgrade.LongPutter) ? ClubUpgrades.LongPutterReadySpeed : 1f);
    private bool HasDriverWait => Club == Club.Driver && !ClubUpgrades.Has(ClubUpgrade.LightShaft);
    /// <summary>On The Move favor: raises the rolling-shot speed to this (0 = no favor).</summary>
    public float RollingShotSpeed { get => rollingShotSpeed; set => rollingShotSpeed = Mathf.Max(0f, value); }
    /// <summary>On The Move favor: seconds after a shot before a still-rolling ball can be hit again.</summary>
    public float RollingShotCooldown { get => rollingShotCooldown; set => rollingShotCooldown = Mathf.Max(0f, value); }

    /// <summary>
    /// Wall bounce of the ball's physics material (Rubber Core favor). Setting it swaps in a copy
    /// of the material, so the shared asset is never changed.
    /// </summary>
    public float Bounciness
    {
        get => ballCollider != null && ballCollider.sharedMaterial != null ? ballCollider.sharedMaterial.bounciness : 0f;
        set
        {
            if (ballCollider == null)
            {
                return;
            }

            PhysicsMaterial2D current = ballCollider.sharedMaterial;
            PhysicsMaterial2D copy = new PhysicsMaterial2D("Ball (Run)")
            {
                friction = current != null ? current.friction : 0f,
                bounciness = value,
            };
            ballCollider.sharedMaterial = copy;
        }
    }

    // Surfaces under the ball (SurfaceZone), refreshed every physics step.
    /// <summary>How strong a shot from here would be (sand: about 0.7). The aim preview uses it too.</summary>
    public float SurfacePowerMultiplier => powerZone != null ? powerZone.ShotPowerMultiplier : 1f;
    public float SurfaceDragMultiplier { get; private set; } = 1f;
    /// <summary>The ball is on sand (even if it ignores it).</summary>
    public bool OnSand { get; private set; }
    /// <summary>Bunker Buster relic: sand neither slows the ball nor weakens its shots.</summary>
    public bool IgnoresSand { get; set; }
    /// <summary>Set every physics step by Black Ice while the ball is on ice it laid. 1 = no ice.</summary>
    public float IceDragMultiplier { get; set; } = 1f;
    public Vector2 SurfacePush { get; private set; }
    /// <summary>
    /// Wind on the ball (units/s²), set every physics step by whatever blows (The Windsock). Like a
    /// slope, it keeps the ball from snapping to a stop. Whoever sets it clears it when it stops.
    /// </summary>
    public Vector2 WindPush { get; set; }
    /// <summary>Where the last shot was taken from: the water hazard puts the ball back here.</summary>
    public Vector2 LastShotPosition { get; private set; }
    /// <summary>What Space does (set from SpaceItems.Equipped when the ball starts).</summary>
    public SpaceItem SpaceItem { get; set; } = SpaceItem.Bump;
    public KeyCode SpaceKey => spaceKey;
    /// <summary>What shots are hit with (set from Clubs.Equipped when the ball starts).</summary>
    public Club Club { get; set; }
    /// <summary>Seconds the equipped ability takes to recharge.</summary>
    public float SpaceCooldown => SpaceItems.Cooldown(SpaceItem) * SpaceCooldownMultiplier;
    /// <summary>The Second Caddie relic shortens every ability's cooldown.</summary>
    public float SpaceCooldownMultiplier { get; set; } = 1f;
    /// <summary>The Space item's cooldown, 0 = ready, 1 = just used.</summary>
    public float SpaceCooldown01 => Mathf.Clamp01(SpaceCooldownLeft / SpaceCooldown);
    /// <summary>Seconds until the Space item can be used again (0 = ready).</summary>
    public float SpaceCooldownLeft => Mathf.Max(0f, nextSpaceTime - Time.time);

    /// <summary>
    /// Where the water hazard should put the ball back: the last shot position, or the last spot the
    /// ball's centre was on dry ground if that is in water now (so a respawn can never loop) or outside
    /// the fight the ball is locked in.
    /// </summary>
    public Vector2 RespawnPosition => IsUnsafeAt(LastShotPosition) || LockedOutOf(LastShotPosition) ? lastDryPosition : LastShotPosition;

    public event Action<Vector2> OnShot;            // launch velocity
    public event Action OnStopped;
    public event Action<Collision2D> OnBounce;
    public event Action<Vector2, Vector2> OnTeleported; // from, to
    /// <summary>A bump (Space) pushed the ball: the velocity it added. Not a shot, so OnShot doesn't fire.</summary>
    public event Action<Vector2> OnBumped;
    /// <summary>A relic turned the ball or sped it up (Redirect): its new velocity. Not a shot.</summary>
    public event Action<Vector2> OnRedirected;
    /// <summary>Stop (Space) halted the ball: the velocity it had.</summary>
    public event Action<Vector2> OnBraked;
    /// <summary>A lob came down on dry ground: the speed its landing hits at (PlayerDamage deals it).</summary>
    public event Action<float> OnLanded;
    /// <summary>The ability was used: the HUD pops its icon.</summary>
    public event Action<SpaceItem> OnSpaceItemUsed;
    /// <summary>The ball rolled into water. Raised once; cleared by Teleport.</summary>
    public event Action<SurfaceZone> OnHazard;

    private static readonly Collider2D[] SurfaceHits = new Collider2D[16];
    private ContactFilter2D surfaceFilter;
    private SurfaceZone powerZone;
    private bool frozen;
    private bool burrowed;
    private Coroutine burrowRoutine;
    private Vector2 carriedFrom;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private Collider2D ballCollider;
    private bool hazardPending;
    private Vector2 lastDryPosition;

    private Camera cam;
    private Vector2 aimAnchorScreen;
    private bool hasBufferedShot;
    private Vector2 bufferedDirection;
    private float bufferedPower01;
    private float bufferExpiresAt;
    private float shotGraceTimer;
    private float lastShotTime = float.NegativeInfinity;
    private bool killReady; // the ball has killed something since the last shot, and hasn't stopped
    private float nextSpaceTime = float.NegativeInfinity;
    private int lastPausedFrame = -10;
    private float glideUntil = float.NegativeInfinity; // the Iron: no slowing down until then
    private float slideUntil = float.NegativeInfinity; // the Slide ability: the same, on the ground only
    private float flightTime;
    private float flightLeft;
    private float loftHeight;
    private float landingSpeed;
    private bool skipsOn; // Skip Shot: this lob hops on once it lands
    private readonly List<Collider2D> flownOver = new List<Collider2D>(); // low props it passes over in the air

    /// <summary>The Iron is holding the ball's pace after a kill.</summary>
    public bool IsGliding => Time.time < glideUntil;
    /// <summary>The Slide ability is on. Apart from IsGliding, so the Iron's upgrades don't act on it.</summary>
    public bool IsSliding => Time.time < slideUntil;
    /// <summary>Hat Trick: shots taken since the ball last lay still, this one included.</summary>
    public int ShotsInARow { get; private set; }
    /// <summary>Follow Up: kills made while already gliding, since the ball last stopped.</summary>
    public int GlideKills { get; private set; }

    /// <summary>Everything but speed that scales the rolling drag. The air has only the ball's own.</summary>
    private float DragScale => IsGliding ? 0f
        : IsAirborne ? DragMultiplier
        : IsSliding ? 0f
        : RollingDragScale;
    private float RollingDragScale => DragMultiplier * SurfaceDragMultiplier * IceDragMultiplier * (IsIced ? 0.25f : 1f);

    private void Reset()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void Awake()
    {
        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }

        ballCollider = System.Array.Find(GetComponents<Collider2D>(), c => !c.isTrigger); // the solid one that bounces off walls

        surfaceFilter = new ContactFilter2D { useTriggers = true };
        LastShotPosition = rb.position;
        lastDryPosition = rb.position;
    }

    private void Start()
    {
        cam = Camera.main;
        SpaceItem = SpaceItems.Equipped;
        Club = Clubs.Equipped;
    }

    private void OnEnable()
    {
        PlayerDamage.BallKilled += HandleBallKill;
    }

    private void OnDisable()
    {
        PlayerDamage.BallKilled -= HandleBallKill;
        EndFlight();
        CancelAim();
        hasBufferedShot = false;
        CancelBurrow();
        EndCarry();
    }

    private void Update()
    {
        // Menus such as the level-up screen pause the game with timeScale 0.
        if (Time.timeScale == 0f || cam == null || (IsFrozen && !IsCarried))
        {
            CancelAim();
            lastPausedFrame = Time.frameCount;
            return;
        }

        if (IsCarried)
        {
            HandleSpaceInput();
            return;
        }

        HandleAimInput();
        HandleBufferedShot();
        HandleSpaceInput();
    }

    private void FixedUpdate()
    {
        if (IsFrozen)
        {
            return;
        }

        UpdateFlight();
        UpdateSurfaces();
        if (SurfacePush != Vector2.zero)
        {
            rb.AddForce(SurfacePush * rb.mass);
        }

        if (WindPush != Vector2.zero && !IsAirborne)
        {
            rb.AddForce(WindPush * rb.mass);
        }

        float speed = rb.velocity.magnitude;

        if (shotGraceTimer > 0f)
        {
            // The launch impulse has only just been applied: don't brake or snap yet.
            shotGraceTimer -= Time.fixedDeltaTime;
            rb.drag = rollingDrag * DragScale;
            return;
        }

        float drag = speed < settleSpeed
            ? Mathf.Lerp(settleDrag, rollingDrag, speed / settleSpeed)
            : rollingDrag;
        rb.drag = drag * DragScale;

        // A slope or sprinkler keeps the ball moving: never snap it to a stop while it's pushed.
        if (!IsStopped && speed < stopSpeed && SurfacePush == Vector2.zero && WindPush == Vector2.zero)
        {
            rb.velocity = Vector2.zero;
            rb.angularVelocity = 0f;
            IsStopped = true;
            killReady = false;
            GlideKills = 0;
            slideUntil = float.NegativeInfinity;
            OnStopped?.Invoke();
        }
        else if (IsStopped && speed >= stopSpeed)
        {
            IsStopped = false; // knocked by an enemy or hazard
        }
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        OnBounce?.Invoke(coll);
    }

    // ------------------------------------------------------------------ surfaces

    /// <summary>Combine every SurfaceZone under the ball's centre (see SurfaceZone for the rules).</summary>
    private void UpdateSurfaces()
    {
        if (IsAirborne)
        {
            SurfaceDragMultiplier = 1f;
            SurfacePush = Vector2.zero;
            powerZone = null;
            OnSand = false;
            return;
        }

        int count = Physics2D.OverlapPoint(rb.position, surfaceFilter, SurfaceHits);

        float drag = 1f;
        float slick = 1f; // short grass takes its share off whatever else is there
        float ice = 1f;   // so does ice, but not from under (or over) snow
        Vector2 push = Vector2.zero;
        SurfaceZone weakest = null;
        SurfaceZone water = null;
        bool shaky = false;
        OnSand = false;

        for (int i = 0; i < count; i++)
        {
            if (!SurfaceHits[i].TryGetComponent(out SurfaceZone zone) || !zone.isActiveAndEnabled)
            {
                continue;
            }

            if (zone.Kind == SurfaceZone.SurfaceKind.Sand)
            {
                OnSand = true;
                if (IgnoresSand)
                {
                    continue;
                }
            }

            drag = Mathf.Max(drag, zone.DragMultiplier);
            if (zone.IsIce)
            {
                ice = Mathf.Min(ice, zone.DragMultiplier);
            }
            else
            {
                slick = Mathf.Min(slick, zone.DragMultiplier);
            }

            push += zone.WorldPush;
            if (zone.ShotPowerMultiplier < 1f && (weakest == null || zone.ShotPowerMultiplier < weakest.ShotPowerMultiplier))
            {
                weakest = zone;
            }

            if (zone.IsWater)
            {
                water = zone;
            }

            shaky |= zone.Kind == SurfaceZone.SurfaceKind.Creek || zone.Kind == SurfaceZone.SurfaceKind.ThinIce;
        }

        SurfaceDragMultiplier = drag * (OnSand && !IgnoresSand ? slick : Mathf.Min(slick, ice));
        SurfacePush = push;
        powerZone = weakest;
        if (water == null && !shaky)
        {
            // Never a creek: its current would carry a respawned ball straight back. Nor thin ice: it may open.
            lastDryPosition = rb.position;
        }

        if (water != null && !hazardPending && OnHazard != null)
        {
            hazardPending = true;
            OnHazard.Invoke(water);
        }
    }

    /// <summary>The first active surface of a kind under this point, or null.</summary>
    private SurfaceZone SurfaceAt(Vector2 point, System.Predicate<SurfaceZone> wanted)
    {
        int count = Physics2D.OverlapPoint(point, surfaceFilter, SurfaceHits);
        for (int i = 0; i < count; i++)
        {
            if (SurfaceHits[i].TryGetComponent(out SurfaceZone zone) && zone.isActiveAndEnabled && wanted(zone))
            {
                return zone;
            }
        }

        return null;
    }

    /// <summary>Water or a creek's current under this point: no place to put the ball back after a splash.</summary>
    private bool IsUnsafeAt(Vector2 point) =>
        SurfaceAt(point, zone => zone.IsWater || zone.Kind == SurfaceZone.SurfaceKind.Creek) != null;

    /// <summary>The drag of the slickest ice under this point, 1 where there's none or snow covers it (the aim preview stretches over ice).</summary>
    public float IceSheetDragAt(Vector2 point)
    {
        float drag = 1f;
        int count = Physics2D.OverlapPoint(point, surfaceFilter, SurfaceHits);
        for (int i = 0; i < count; i++)
        {
            if (!SurfaceHits[i].TryGetComponent(out SurfaceZone zone) || !zone.isActiveAndEnabled)
            {
                continue;
            }

            if (zone.Kind == SurfaceZone.SurfaceKind.Sand && !IgnoresSand)
            {
                return 1f;
            }

            if (zone.IsIce)
            {
                drag = Mathf.Min(drag, zone.DragMultiplier);
            }
        }

        return drag;
    }

    /// <summary>In water, not flying over it.</summary>
    private bool InWater => !IsAirborne && IsWaterAt(rb.position);

    private bool IsWaterAt(Vector2 point) => SurfaceAt(point, zone => zone.IsWater) != null;

    // ------------------------------------------------------------------ input

    private void HandleAimInput()
    {
        if (PauseMenu.IsPaused)
        {
            return;
        }

        if (Input.GetMouseButtonDown(0) && !IsPointerOverUI())
        {
            IsAiming = true;
            aimAnchorScreen = Input.mousePosition;
            AimPower01 = 0f;
        }

        if (!IsAiming)
        {
            return;
        }

        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))
        {
            CancelAim();
            return;
        }

        UpdateAim(Input.mousePosition);

        if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0))
        {
            ReleaseAim();
        }
    }

    private void UpdateAim(Vector2 mouseScreen)
    {
        // Measure the pull in screen space (converted to world units) so the camera
        // leaning towards the aim can't feed back into the aim itself.
        float worldPerPixel = cam.orthographicSize * 2f / Screen.height;
        Vector2 pull = (aimAnchorScreen - mouseScreen) * worldPerPixel;
        float distance = pull.magnitude;

        if (distance < minDragDistance)
        {
            AimPower01 = 0f;
            return;
        }

        AimDirection = pull / distance;
        float t = Mathf.InverseLerp(minDragDistance, maxDragDistance, distance);
        AimPower01 = Mathf.Clamp(powerCurve.Evaluate(t), minPower01, 1f);
    }

    private void ReleaseAim()
    {
        IsAiming = false;

        if (AimPower01 <= 0f)
        {
            return; // released inside the dead zone: treat as a cancel
        }

        if (IsReady)
        {
            Shoot(AimDirection, AimPower01);
        }
        else
        {
            hasBufferedShot = true;
            bufferedDirection = AimDirection;
            bufferedPower01 = AimPower01;
            bufferExpiresAt = Time.time + inputBufferTime;
        }

        AimPower01 = 0f;
    }

    private void HandleBufferedShot()
    {
        if (!hasBufferedShot)
        {
            return;
        }

        if (IsReady)
        {
            hasBufferedShot = false;
            Shoot(bufferedDirection, bufferedPower01);
        }
        else if (Time.time > bufferExpiresAt)
        {
            hasBufferedShot = false;
        }
    }

    private void HandleSpaceInput()
    {
        // Space also presses the buttons on choice screens and in the shop: the press that closes
        // one (and restores timeScale) mustn't bump the ball in the same or the next frame.
        if (!Input.GetKeyDown(spaceKey) || PauseMenu.IsPaused || ChoiceScreen.AnyOpen || ShopScreen.IsOpen
            || Time.frameCount - lastPausedFrame <= 1)
        {
            return;
        }

        switch (SpaceItem)
        {
            case SpaceItem.Stop: Brake(); break;
            case SpaceItem.Block: Block(); break;
            case SpaceItem.DeepBreath: Breathe(); break;
            case SpaceItem.Drop: ReturnToLastShot(); break;
            case SpaceItem.Slide: Slide(); break;
            default: Bump((Vector2)cam.ScreenToWorldPoint(Input.mousePosition) - rb.position); break;
        }
    }

    /// <summary>Charged, and the ball is in play (or carried off by a Magpie).</summary>
    private bool CanUseSpace => (!IsFrozen || IsCarried) && Time.time >= nextSpaceTime && !InWater;

    private void SpaceUsed(SpaceItem item)
    {
        nextSpaceTime = Time.time + SpaceCooldown;
        OnSpaceItemUsed?.Invoke(item);
    }

    /// <summary>For a second, the next hit on the ball does nothing (the Block ability).</summary>
    public bool Block()
    {
        if (!CanUseSpace)
        {
            return false;
        }

        (TryGetComponent(out SpaceBlock block) ? block : gameObject.AddComponent<SpaceBlock>()).Raise();
        SpaceUsed(SpaceItem.Block);
        return true;
    }

    /// <summary>Slow everything down for a moment (the Deep Breath ability). Aiming is by the mouse, so it stays quick.</summary>
    public bool Breathe()
    {
        if (!CanUseSpace)
        {
            return false;
        }

        GameFeel.SlowTime(SpaceItems.BreathScale, SpaceItems.BreathSeconds);
        SpaceUsed(SpaceItem.DeepBreath);
        return true;
    }

    /// <summary>
    /// Lose no speed for a moment (the Slide ability), also through another shot. Does nothing, and costs no
    /// cooldown, while the ball is still or carried.
    /// </summary>
    public bool Slide()
    {
        if (!CanUseSpace || IsCarried || rb.velocity.magnitude < stopSpeed)
        {
            return false;
        }

        slideUntil = Time.time + SpaceItems.SlideSeconds;
        SpaceUsed(SpaceItem.Slide);
        return true;
    }

    /// <summary>One-Timer: the ball can be hit again at once, for one shot.</summary>
    public void SkipReadyWait() => killReady = true;

    /// <summary>
    /// Put the ball back where the last shot was taken, at rest (the Drop ability). Not a stroke, and the shot isn't
    /// taken back. Does nothing, and costs no cooldown, if it's there already, something now stands there, or that is
    /// outside the room the ball is locked in.
    /// </summary>
    public bool ReturnToLastShot()
    {
        Vector2 from = rb.position, spot = RespawnPosition;
        if (!CanUseSpace || (spot - from).sqrMagnitude < 0.1f || LockedOutOf(spot)
            || Physics2D.OverlapPoint(spot, Geometry.WallFilter, SurfaceHits) > 0)
        {
            return false;
        }

        Sprite[] puff = HudArt.Default.Frames("LobLand");
        AbilityUtil.SpawnSized(puff, from, 1.5f, 18f);
        IsWarping = true; // the camera glides back
        Teleport(spot);
        IsWarping = false;
        AbilityUtil.SpawnSized(puff, spot, 1.5f, 18f);
        SpaceUsed(SpaceItem.Drop);
        return true;
    }

    /// <summary>Is a fight locked in somewhere that doesn't contain <paramref name="spot"/>?</summary>
    private static bool LockedOutOf(Vector2 spot)
    {
        Vector2Int cell = Vector2Int.FloorToInt(spot);
        return System.Array.Exists(FindObjectsByType<RoomController>(FindObjectsSortMode.None),
                room => room.State == RoomController.RoomState.Fighting && !room.Rect.Contains(cell))
            || System.Array.Exists(FindObjectsByType<BossRoom>(FindObjectsSortMode.None),
                arena => (arena.State == BossRoom.BossState.Intro || arena.State == BossRoom.BossState.Fighting) && !arena.Rect.Contains(cell));
    }

    /// <summary>
    /// Push the ball <see cref="bumpSpeed"/> towards <paramref name="direction"/>, on top of how it's
    /// already rolling. Not a stroke: it doesn't count, move the water respawn point or fire OnShot.
    /// Returns false while it's cooling down.
    /// </summary>
    public bool Bump(Vector2 direction)
    {
        if (!CanUseSpace || direction.sqrMagnitude < 0.0001f)
        {
            return false;
        }

        Drop(); // out of a Magpie's claws
        Vector2 push = direction.normalized * bumpSpeed;
        rb.AddForce(push * rb.mass, ForceMode2D.Impulse);
        shotGraceTimer = 0.08f;
        IsStopped = false;
        OnBumped?.Invoke(push);
        SpaceUsed(SpaceItem.Bump);
        return true;
    }

    /// <summary>
    /// Stop the ball dead where it is (the Stop item). Not a stroke. Does nothing, and costs no
    /// cooldown, while the ball is already still, cooling down, out of play or in water. A slope,
    /// wind or creek still pushes it afterwards, as it would a ball at rest.
    /// </summary>
    public bool Brake()
    {
        Vector2 velocity = rb.velocity;
        if (!CanUseSpace || (velocity.magnitude < stopSpeed && !IsCarried))
        {
            return false;
        }

        Drop(); // out of a Magpie's claws
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        shotGraceTimer = 0f; // the next physics step settles it (IsStopped, OnStopped)
        OnBraked?.Invoke(velocity);
        SpaceUsed(SpaceItem.Stop);
        if (IsAirborne)
        {
            Land(); // drops straight down
        }

        return true;
    }

    public void CancelAim()
    {
        IsAiming = false;
        AimPower01 = 0f;
    }

    private static bool IsPointerOverUI()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    // ------------------------------------------------------------------ actions

    public void Shoot(Vector2 direction, float power01)
    {
        // The ball has rolled into water but the hazard check hasn't run yet (it runs in
        // FixedUpdate). Shooting now would record a wet LastShotPosition and the water
        // respawn would drop the ball straight back in, forever. The splash comes next step.
        if (InWater)
        {
            return;
        }

        EndFlight();
        glideUntil = float.NegativeInfinity;
        float speed = LaunchSpeed(power01);
        float lob = LobDistance(power01);
        Vector2 launch = direction.normalized * speed;

        LastShotPosition = rb.position;
        LastShotPower01 = Mathf.Clamp01(power01);
        if (powerZone != null && powerZone.ShotEffectFrames != null && powerZone.ShotEffectFrames.Length > 0)
        {
            SpriteFx.Spawn(powerZone.ShotEffectFrames, rb.position, 14f, "Player", -1); // sand puff
        }

        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.AddForce(launch * rb.mass, ForceMode2D.Impulse);

        shotGraceTimer = 0.08f;
        lastShotTime = Time.time;
        killReady = false;
        ShotsInARow = IsStopped ? 1 : ShotsInARow + 1;
        IsStopped = false;
        Strokes++;
        OnShot?.Invoke(launch);
        if (lob > 0f)
        {
            // Speed decays by the drag, so the share of the way flown sets the time in the air, whatever the power.
            Lob(lob, -Mathf.Log(1f - Clubs.WedgeShare) / (rollingDrag * DragMultiplier), speed * Clubs.WedgeLanding);
            skipsOn = ClubUpgrades.Has(ClubUpgrade.SkipShot);
        }
    }

    private float LaunchSpeed(float power01)
    {
        return maxPower * Mathf.Clamp01(power01) * PowerMultiplier * SurfacePowerMultiplier
            * (Club == Club.Driver ? Clubs.DriverLaunch : 1f)
            * (ClubUpgrades.Has(ClubUpgrade.SlapShot) && !IsStopped ? ClubUpgrades.SlapLaunch : 1f);
    }

    // ------------------------------------------------------------------ lobs and the Iron

    /// <summary>How far a shot from here would fly before it lands (the Wedge), or 0 if it would just roll.</summary>
    public float LobDistance(float power01)
    {
        return Club == Club.Wedge && power01 >= Clubs.WedgeMinPower
            ? LaunchSpeed(power01) * Clubs.WedgeShare / (rollingDrag * DragMultiplier)
            : 0f;
    }

    /// <summary>
    /// Take off for <paramref name="seconds"/>, at the speed the ball has (<paramref name="distance"/> only sets how
    /// high it looks). It lands hitting enemies as if it moved at <paramref name="hitSpeed"/>.
    /// </summary>
    public void Lob(float distance, float seconds, float hitSpeed)
    {
        if (IsFrozen || seconds <= 0f)
        {
            return;
        }

        EndFlight();
        IsAirborne = true;
        flightTime = flightLeft = seconds;
        loftHeight = Mathf.Clamp(distance * 0.15f, 0.4f, 1.4f);
        landingSpeed = hitSpeed;
        foreach (LowProp prop in FindObjectsByType<LowProp>(FindObjectsSortMode.None))
        {
            foreach (Collider2D low in prop.GetComponents<Collider2D>())
            {
                if (low.enabled)
                {
                    Physics2D.IgnoreCollision(ballCollider, low, true);
                    flownOver.Add(low);
                }
            }
        }
    }

    /// <summary>
    /// Fly <paramref name="tiles"/> on at the speed it has (a ski jump). It lands hitting enemies as if it moved at
    /// <paramref name="hitSpeed"/>.
    /// </summary>
    public void Jump(float tiles, float hitSpeed)
    {
        float drag = IsGliding ? 0f : rollingDrag * DragMultiplier;
        float speed = Mathf.Max(rb.velocity.magnitude, 0.01f);
        float share = Mathf.Min(tiles * drag / speed, 0.9f); // of the way it would roll, as in Shoot's lob
        Lob(tiles, drag > 0f ? -Mathf.Log(1f - share) / drag : tiles / speed, hitSpeed);
    }

    private void UpdateFlight()
    {
        if (!IsAirborne)
        {
            return;
        }

        // Skims on over a low prop until it's clear, so it doesn't come down inside one.
        if (flightLeft > 0.1f || rb.velocity.magnitude < 1f || !IsOverLowProp())
        {
            flightLeft -= Time.fixedDeltaTime;
        }

        if (flightLeft <= 0f)
        {
            Land();
        }
    }

    private bool IsOverLowProp()
    {
        return flownOver.Exists(low => low != null && low.enabled && ballCollider.Distance(low).isOverlapped);
    }

    private void Land()
    {
        bool skips = skipsOn;
        EndFlight();
        if (!IsWaterAt(rb.position)) // otherwise it just splashes, on this physics step
        {
            OnLanded?.Invoke(landingSpeed);
            float speed = rb.velocity.magnitude;
            if (skips && speed > restSpeed) // Stop drops it for good
            {
                Lob(speed * ClubUpgrades.SkipSeconds, ClubUpgrades.SkipSeconds, landingSpeed * ClubUpgrades.SkipLanding);
            }
        }
    }

    /// <summary>Back on the ground, without a landing hit.</summary>
    private void EndFlight()
    {
        IsAirborne = false;
        skipsOn = false;
        foreach (Collider2D low in flownOver)
        {
            if (low != null && ballCollider != null)
            {
                Physics2D.IgnoreCollision(ballCollider, low, false);
            }
        }

        flownOver.Clear();
    }

    private void HandleBallKill(HealthController enemy)
    {
        killReady = true;
        if (Club == Club.Iron)
        {
            GlideKills += IsGliding ? 1 : 0;
            glideUntil = Time.time + (ClubUpgrades.Has(ClubUpgrade.Forged) ? ClubUpgrades.ForgedGlide : Clubs.IronGlide);
        }
    }

    /// <summary>
    /// Send the ball off at <paramref name="velocity"/> mid-shot (relics such as Solid Core).
    /// Not a stroke: it doesn't count, move the water respawn point or fire OnShot. Returns false if
    /// the ball is out of play or in water.
    /// </summary>
    public bool Redirect(Vector2 velocity)
    {
        if (IsFrozen || velocity.sqrMagnitude < 0.0001f || InWater)
        {
            return false;
        }

        rb.velocity = velocity;
        rb.angularVelocity = 0f;
        shotGraceTimer = 0.08f;
        IsStopped = false;
        OnRedirected?.Invoke(velocity);
        return true;
    }

    /// <summary>
    /// Where the ball will come to rest if nothing gets in its way, by replaying the rolling and
    /// settling drag from FixedUpdate. Walls and bounces are ignored, so clamp the result to the
    /// area you care about (enemy spawns use it to stay clear of a ball that is still rolling).
    /// </summary>
    public Vector2 PredictRestPosition()
    {
        Vector2 position = rb.position;
        if (IsFrozen || IsStopped)
        {
            return position;
        }

        Vector2 velocity = rb.velocity;
        float dt = Time.fixedDeltaTime;
        float glide = (IsAirborne ? glideUntil : Mathf.Max(glideUntil, slideUntil)) - Time.time;
        float dragScale = IsAirborne ? DragMultiplier : RollingDragScale;

        for (int step = 0; step < 2000; step++)
        {
            float speed = velocity.magnitude;
            if (speed < stopSpeed)
            {
                break;
            }

            float drag = speed < settleSpeed
                ? Mathf.Lerp(settleDrag, rollingDrag, speed / settleSpeed)
                : rollingDrag;

            // Box2D's linear damping, as applied by the physics step.
            velocity *= 1f / (1f + (step * dt < glide ? 0f : dt * drag * dragScale));
            position += velocity * dt;
        }

        return position;
    }

    /// <summary>Move the ball instantly (water hazard respawn, next hole, ...).</summary>
    public void Teleport(Vector2 position)
    {
        CancelBurrow();
        EndCarry();
        EndFlight();
        glideUntil = float.NegativeInfinity;
        slideUntil = float.NegativeInfinity;
        killReady = false;
        GlideKills = 0;
        Vector2 from = rb.position;
        rb.position = position;
        transform.position = position;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        IsStopped = true;
        CancelAim();
        hasBufferedShot = false;
        hazardPending = false;
        SurfacePush = Vector2.zero;
        LastShotPosition = position;
        OnTeleported?.Invoke(from, position);
    }

    /// <summary>
    /// Take the ball out of play (sinking into the cup, hole transitions): no input, no physics.
    /// </summary>
    public void SetFrozen(bool frozen)
    {
        CancelBurrow();
        EndCarry();
        EndFlight();
        this.frozen = frozen;
        CancelAim();
        hasBufferedShot = false;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = !frozen;
        IsStopped = true;
    }

    /// <summary>
    /// Drop into a rabbit warren: hidden and out of play for <paramref name="seconds"/>, then out at
    /// <paramref name="exit"/> rolling at <paramref name="exitVelocity"/>. Not a stroke, and the water
    /// respawn point stays put. False if the ball is already out of play or in the air.
    /// </summary>
    public bool Burrow(Vector2 exit, Vector2 exitVelocity, float seconds)
    {
        if (IsOutOfReach || !isActiveAndEnabled)
        {
            return false;
        }

        burrowed = true;
        CancelAim();
        hasBufferedShot = false;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = false;
        SetHidden(true);
        burrowRoutine = StartCoroutine(BurrowRoutine(exit, exitVelocity, seconds));
        return true;
    }

    /// <summary>
    /// Blink to <paramref name="exit"/> without losing speed (Wormhole). False, and nothing happens, if it's
    /// inside something solid or over water or a creek. It's the same shot rolling on, so OnTeleported stays
    /// quiet: trails, circles and trick shots carry on, and the camera glides after it.
    /// </summary>
    public bool TryBlink(Vector2 exit)
    {
        if (IsFrozen || IsUnsafeAt(exit) || Physics2D.OverlapCircle(exit, 0.3f, Geometry.WallFilter, SurfaceHits) > 0)
        {
            return false;
        }

        rb.position = exit;
        transform.position = exit;
        return true;
    }

    private IEnumerator BurrowRoutine(Vector2 exit, Vector2 exitVelocity, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        burrowRoutine = null;
        EndBurrow();

        Vector2 from = rb.position;
        rb.position = exit;
        transform.position = exit;
        rb.velocity = exitVelocity;
        shotGraceTimer = 0.08f;
        IsStopped = false;
        IsWarping = true;
        OnTeleported?.Invoke(from, exit);
        IsWarping = false;
    }

    /// <summary>
    /// Picked up by a Magpie: it moves the ball with <see cref="CarryTo"/> until it calls
    /// <see cref="Drop"/>, or Bump or Stop breaks it free. False if the ball is already out of play or in the air.
    /// </summary>
    public bool StartCarry()
    {
        if (IsOutOfReach || !isActiveAndEnabled)
        {
            return false;
        }

        IsCarried = true;
        carriedFrom = rb.position;
        CancelAim();
        hasBufferedShot = false;
        rb.velocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = false;
        return true;
    }

    public void CarryTo(Vector2 position)
    {
        if (IsCarried)
        {
            rb.position = position;
            transform.position = position;
        }
    }

    /// <summary>Back in play where it is, at rest. The water respawn point stays put.</summary>
    public void Drop()
    {
        if (!IsCarried)
        {
            return;
        }

        EndCarry();
        IsStopped = false; // the next physics step settles it
        IsWarping = true;  // the camera followed it here already
        OnTeleported?.Invoke(carriedFrom, rb.position);
        IsWarping = false;
    }

    private void EndCarry()
    {
        if (IsCarried)
        {
            IsCarried = false;
            rb.simulated = !frozen;
        }
    }

    /// <summary>Back in play where the ball is (the hole froze or moved it mid-tunnel).</summary>
    private void CancelBurrow()
    {
        if (!burrowed)
        {
            return;
        }

        if (burrowRoutine != null)
        {
            StopCoroutine(burrowRoutine);
            burrowRoutine = null;
        }

        EndBurrow();
    }

    private void EndBurrow()
    {
        burrowed = false;
        rb.simulated = !frozen;
        SetHidden(false);
    }

    private void SetHidden(bool hidden)
    {
        if (hidden)
        {
            hiddenRenderers.Clear();
            foreach (Renderer r in GetComponentsInChildren<Renderer>())
            {
                if (r.enabled)
                {
                    r.enabled = false;
                    hiddenRenderers.Add(r);
                }
            }

            return;
        }

        foreach (Renderer r in hiddenRenderers)
        {
            if (r != null)
            {
                r.enabled = true;
            }
        }

        hiddenRenderers.Clear();
    }

    public void AddStrokes(int amount)
    {
        Strokes += amount;
    }

    public void ResetStrokes()
    {
        Strokes = 0;
    }
}
