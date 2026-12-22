using UnityEngine;

/// <summary>One tile of short grass behind a Robo-Mower: the ball rolls further on it until it grows back.</summary>
public class MownGrass : MonoBehaviour
{
    private const float FadeTime = 1f;

    private SpriteRenderer sr;
    private float timeLeft;

    public static void Create(Transform parent, Vector2 position, Sprite sprite, float drag, float seconds)
    {
        GameObject go = new GameObject("Mown Grass");
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        box.size = Vector2.one;
        go.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Ground, drag, 1f, Vector2.zero);

        MownGrass grass = go.AddComponent<MownGrass>();
        grass.timeLeft = seconds;
        grass.sr = go.AddComponent<SpriteRenderer>();
        grass.sr.sprite = sprite;
        grass.sr.sortingLayerName = "Ground";
        grass.sr.sortingOrder = 3;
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
