using UnityEngine;

/// <summary>
/// Mini-golf windmill: a solid tower with four sails turning in front of it, about the sprite's centre.
/// The sails are a kinematic body turned with MoveRotation, so they bat the ball away properly
/// instead of teleporting through it. Fills a 2x2 tile block centred on its position.
/// </summary>
public class Windmill : MonoBehaviour
{
    [SerializeField] private float degreesPerSecond = 75f;

    private Rigidbody2D blades;

    // One sail (arm + canvas) in the blade sprite's local space, pointing up; the others are this
    // turned 90 degrees clockwise at a time, matching how the art generator draws them.
    private static readonly Vector2[] Sail =
    {
        new Vector2(-0.1f, 0.15f), new Vector2(0.36f, 0.15f), new Vector2(0.36f, 0.86f), new Vector2(-0.1f, 0.86f),
    };

    public static Windmill Create(Transform parent, Vector2 centre, Sprite baseSprite, Sprite bladeSprite,
                                  float speed, float startAngle)
    {
        GameObject go = new GameObject("Windmill");
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        ObstacleUtil.MakeSolid(go);
        SpriteRenderer roof = go.AddComponent<SpriteRenderer>();
        roof.sprite = baseSprite;
        ObstacleUtil.SortOnGround(roof);
        go.AddComponent<CircleCollider2D>().radius = 0.55f;

        GameObject bladeGo = new GameObject("Blades");
        bladeGo.transform.SetParent(go.transform, false);
        bladeGo.transform.localRotation = Quaternion.Euler(0f, 0f, startAngle);
        ObstacleUtil.MakeSolid(bladeGo);
        SpriteRenderer sails = bladeGo.AddComponent<SpriteRenderer>();
        sails.sprite = bladeSprite;
        ObstacleUtil.SortOnGround(sails, 1);

        Rigidbody2D body = bladeGo.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;

        PolygonCollider2D shape = bladeGo.AddComponent<PolygonCollider2D>();
        shape.pathCount = 4;
        for (int arm = 0; arm < 4; arm++)
        {
            Vector2[] path = new Vector2[Sail.Length];
            for (int i = 0; i < Sail.Length; i++)
            {
                Vector2 p = Sail[i];
                for (int turn = 0; turn < arm; turn++)
                {
                    p = new Vector2(p.y, -p.x); // 90 degrees clockwise
                }

                path[i] = p;
            }

            shape.SetPath(arm, path);
        }

        Windmill windmill = go.AddComponent<Windmill>();
        windmill.blades = body;
        windmill.degreesPerSecond = speed;
        return windmill;
    }

    private void FixedUpdate()
    {
        if (blades != null)
        {
            blades.MoveRotation(blades.rotation + degreesPerSecond * Time.fixedDeltaTime);
        }
    }
}
