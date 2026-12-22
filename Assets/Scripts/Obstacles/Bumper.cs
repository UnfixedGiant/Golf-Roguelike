using UnityEngine;

/// <summary>
/// Pinball bumper: the ball always leaves faster than it arrived, straight away from the centre.
/// Squashes (frames: idle, hit, rebound) when struck. Solid and on the Wall layer, so the aim
/// preview shows the bounce and wall-hit abilities trigger on it.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class Bumper : MonoBehaviour
{
    [Tooltip("Slowest the ball leaves a bumper at.")]
    [SerializeField] private float minKickSpeed = 8f;
    [Tooltip("Incoming speed is multiplied by this.")]
    [SerializeField] private float boost = 1.25f;
    [SerializeField] private float maxKickSpeed = 16f;
    [SerializeField] private float hitFrameTime = 0.07f;

    private Sprite[] frames;
    private SpriteRenderer sr;
    private float animTime = -1f;

    /// <summary>Fired each time the ball is kicked away (mushrooms puff spores on it).</summary>
    public event System.Action Kicked;

    /// <summary>Change the kick (a bounce mushroom kicks harder than a bumper).</summary>
    public void Configure(float boostFactor, float maxKick)
    {
        boost = boostFactor;
        maxKickSpeed = maxKick;
    }

    public static Bumper Create(Transform parent, Vector2 position, Sprite[] frames)
    {
        GameObject go = new GameObject("Bumper");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        ObstacleUtil.MakeSolid(go, true);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        ObstacleUtil.SortOnGround(sr);
        go.AddComponent<CircleCollider2D>().radius = 0.34f;

        Bumper bumper = go.AddComponent<Bumper>();
        bumper.frames = frames;
        bumper.sr = sr;
        bumper.ShowFrame(0);
        return bumper;
    }

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        Rigidbody2D body = coll.rigidbody;
        if (body == null || !coll.gameObject.CompareTag("Player"))
        {
            return;
        }

        Vector2 away = body.position - (Vector2)transform.position;
        if (away.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float speed = Mathf.Clamp(coll.relativeVelocity.magnitude * boost, minKickSpeed, maxKickSpeed);
        body.velocity = away.normalized * speed;

        animTime = 0f;
        ShowFrame(1);
        GameFeel.Shake(0.12f);
        Kicked?.Invoke();
    }

    private void Update()
    {
        if (animTime < 0f)
        {
            return;
        }

        animTime += Time.deltaTime;
        int frame = Mathf.FloorToInt(animTime / hitFrameTime) + 1;
        if (frame >= 3)
        {
            animTime = -1f;
            frame = 0;
        }

        ShowFrame(frame);
    }

    private void ShowFrame(int index)
    {
        if (frames != null && index < frames.Length && sr != null)
        {
            sr.sprite = frames[index];
        }
    }
}

/// <summary>Shared setup for the obstacle objects CourseGenerator spawns.</summary>
public static class ObstacleUtil
{
    public const string SortingLayer = "Ground";
    public const int SortingOrder = 10;

    /// <summary>Wall layer and tag: the ball bounces off it, the aim preview sees it, wall-hit abilities fire.</summary>
    /// <summary><paramref name="low"/>: a lobbed ball flies over it (LowProp).</summary>
    public static void MakeSolid(GameObject go, bool low = false)
    {
        if (low)
        {
            go.AddComponent<LowProp>();
        }

        int wallLayer = LayerMask.NameToLayer("Wall");
        if (wallLayer >= 0)
        {
            go.layer = wallLayer;
        }

        go.tag = "Wall";
    }

    public static void SortOnGround(SpriteRenderer sr, int extraOrder = 0)
    {
        sr.sortingLayerName = SortingLayer;
        sr.sortingOrder = SortingOrder + extraOrder;
    }
}
