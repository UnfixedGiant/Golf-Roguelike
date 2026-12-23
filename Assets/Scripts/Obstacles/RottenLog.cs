using UnityEngine;

/// <summary>
/// A rotten log lying across part of a room (Forest): solid 3-tile cover. A ball hit at
/// <see cref="CrackSpeed"/> or more cracks it, and the second crack breaks it into splinters that
/// the ball rolls over. The Glacier's ice blocks are the same thing one tile long. The planner treats it as solid, so no hole ever depends on breaking one.
/// </summary>
public class RottenLog : MonoBehaviour
{
    public const float CrackSpeed = 8f;
    public const int Cracks = 2;

    private Sprite[] frames;       // intact, cracked, broken
    private Sprite[] splinterFrames;
    private SpriteRenderer sr;
    private BoxCollider2D solid;
    private int cracks;

    /// <summary>It has just broken (an ice block lets go of what was frozen inside).</summary>
    public event System.Action Broken;

    /// <summary>A log covering <paramref name="length"/> tiles centred on <paramref name="centre"/>, along x or (vertical) y.</summary>
    public static RottenLog Create(Transform parent, Vector2 centre, bool vertical, int length, Sprite[] frames, Sprite[] splinters)
    {
        GameObject go = new GameObject("Rotten Log");
        go.transform.SetParent(parent, false);
        go.transform.position = centre;
        if (vertical)
        {
            go.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        }

        ObstacleUtil.MakeSolid(go, true);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        ObstacleUtil.SortOnGround(sr);
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.size = new Vector2(length - 0.15f, 0.7f);
        box.edgeRadius = 0.05f;

        RottenLog log = go.AddComponent<RottenLog>();
        log.frames = frames;
        log.splinterFrames = splinters;
        log.sr = sr;
        log.solid = box;
        log.Show(0);
        return log;
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (cracks >= Cracks || !coll.gameObject.CompareTag("Player") || coll.relativeVelocity.magnitude < CrackSpeed)
        {
            return;
        }

        cracks++;
        Vector2 at = coll.contactCount > 0 ? coll.GetContact(0).point : (Vector2)transform.position;
        if (splinterFrames != null && splinterFrames.Length > 0)
        {
            SpriteFx.Spawn(splinterFrames, at, 16f, "Player", 3);
        }

        if (cracks < Cracks)
        {
            Show(1);
            GameFeel.Shake(0.12f);
            return;
        }

        Shatter();
    }

    /// <summary>Break it at once, however many cracks it has (a fire blast on an ice block).</summary>
    public void Shatter()
    {
        if (!solid.enabled)
        {
            return;
        }

        // Broken: the splinters stay as flat debris, and enemies path through the gap at their next probe.
        cracks = Cracks;
        Show(2);
        solid.enabled = false;
        gameObject.layer = 0;
        gameObject.tag = "Untagged";
        sr.sortingOrder = ObstacleUtil.SortingOrder - 5;
        GameFeel.Shake(0.2f);
        if (splinterFrames != null && splinterFrames.Length > 0)
        {
            Vector2 apart = transform.right * (solid.size.x * 0.28f);
            SpriteFx.Spawn(splinterFrames, (Vector2)transform.position + apart, 14f, "Player", 3);
            SpriteFx.Spawn(splinterFrames, (Vector2)transform.position - apart, 14f, "Player", 3);
        }

        Broken?.Invoke();
    }

    private void Show(int index)
    {
        if (frames != null && index < frames.Length && frames[index] != null)
        {
            sr.sprite = frames[index];
        }
    }
}
