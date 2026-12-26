using UnityEngine;

/// <summary>
/// One tile whose ground is different for a while: the short grass behind a Robo-Mower, the Snowplow's polished ice
/// and its slush. It fades out at the end.
/// </summary>
public class GroundPatch : MonoBehaviour
{
    private const float FadeTime = 1f;

    private SpriteRenderer sr;
    private SurfaceZone zone;
    private float timeLeft;

    public static GroundPatch Create(Transform parent, Vector2 position, Sprite sprite, SurfaceZone.SurfaceKind kind, float drag, float seconds)
    {
        GroundPatch patch = SpriteAnim.NewSprite("Ground Patch", parent, "Ground", 3).gameObject.AddComponent<GroundPatch>();
        patch.transform.position = position;
        BoxCollider2D box = patch.gameObject.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = Vector2.one;
        patch.sr = patch.GetComponent<SpriteRenderer>();
        patch.zone = patch.gameObject.AddComponent<SurfaceZone>();
        patch.Lay(sprite, kind, drag, seconds);
        return patch;
    }

    /// <summary>Start again, as this ground.</summary>
    public void Lay(Sprite sprite, SurfaceZone.SurfaceKind kind, float drag, float seconds)
    {
        sr.sprite = sprite;
        zone.Setup(kind, drag, 1f, Vector2.zero);
        timeLeft = seconds;
    }

    private void Update()
    {
        timeLeft -= Time.deltaTime;
        sr.color = new Color(1f, 1f, 1f, Mathf.Clamp01(timeLeft / FadeTime));
        if (timeLeft <= 0f)
        {
            Destroy(gameObject);
        }
    }
}
