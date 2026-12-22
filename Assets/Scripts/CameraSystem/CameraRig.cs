using Cinemachine;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.U2D;

/// <summary>
/// Builds and drives the Cinemachine camera:
///  - smooth damped follow of the ball with a little velocity look-ahead
///  - leans towards where the player is aiming (scaled by shot power), and halfway to where a lob will land
///  - confined to the level bounds (auto-detected from the wall tilemap, or set by the level generator)
///  - Pixel Perfect Camera so the 16 PPU art never shimmers
///  - trauma screen shake (CameraShake)
/// If no CameraRig exists in the scene one is created automatically at startup, so the
/// scene needs no manual setup. Add one yourself to tweak the values in the inspector.
/// </summary>
[DefaultExecutionOrder(-50)]
public class CameraRig : MonoBehaviour
{
    public static CameraRig Instance { get; private set; }

    [Header("Target")]
    [SerializeField] private Ball target;

    [Header("Framing")]
    [SerializeField] private float orthographicSize = 5f;
    [Tooltip("Seconds the camera takes to catch up. Higher = floatier.")]
    [SerializeField] private float damping = 0.35f;
    [SerializeField] private float lookaheadTime = 0.12f;
    [SerializeField] private float lookaheadSmoothing = 6f;
    [Tooltip("Fraction of the screen the ball can move in without the camera reacting.")]
    [SerializeField, Range(0f, 0.3f)] private float deadZone = 0.04f;

    [Header("Aim Lean")]
    [Tooltip("How far (world units) the camera leans towards the aim at full power.")]
    [SerializeField] private float aimLean = 1.5f;
    [Tooltip("Furthest it leans to show where a lob will land (the view reaches 5 units up and down, so the ball stays in it).")]
    [SerializeField] private float maxLobLean = 4f;
    [SerializeField] private float leanSmoothing = 6f;

    [Header("Bounds")]
    [Tooltip("Optional. Leave empty to build bounds from the wall tilemap.")]
    [SerializeField] private Collider2D bounds;
    [SerializeField] private bool autoBoundsFromTilemaps = true;
    [SerializeField] private float confinerDamping = 0.2f;

    [Header("Pixel Perfect")]
    [SerializeField] private bool pixelPerfect = true;
    [SerializeField] private int assetsPPU = 16;
    [Tooltip("Reference resolution: 288x160 at 16 PPU shows the same area as orthographic size 5.")]
    [SerializeField] private int referenceResolutionX = 288;
    [SerializeField] private int referenceResolutionY = 160;

    private CinemachineVirtualCamera vcam;
    private CinemachineConfiner2D confiner;
    private Transform followPoint;
    private Vector2 lean;
    private Vector2? focus;
    private float focusWeight;
    private Vector2 focusPull;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        // Also on every later scene load: a knockout restarts the run by reloading the scene.
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
        Spawn();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Spawn();
    }

    private static void Spawn()
    {
        if (FindObjectOfType<CameraRig>() == null && FindObjectOfType<Ball>() != null)
        {
            new GameObject("Camera Rig").AddComponent<CameraRig>();
        }
    }

    private void Awake()
    {
        Instance = this;

        if (target == null)
        {
            target = FindObjectOfType<Ball>();
        }

        Camera cam = Camera.main;
        if (cam == null || target == null)
        {
            Debug.LogWarning("CameraRig needs a Main Camera and a Ball in the scene.", this);
            enabled = false;
            return;
        }

        SetupCamera(cam);
        SetupVirtualCamera();

        if (bounds == null && autoBoundsFromTilemaps)
        {
            bounds = BuildBoundsFromTilemaps();
        }

        SetBounds(bounds);
        target.OnTeleported += HandleTeleport;
        SnapToTarget();
    }

    private void OnDestroy()
    {
        if (target != null)
        {
            target.OnTeleported -= HandleTeleport;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LateUpdate()
    {
        // Runs before the CinemachineBrain (execution order 100), after the ball's
        // interpolated transform has been updated for this frame.
        Vector2 leanTarget = Vector2.zero;
        if (target.IsAiming)
        {
            leanTarget = target.AimDirection
                * Mathf.Clamp(target.LobDistance(target.AimPower01) * 0.5f, target.AimPower01 * aimLean, maxLobLean);
        }

        float k = 1f - Mathf.Exp(-leanSmoothing * Time.unscaledDeltaTime);
        lean = Vector2.Lerp(lean, leanTarget, k);

        Vector2 ballPos = target.transform.position;
        // A boss arena pulls the view part of the way towards its middle, so more of it shows.
        Vector2 pullTarget = focus.HasValue ? (focus.Value - ballPos) * focusWeight : Vector2.zero;
        focusPull = Vector2.Lerp(focusPull, pullTarget, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
        followPoint.position = ballPos + lean + focusPull;
    }

    // ------------------------------------------------------------------ public API

    /// <summary>Confine the camera to a PolygonCollider2D / CompositeCollider2D (e.g. from the level generator).</summary>
    public void SetBounds(Collider2D newBounds)
    {
        bounds = newBounds;

        if (confiner == null)
        {
            return;
        }

        confiner.m_BoundingShape2D = bounds;
        confiner.enabled = bounds != null;
        confiner.InvalidateCache();
    }

    /// <summary>
    /// Zoom by changing the pixel-perfect reference resolution (the clubhouse shows more of the
    /// grounds). Keep it 16:9-friendly and a whole fraction of 1920x1080 so the art stays crisp,
    /// e.g. 384x216. The next scene load restores the default.
    /// </summary>
    public void SetReferenceResolution(int x, int y)
    {
        Camera cam = Camera.main;
        PixelPerfectCamera ppc = cam != null ? cam.GetComponent<PixelPerfectCamera>() : null;
        if (ppc != null)
        {
            ppc.refResolutionX = x;
            ppc.refResolutionY = y;
        }

        vcam.m_Lens.OrthographicSize = y * 0.5f / assetsPPU;
        confiner.InvalidateCache();
    }

    /// <summary>
    /// Lean the view <paramref name="weight"/> (0..1) of the way from the ball towards
    /// <paramref name="point"/> (a boss arena's middle); null lets go.
    /// </summary>
    public void SetFocus(Vector2? point, float weight = 0.5f)
    {
        focus = point;
        focusWeight = Mathf.Clamp01(weight);
    }

    /// <summary>
    /// Keep the view inside the hole's bounds (the default), or let it go past them: a boss fight's
    /// fixed view can reach beyond the hole's edge, where the walls tilemap is painted 10 tiles out.
    /// The next SetBounds (a new hole) turns the bounds back on.
    /// </summary>
    public void SetConfined(bool confined)
    {
        if (confiner == null)
        {
            return;
        }

        confiner.enabled = confined && bounds != null;
        confiner.InvalidateCache();
    }

    /// <summary>Back to the normal course zoom (after a boss fight's wider view).</summary>
    public void ResetReferenceResolution()
    {
        SetReferenceResolution(referenceResolutionX, referenceResolutionY);
    }

    /// <summary>Jump straight to the ball with no damping (new hole, respawn...).</summary>
    public void SnapToTarget()
    {
        lean = Vector2.zero;
        focusPull = Vector2.zero;
        Vector3 pos = target.transform.position;
        followPoint.position = pos;
        vcam.ForceCameraPosition(new Vector3(pos.x, pos.y, -10f), Quaternion.identity);
        vcam.PreviousStateIsValid = false;
    }

    // ------------------------------------------------------------------ setup

    private void SetupCamera(Camera cam)
    {
        // The camera used to be parented to the ball; Cinemachine now drives it instead.
        if (cam.transform.parent != null)
        {
            cam.transform.SetParent(null, true);
        }

        cam.transform.localScale = Vector3.one;
        cam.transform.rotation = Quaternion.identity;
        cam.orthographic = true;

        CinemachineBrain brain = GetOrAdd<CinemachineBrain>(cam.gameObject);
        brain.m_UpdateMethod = CinemachineBrain.UpdateMethod.LateUpdate;

        if (pixelPerfect)
        {
            PixelPerfectCamera ppc = GetOrAdd<PixelPerfectCamera>(cam.gameObject);
            ppc.assetsPPU = assetsPPU;
            ppc.refResolutionX = referenceResolutionX;
            ppc.refResolutionY = referenceResolutionY;
            ppc.upscaleRT = false;
            ppc.pixelSnapping = false;
            ppc.cropFrameX = false;
            ppc.cropFrameY = false;
            ppc.stretchFill = false;
        }
    }

    private void SetupVirtualCamera()
    {
        followPoint = new GameObject("Camera Follow Point").transform;
        followPoint.SetParent(transform, false);

        GameObject vcamGo = new GameObject("CM Follow Camera");
        vcamGo.transform.SetParent(transform, false);
        vcam = vcamGo.AddComponent<CinemachineVirtualCamera>();
        vcam.m_Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
        vcam.m_Lens.OrthographicSize = orthographicSize;
        vcam.m_Lens.NearClipPlane = 0.3f;
        vcam.m_Lens.FarClipPlane = 1000f;
        vcam.Follow = followPoint;

        CinemachineFramingTransposer body = vcam.AddCinemachineComponent<CinemachineFramingTransposer>();
        body.m_XDamping = damping;
        body.m_YDamping = damping;
        body.m_ZDamping = 0f;
        body.m_CameraDistance = 10f;
        body.m_LookaheadTime = lookaheadTime;
        body.m_LookaheadSmoothing = lookaheadSmoothing;
        body.m_DeadZoneWidth = deadZone;
        body.m_DeadZoneHeight = deadZone;
        body.m_SoftZoneWidth = 0.8f;
        body.m_SoftZoneHeight = 0.8f;

        // Order matters: pixel-perfect adjusts the lens before the confiner reads it.
        if (pixelPerfect)
        {
            vcamGo.AddComponent<Cinemachine.CinemachinePixelPerfect>();
        }

        confiner = vcamGo.AddComponent<CinemachineConfiner2D>();
        confiner.m_Damping = confinerDamping;

        vcamGo.AddComponent<CameraShake>();
    }

    private Collider2D BuildBoundsFromTilemaps()
    {
        Tilemap[] tilemaps = FindObjectsOfType<Tilemap>();
        bool hasWalls = false;
        foreach (Tilemap map in tilemaps)
        {
            hasWalls |= map.CompareTag("Wall");
        }

        bool any = false;
        Bounds world = default;
        foreach (Tilemap map in tilemaps)
        {
            if (hasWalls && !map.CompareTag("Wall"))
            {
                continue;
            }

            map.CompressBounds();
            if (map.cellBounds.size.x == 0 || map.cellBounds.size.y == 0)
            {
                continue;
            }

            Bounds local = map.localBounds;
            Vector3 min = map.transform.TransformPoint(local.min);
            Vector3 max = map.transform.TransformPoint(local.max);
            Bounds b = new Bounds();
            b.SetMinMax(Vector3.Min(min, max), Vector3.Max(min, max));

            if (!any)
            {
                world = b;
                any = true;
            }
            else
            {
                world.Encapsulate(b);
            }
        }

        if (!any)
        {
            return null;
        }

        // Unparented at the origin so the path below is in world space.
        GameObject go = new GameObject("Camera Bounds");
        PolygonCollider2D poly = go.AddComponent<PolygonCollider2D>();
        poly.pathCount = 1;
        poly.SetPath(0, new[]
        {
            new Vector2(world.min.x, world.min.y),
            new Vector2(world.max.x, world.min.y),
            new Vector2(world.max.x, world.max.y),
            new Vector2(world.min.x, world.max.y),
        });
        poly.isTrigger = true;
        poly.enabled = false; // only its shape is used by the confiner; keep it out of physics
        return poly;
    }

    private void HandleTeleport(Vector2 from, Vector2 to)
    {
        if (target.IsWarping)
        {
            return; // a short hop (a rabbit warren): let the camera glide there
        }

        Vector3 delta = to - from;
        followPoint.position += delta;
        vcam.OnTargetObjectWarped(followPoint, delta);
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }
}
