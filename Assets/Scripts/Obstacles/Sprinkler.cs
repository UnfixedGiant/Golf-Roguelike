using UnityEngine;

/// <summary>
/// A lawn sprinkler head that sweeps a jet of water around itself. The jet is a SurfaceZone
/// (kind Spray) that pushes the ball along the jet, on a kinematic body turned with MoveRotation.
/// The head is solid; its sprite turns in 90-degree steps to follow the jet.
/// </summary>
public class Sprinkler : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 50f;

    private Rigidbody2D jet;
    private SpriteRenderer head;
    private Sprite[] headFrames;

    /// <summary>Where the jet comes down.</summary>
    public Vector2 JetEnd => jet.transform.TransformPoint(new Vector3(Reach, 0f, 0f));

    /// <summary>Jet length in tiles (one spray sprite per tile).</summary>
    public const int Reach = 3;

    public static Sprinkler Create(Transform parent, Vector2 position, Sprite[] headFrames, Sprite[] sprayFrames,
                                   float speed, float push, float startAngle)
    {
        GameObject go = new GameObject("Sprinkler");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        ObstacleUtil.MakeSolid(go, true);
        SpriteRenderer headRenderer = go.AddComponent<SpriteRenderer>();
        ObstacleUtil.SortOnGround(headRenderer);
        go.AddComponent<CircleCollider2D>().radius = 0.22f;

        GameObject jetGo = new GameObject("Spray");
        jetGo.transform.SetParent(go.transform, false);
        jetGo.transform.localRotation = Quaternion.Euler(0f, 0f, startAngle);
        Rigidbody2D body = jetGo.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        // Widening cone, a little wider than the drawn droplets so a grazing ball still gets wet.
        PolygonCollider2D cone = jetGo.AddComponent<PolygonCollider2D>();
        cone.isTrigger = true;
        cone.SetPath(0, new[]
        {
            new Vector2(0.25f, -0.3f), new Vector2(Reach + 0.25f, -1.0f),
            new Vector2(Reach + 0.25f, 1.0f), new Vector2(0.25f, 0.3f),
        });
        jetGo.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Spray, 1f, 1f, new Vector2(push, 0f));

        for (int k = 0; k < Reach; k++)
        {
            GameObject drops = new GameObject("Drops " + k);
            drops.transform.SetParent(jetGo.transform, false);
            drops.transform.localPosition = new Vector3(0.75f + k, 0f, 0f);
            drops.transform.localScale = new Vector3(1f, 1f + 0.7f * k, 1f);
            SpriteRenderer sr = drops.AddComponent<SpriteRenderer>();
            sr.sortingLayerName = "Player"; // water falls over the ball
            sr.sortingOrder = 2;
            drops.AddComponent<SpriteLoop>().Setup(sprayFrames, 10f, k * 0.13f);
        }

        Sprinkler sprinkler = go.AddComponent<Sprinkler>();
        sprinkler.jet = body;
        sprinkler.head = headRenderer;
        sprinkler.headFrames = headFrames;
        sprinkler.degreesPerSecond = speed;
        sprinkler.UpdateHead();
        return sprinkler;
    }

    private void FixedUpdate()
    {
        if (jet != null)
        {
            jet.MoveRotation(jet.rotation + degreesPerSecond * Time.fixedDeltaTime);
        }
    }

    private void Update()
    {
        UpdateHead();
    }

    /// <summary>Head frames point right, down, left, up (the order the art generator draws them).</summary>
    private void UpdateHead()
    {
        if (headFrames == null || headFrames.Length < 4 || jet == null)
        {
            return;
        }

        float angle = Mathf.Repeat(jet.transform.eulerAngles.z, 360f);
        int quadrant = Mathf.RoundToInt(angle / 90f) % 4; // 0 right, 1 up, 2 left, 3 down
        head.sprite = headFrames[(4 - quadrant) % 4];
    }
}
