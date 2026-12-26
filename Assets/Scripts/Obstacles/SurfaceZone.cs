using UnityEngine;

/// <summary>
/// An area that changes how the ball behaves while the ball's centre is inside it: sand, rough,
/// water, ice, slopes and sprinkler spray all use this one component. It needs a trigger collider
/// (a TilemapCollider2D for painted surfaces, a BoxCollider2D for slopes and spray).
/// The ball looks zones up itself every physics step (Ball.UpdateSurfaces), so there is no
/// enter/exit bookkeeping and overlapping zones simply combine:
///   drag: the strongest wins, times the slickest below 1 (short grass, ice), but snow and slush cover any ice; shot power: the weakest wins, push: adds up, water: any.
/// </summary>
public class SurfaceZone : MonoBehaviour
{
    public enum SurfaceKind { Ground, Sand, Rough, Water, Slope, Spray, Creek, Ice, ThinIce, Chasm }

    [SerializeField] private SurfaceKind kind = SurfaceKind.Ground;

    [Tooltip("Multiplies the ball's rolling drag while inside.")]
    [SerializeField] private float dragMultiplier = 1f;

    [Tooltip("Multiplies the power of a shot taken from inside (sand: about 0.7).")]
    [SerializeField] private float shotPowerMultiplier = 1f;

    [Tooltip("Constant acceleration on the ball (units/s²), in this object's local space.")]
    [SerializeField] private Vector2 push;

    [Tooltip("Played where a shot is taken from inside this zone (sand puff).")]
    [SerializeField] private Sprite[] shotEffectFrames;

    [Tooltip("Played where the ball falls in (water splash).")]
    [SerializeField] private Sprite[] hazardEffectFrames;

    public SurfaceKind Kind => kind;
    /// <summary>The ball falls in: water, or a crevasse.</summary>
    public bool IsWater => kind == SurfaceKind.Water || kind == SurfaceKind.Chasm;
    public bool IsIce => kind == SurfaceKind.Ice || kind == SurfaceKind.ThinIce;
    public float DragMultiplier => dragMultiplier;
    public float ShotPowerMultiplier => shotPowerMultiplier;
    public Sprite[] ShotEffectFrames => shotEffectFrames;
    public Sprite[] HazardEffectFrames => hazardEffectFrames;

    /// <summary>The push in world space (follows the zone's rotation, e.g. a turning sprinkler).</summary>
    public Vector2 WorldPush => push == Vector2.zero ? Vector2.zero : (Vector2)transform.TransformDirection(push);

    public void Setup(SurfaceKind surfaceKind, float drag, float shotPower, Vector2 localPush,
                      Sprite[] shotEffect = null, Sprite[] hazardEffect = null)
    {
        kind = surfaceKind;
        dragMultiplier = drag;
        shotPowerMultiplier = shotPower;
        push = localPush;
        shotEffectFrames = shotEffect;
        hazardEffectFrames = hazardEffect;
    }
}
