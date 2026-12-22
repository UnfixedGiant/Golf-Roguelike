using UnityEngine;

/// <summary>
/// A runaway lawn mower that patrols a straight lane, pausing at each end. Kinematic and
/// unkillable: touching it hurts and knocks the ball away (ContactHazard), so time your shot.
/// The sprite faces +x.
/// </summary>
public class Mower : MonoBehaviour
{
    [SerializeField] private float speed = 1.6f;
    [SerializeField] private float pauseAtEnds = 0.6f;
    [SerializeField] private float turnSpeed = 540f;

    private Rigidbody2D rb;
    private Vector2 from;
    private Vector2 to;
    private float pauseTimer;

    public static Mower Create(Transform parent, Vector2 a, Vector2 b, Sprite[] frames, float damage)
    {
        GameObject go = new GameObject("Runaway Mower");
        go.transform.SetParent(parent, false);
        go.transform.position = a;
        Vector2 dir = b - a;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Enemy";
        sr.sortingOrder = 0;
        go.AddComponent<SpriteLoop>().Setup(frames, 12f);

        Rigidbody2D body = go.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        go.AddComponent<BoxCollider2D>().size = new Vector2(0.7f, 0.62f);
        go.AddComponent<LowProp>();
        go.AddComponent<ContactHazard>().Setup(damage, 7f);

        Mower mower = go.AddComponent<Mower>();
        mower.rb = body;
        mower.from = a;
        mower.to = b;
        return mower;
    }

    private void FixedUpdate()
    {
        if (rb == null)
        {
            return;
        }

        float dt = Time.fixedDeltaTime;
        Vector2 dir = to - from;
        float facing = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float angle = Mathf.MoveTowardsAngle(rb.rotation, facing, turnSpeed * dt);
        rb.MoveRotation(angle);

        if (pauseTimer > 0f)
        {
            pauseTimer -= dt;
            return;
        }

        // Finish turning round before driving off again.
        if (Mathf.Abs(Mathf.DeltaAngle(angle, facing)) > 1f)
        {
            return;
        }

        Vector2 next = Vector2.MoveTowards(rb.position, to, speed * dt);
        rb.MovePosition(next);

        if ((next - to).sqrMagnitude < 0.0001f)
        {
            Vector2 t = from;
            from = to;
            to = t;
            pauseTimer = pauseAtEnds;
        }
    }
}
