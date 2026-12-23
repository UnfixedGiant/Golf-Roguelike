using UnityEngine;

/// <summary>
/// Gusts across a whole hole (the Glacier's Whiteout): every <see cref="Interval"/> seconds streaks drift
/// past for a moment to show the way it will blow, then it pushes the ball, at rest or rolling.
/// </summary>
public class Blizzard : MonoBehaviour
{
    public const float Interval = 6f;
    public const float Warning = 1.2f;
    public const float GustTime = 1.2f;
    private const float Push = 4f;
    private const int StreakCount = 16;
    private static readonly Vector2 View = new Vector2(20f, 12f); // the camera shows about 18x10 tiles

    private Ball ball;
    private Vector2 direction;
    private float clock;
    private bool blowing;
    private SpriteRenderer[] streaks;

    public static Blizzard Create(Transform parent, Ball ball, Sprite[] streakFrames)
    {
        GameObject go = new GameObject("Blizzard");
        go.transform.SetParent(parent, false);
        Blizzard blizzard = go.AddComponent<Blizzard>();
        blizzard.ball = ball;
        blizzard.streaks = new SpriteRenderer[StreakCount];
        for (int i = 0; i < StreakCount; i++)
        {
            SpriteRenderer sr = new GameObject("Streak").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(go.transform, false);
            sr.sortingLayerName = "Player";
            sr.sortingOrder = 4;
            sr.color = Color.clear;
            sr.gameObject.AddComponent<SpriteLoop>().Setup(streakFrames, 8f, i * 0.13f);
            blizzard.streaks[i] = sr;
        }

        blizzard.PickDirection();
        return blizzard;
    }

    private void PickDirection()
    {
        float angle = Random.Range(0, 8) * 45f;
        direction = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
        foreach (SpriteRenderer streak in streaks)
        {
            streak.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    private void FixedUpdate()
    {
        clock += Time.fixedDeltaTime;
        if (clock >= Interval)
        {
            clock = 0f;
            PickDirection();
        }

        bool blow = clock >= Interval - GustTime;
        if (blow || blowing) // clears its own push once, and leaves anyone else's alone
        {
            ball.WindPush = blow ? direction * Push : Vector2.zero;
        }

        blowing = blow;
    }

    private void OnDisable()
    {
        if (blowing && ball != null)
        {
            ball.WindPush = Vector2.zero;
        }
    }

    private void Update()
    {
        float untilGust = Interval - GustTime - clock;
        float alpha = untilGust <= 0f ? 0.95f : untilGust <= Warning ? 0.5f : 0f;
        float speed = untilGust <= 0f ? 16f : 5f;
        Vector2 corner = ball.Body.position - View * 0.5f;
        for (int i = 0; i < streaks.Length; i++)
        {
            Transform t = streaks[i].transform;
            Vector2 at = (Vector2)t.position + direction * (speed * Time.deltaTime);
            // Wrapped round the view, each in its own spot (the golden ratio spreads them out).
            if (streaks[i].color.a <= 0f && alpha > 0f)
            {
                at = corner + new Vector2(View.x * Mathf.Repeat(i * 0.618f, 1f), View.y * (i + 0.5f) / streaks.Length);
            }

            at = corner + new Vector2(Mathf.Repeat(at.x - corner.x, View.x), Mathf.Repeat(at.y - corner.y, View.y));
            t.position = at;
            streaks[i].color = new Color(1f, 1f, 1f, alpha);
        }
    }
}
