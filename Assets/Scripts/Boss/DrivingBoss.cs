using System.Collections;
using UnityEngine;

/// <summary>
/// What the bosses on wheels share (the Golf Cart, the Snowplow): laps round the arena, the red lane that shows
/// where a charge will go, touching the ball, the side, back and front views, and the wreck at the end.
/// </summary>
public abstract class DrivingBoss : BossBase
{
    protected enum View { Side, Up, Down }

    [Header("Driving")]
    [SerializeField] protected float driveSpeed = 4.2f;
    [Tooltip("How fast the heading turns towards the next corner (degrees/s).")]
    [SerializeField] protected float turnRate = 480f;

    protected BoxCollider2D box;
    protected SpriteRenderer sr;
    protected SpriteRenderer lane;
    protected View view = View.Side;
    protected int facing = 1;
    protected Vector2 heading = Vector2.left;
    protected Vector2 moveDir = Vector2.left;
    protected Vector2 aim = Vector2.left;
    /// <summary>The corners of a lap, anticlockwise.</summary>
    protected Vector2[] lap;
    protected int lapStep = 1; // +1 or -1 round the lap
    private int lapIndex;
    private Sprite[] poseFrames;
    private string shownPose;
    private View shownView;

    protected void InitDriving(BossContext context, SpriteRenderer bodySprite, BoxCollider2D bodyBox)
    {
        sr = bodySprite;
        box = bodyBox;
        lane = NewLane();

        InitBoss(context);
        lap = BuildLap();
        lapStep = Random.value < 0.5f ? 1 : -1;
        lapIndex = NearestCorner();
        heading = ball != null && ball.Body.position.x < body.position.x ? Vector2.left : Vector2.right;
        moveDir = heading;
        facing = heading.x < 0f ? -1 : 1;
    }

    // ------------------------------------------------------------------ driving

    protected abstract Vector2[] BuildLap();

    /// <summary>It's at this corner of the lap and turns for the next.</summary>
    protected virtual void OnCorner(int index) { }

    private int NearestCorner()
    {
        int best = 0;
        for (int i = 1; i < lap.Length; i++)
        {
            if ((lap[i] - body.position).sqrMagnitude < (lap[best] - body.position).sqrMagnitude)
            {
                best = i;
            }
        }

        return best;
    }

    /// <summary>Back to the laps from wherever it is, now and then the other way round.</summary>
    protected void RejoinLap()
    {
        lapIndex = NearestCorner();
        if (Random.value < 0.3f)
        {
            lapStep = -lapStep;
        }
    }

    protected void DriveLap(float speed, float dt)
    {
        Vector2 to = lap[lapIndex] - body.position;
        if (to.sqrMagnitude < 0.36f)
        {
            OnCorner(lapIndex);
            lapIndex = (lapIndex + lapStep + lap.Length) % lap.Length;
            to = lap[lapIndex] - body.position;
        }

        Steer(to, dt);
        if (!Move(heading, speed * dt))
        {
            // Something in the way (a gate, or it got pushed off its line): head for the next corner.
            lapIndex = (lapIndex + lapStep + lap.Length) % lap.Length;
            heading = (lap[lapIndex] - body.position).normalized;
        }
    }

    protected void Steer(Vector2 desired, float dt)
    {
        if (desired.sqrMagnitude < 0.0001f)
        {
            return;
        }

        heading = Vector3.RotateTowards(heading, desired.normalized, turnRate * Mathf.Deg2Rad * dt, 0f);
        heading = heading.sqrMagnitude > 0.0001f ? heading.normalized : desired.normalized;
    }

    /// <summary>Drive <paramref name="distance"/> along <paramref name="direction"/>. Returns false if it was blocked.</summary>
    protected bool Move(Vector2 direction, float distance, bool turnView = true)
    {
        if (turnView && distance > 0f)
        {
            moveDir = direction.normalized;
        }

        return Sweep(direction, distance);
    }

    // ------------------------------------------------------------------ charging

    protected void AimAtBall()
    {
        Vector2 toBall = BallPosition - body.position;
        if (toBall.sqrMagnitude > 0.01f)
        {
            aim = toBall.normalized;
        }
    }

    /// <summary>From its middle to the edge of its box along <paramref name="direction"/>.</summary>
    protected float HalfDepth(Vector2 direction) => (Mathf.Abs(direction.x) * box.size.x + Mathf.Abs(direction.y) * box.size.y) * 0.5f;

    /// <summary>The red lane from its nose to the wall it will hit, as wide as its body.</summary>
    protected void UpdateLane()
    {
        PlaceLane(lane, body.position + aim * HalfDepth(aim), aim, HalfDepth(Vector2.Perpendicular(aim)) * 2f);
    }

    /// <summary>The shake and dust of running into a wall.</summary>
    protected void CrashFx()
    {
        GameFeel.Shake(0.45f);
        GameFeel.HitStop(0.05f);
        Vector2 front = body.position + aim * 1.1f;
        SpriteFx.Spawn(Frames("Dust-Sheet_"), front, 16f, "Enemy", 3);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), front - Vector2.Perpendicular(aim) * 0.5f, 14f, "Enemy", 3);
    }

    // ------------------------------------------------------------------ the ball

    /// <summary>
    /// The Enemy and Player layers don't collide (the ball rolls through enemies and hurts them with
    /// its trigger), so it never gets collision callbacks from the ball. Instead, every physics
    /// step, test the ball's centre against its box grown by about the ball's radius.
    /// <paramref name="travel"/> stretches the box over this step's way, so a fast charge can't skip the ball.
    /// False for a moment after it has knocked the ball away.
    /// </summary>
    protected bool TouchesBall(Vector2 travel = default)
    {
        if (!CanTouchBall)
        {
            return false;
        }

        Vector2 half = box.size * 0.5f + Vector2.one * contactReach;
        Vector2 nearest = Geometry.ClosestOnSegment(ball.Body.position, body.position, body.position + travel);
        Vector2 local = ball.Body.position - nearest;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y;
    }

    // ------------------------------------------------------------------ defeat

    /// <summary>A string of small blasts over the bodywork, then one big one.</summary>
    protected IEnumerator Blasts()
    {
        Sprite[] boom = Frames("Boom");
        for (int i = 0; i < 7; i++)
        {
            Vector2 at = body.position + new Vector2(Random.Range(-1.1f, 1.1f), Random.Range(0f, 1.6f));
            AbilityUtil.SpawnSized(boom, at, 1.2f, 18f);
            sr.transform.localPosition = new Vector3(Random.Range(-0.08f, 0.08f), 0f, 0f);
            flash.Flash();
            GameFeel.Shake(0.15f);
            yield return new WaitForSeconds(0.18f);
        }

        sr.transform.localPosition = Vector3.zero;
        AbilityUtil.SpawnSized(boom, body.position + Vector2.up * 0.6f, 4f, 14f);
        GameFeel.Shake(0.7f);
        GameFeel.HitStop(0.12f);
    }

    /// <summary>Leave the wreck behind as scenery the ball rolls over (it might be sitting on the cup).</summary>
    protected void LeaveWreck(string sprite)
    {
        box.enabled = false;
        gameObject.tag = "Untagged";
        sr.sprite = Find(sprite);
        sr.flipX = facing < 0;
        ObstacleUtil.SortOnGround(sr, -2);
        CompleteDefeat();
    }

    // ------------------------------------------------------------------ visuals

    /// <summary>Loop the frames called name + view + <paramref name="pose"/>, such as "Cart_" + "Side" + "Drive".</summary>
    protected void ShowPose(string name, string pose, float fps)
    {
        UpdateView();
        if (pose != shownPose || view != shownView)
        {
            shownPose = pose;
            shownView = view;
            poseFrames = Frames(name + view + pose);
        }

        sr.Loop(poseFrames, animTime, fps);
        sr.flipX = view == View.Side && facing < 0;
    }

    /// <summary>Side, back or front view from the way it's going, with a little hysteresis so it doesn't flicker.</summary>
    private void UpdateView()
    {
        Vector2 d = moveDir;
        float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y);
        if (view == View.Side ? ay > ax * 1.3f : ax > ay * 1.3f)
        {
            view = ay > ax ? (d.y > 0f ? View.Up : View.Down) : View.Side;
        }
        else if (view != View.Side && ay > ax)
        {
            view = d.y > 0f ? View.Up : View.Down;
        }

        if (ax > 0.2f)
        {
            facing = d.x < 0f ? -1 : 1;
        }
    }
}
