using UnityEngine;

/// <summary>
/// A tree with a beehive in it (Forest). Hitting the tree at <see cref="ShakeSpeed"/> or more drops
/// the hive: a swarm (BeeSwarm) chases the nearest enemy, or the ball if there's none close, and
/// stings whatever it reaches. The hive grows back after <see cref="RearmSeconds"/>.
/// A weapon if you aim it well, a punishment if you don't.
/// </summary>
public class Beehive : MonoBehaviour
{
    public const float ShakeSpeed = 5f;
    public const float RearmSeconds = 20f;
    /// <summary>Where the hive hangs, relative to the tree's footprint centre.</summary>
    public static readonly Vector2 HiveOffset = new Vector2(0.45f, -0.2f);

    private Sprite fullSprite;
    private Sprite emptySprite;
    private Sprite[] beeFrames;
    private SpriteRenderer sr;
    private float enemyDamage;
    private float armedAt;
    private Vector2 footprintCentre;

    public static Beehive Create(Transform parent, Vector2 centre, Vector2 colliderOffset, Sprite full, Sprite empty,
                                 Sprite[] bees, float enemyDamage)
    {
        GameObject go = new GameObject("Beehive Tree");
        go.transform.SetParent(parent, false);
        go.transform.position = centre - colliderOffset;
        ObstacleUtil.MakeSolid(go);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = full;
        ObstacleUtil.SortOnGround(sr, 2);

        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.offset = colliderOffset;
        circle.radius = 0.7f;

        Beehive hive = go.AddComponent<Beehive>();
        hive.fullSprite = full;
        hive.emptySprite = empty;
        hive.beeFrames = bees;
        hive.sr = sr;
        hive.enemyDamage = enemyDamage;
        hive.footprintCentre = centre;
        return hive;
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (Time.time < armedAt || !coll.gameObject.CompareTag("Player") || coll.relativeVelocity.magnitude < ShakeSpeed)
        {
            return;
        }

        armedAt = Time.time + RearmSeconds;
        sr.sprite = emptySprite != null ? emptySprite : fullSprite;
        GameFeel.Shake(0.15f);
        BeeSwarm.Create(transform.parent, footprintCentre + HiveOffset, beeFrames, enemyDamage);
    }

    private void Update()
    {
        if (armedAt > 0f && Time.time >= armedAt)
        {
            armedAt = 0f;
            sr.sprite = fullSprite;
        }
    }
}
