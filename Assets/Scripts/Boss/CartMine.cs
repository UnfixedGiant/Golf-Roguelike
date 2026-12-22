using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A golf-ball mine dropped by the Golf Cart as it drives its laps.
///   Arming -> resting light, harmless for a moment so it never goes off under the cart
///   Armed  -> the light blinks; the ball rolling close lights the fuse
///   Fuse   -> blinks fast, then explodes: damage and a knock away if the ball is still in the blast
/// A mine that's never set off lights its own fuse when its time runs out, so they don't pile up.
/// The ball rolling over an armed mine (within ContactRadius) sets it off at once, however fast it
/// is going; only coming near one lights the fuse, which a quick ball can still outrun.
/// </summary>
public class CartMine : MonoBehaviour
{
    private enum MineState { Arming, Armed, Fuse }

    /// <summary>Everything one mine needs (the cart's tuning, so the hard cart can change it).</summary>
    public struct Settings
    {
        public float ArmTime;
        public float Fuse;
        public float TriggerRadius;
        public float BlastRadius;
        public float Damage;
        public float Knockback;
        public float Life;
        /// <summary>The ball's centre passing this close to an armed mine sets it off at once.</summary>
        public float ContactRadius;
    }

    private static readonly List<CartMine> Live = new List<CartMine>();

    private SpriteRenderer sr;
    private Sprite[] frames;
    private Sprite[] boomFrames;
    private Settings settings;
    private Ball ball;
    private MineState state;
    private float timer;
    private float age;
    private Vector2 lastBallPosition;
    private bool hasLastBallPosition;

    /// <summary>Mines on the course right now.</summary>
    public static int Count
    {
        get
        {
            Live.RemoveAll(m => m == null);
            return Live.Count;
        }
    }

    public static CartMine Drop(Transform parent, Vector2 position, Settings settings, Ball ball)
    {
        BossArt art = BossArt.Default;
        GameObject go = new GameObject("Cart Mine");
        go.transform.SetParent(parent, false);
        go.transform.position = position;

        CartMine mine = go.AddComponent<CartMine>();
        mine.sr = go.AddComponent<SpriteRenderer>();
        mine.sr.sortingLayerName = ObstacleUtil.SortingLayer;
        mine.sr.sortingOrder = ObstacleUtil.SortingOrder - 1;
        mine.frames = art != null ? art.Frames("Mine") : null;
        mine.boomFrames = art != null ? art.Frames("Boom") : null;
        mine.settings = settings;
        mine.ball = ball;
        mine.state = MineState.Arming;
        mine.timer = settings.ArmTime;
        mine.Show(0);
        Live.Add(mine);
        return mine;
    }

    /// <summary>Clear every mine away in a puff (the cart is wrecked, or the hole is over).</summary>
    public static void DefuseAll(Sprite[] puffFrames)
    {
        foreach (CartMine mine in Live)
        {
            if (mine != null)
            {
                SpriteFx.Spawn(puffFrames, mine.transform.position, 14f, "Ability", 3);
                Destroy(mine.gameObject);
            }
        }

        Live.Clear();
    }

    private void OnDestroy()
    {
        Live.Remove(this);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        timer -= dt;

        switch (state)
        {
            case MineState.Arming:
                Show(0);
                if (timer <= 0f)
                {
                    state = MineState.Armed;
                }

                break;

            case MineState.Armed:
                Show(Mathf.FloorToInt(age * 3f) % 2 == 0 ? 1 : 0);
                if (BallRolledOver())
                {
                    Explode();
                    return;
                }

                if (BallWithin(settings.TriggerRadius) || age >= settings.Life)
                {
                    state = MineState.Fuse;
                    timer = settings.Fuse;
                }

                break;

            case MineState.Fuse:
                Show(Mathf.FloorToInt(age * 16f) % 2 == 0 ? 2 : 1);
                if (timer <= 0f || BallRolledOver())
                {
                    Explode();
                }

                break;
        }
    }

    private bool BallWithin(float radius)
    {
        if (ball == null || ball.IsOutOfReach || !ball.isActiveAndEnabled)
        {
            return false;
        }

        return (ball.Body.position - (Vector2)transform.position).sqrMagnitude <= radius * radius;
    }

    /// <summary>
    /// Did the ball's centre pass within ContactRadius since the last check? Tests the whole path it
    /// travelled, so a fast ball can't skip over the mine between two frames.
    /// </summary>
    private bool BallRolledOver()
    {
        if (ball == null || ball.IsOutOfReach || !ball.isActiveAndEnabled || settings.ContactRadius <= 0f)
        {
            hasLastBallPosition = false;
            return false;
        }

        Vector2 now = ball.Body.position;
        Vector2 from = hasLastBallPosition ? lastBallPosition : now;
        lastBallPosition = now;
        hasLastBallPosition = true;

        Vector2 mine = transform.position;
        Vector2 path = now - from;
        float t = path.sqrMagnitude > 0.000001f ? Mathf.Clamp01(Vector2.Dot(mine - from, path) / path.sqrMagnitude) : 0f;
        Vector2 closest = from + path * t;
        return (closest - mine).sqrMagnitude <= settings.ContactRadius * settings.ContactRadius;
    }

    private void Explode()
    {
        Vector2 position = transform.position;
        AbilityUtil.SpawnSized(boomFrames, position, settings.BlastRadius * 2f, 18f);
        GameFeel.Shake(0.25f);

        if (BallWithin(settings.BlastRadius + 0.2f))
        {
            HealthController health = ball.GetComponent<HealthController>();
            Vector2 away = ball.Body.position - position;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Random.insideUnitCircle.normalized;
            ball.Body.velocity = away * Mathf.Max(settings.Knockback, ball.Body.velocity.magnitude);
            if (health != null && health.TakeDamage(settings.Damage))
            {
                GameFeel.HitStop(0.04f);
            }
        }

        Destroy(gameObject);
    }

    private void Show(int frame)
    {
        if (frames != null && frames.Length > 0)
        {
            sr.sprite = frames[Mathf.Min(frame, frames.Length - 1)];
        }
    }
}
