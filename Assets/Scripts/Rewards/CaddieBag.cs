using System.Collections;
using UnityEngine;

/// <summary>
/// The caddie bag: one active item (RunState.Bag), filled by kills and used with
/// <see cref="UseKey"/>. Added to the ball by HoleManager for the length of a run.
///
///   Mulligan      - back to where the last shot was taken, and the stroke is refunded
///   Magnet Putt   - the cup pulls the ball in for 2 s (it must be open, within 6 tiles and in sight)
///   Tee Bomb      - a bomb at the ball: 30 damage in 1.5 tiles after 1 s
///   Slow-mo Swing - time runs at 30% for 3 s (aiming reads input, so it isn't slowed)
///   Rake Wall     - a 3-tile rake barrier 2 tiles ahead of the ball for 4 s
///
/// A use that can't work right now (no shot to take back, the cup is shut...) says why and keeps
/// the charge.
/// </summary>
public class CaddieBag : MonoBehaviour
{
    /// <summary>The bag's key. Q: mouse buttons aim and shoot, Space bumps the ball, Esc pauses, Tab shows the map.</summary>
    public const KeyCode UseKey = KeyCode.Q;

    private const float MagnetRange = 6f;
    private const float MagnetSeconds = 2f;
    private const float MagnetTopSpeed = 2.6f;
    private const float BombDelay = 1f;
    private const float BombRadius = 1.5f;
    private const float BombDamage = 30f;
    private const float SlowScale = 0.3f;
    private const float SlowSeconds = 3f;
    private const float WallSeconds = 4f;
    private const int WallDistance = 2;

    private Ball ball;
    private CourseHud hud;
    private CourseGenerator generator;
    private float magnetUntil = -1f;

    /// <summary>Raised when an item is used (BagHud flashes).</summary>
    public event System.Action<BagItem> OnUsed;

    public static CaddieBag Attach(Ball ball, CourseHud hud, CourseGenerator generator)
    {
        CaddieBag bag = ball.GetComponent<CaddieBag>();
        if (bag == null)
        {
            bag = ball.gameObject.AddComponent<CaddieBag>();
        }

        bag.ball = ball;
        bag.hud = hud;
        bag.generator = generator;
        return bag;
    }

    private void OnEnable()
    {
        AbilityUtil.EnemyKilled += HandleKill;
    }

    private void OnDisable()
    {
        AbilityUtil.EnemyKilled -= HandleKill;
        if (ball != null)
        {
            ball.MagnetPush = Vector2.zero;
        }
    }

    private static void HandleKill(HealthController enemy)
    {
        RunState.ChargeBag(1);
    }

    private void Update()
    {
        if (!Input.GetKeyDown(UseKey) || !CanAct())
        {
            return;
        }

        TryUse();
    }

    private bool CanAct()
    {
        return GameSession.InRun && ball != null && !ball.IsFrozen && Time.timeScale > 0f && !PauseMenu.IsPaused
               && !ChoiceScreen.AnyOpen && !ShopScreen.IsOpen;
    }

    /// <summary>Use the item if it's full and can work right now (tests call this too).</summary>
    public bool TryUse()
    {
        BagItem item = RunState.Bag;
        if (item == BagItem.None)
        {
            return false;
        }

        if (!RunState.BagReady)
        {
            Say("BAG NOT READY", $"{RunState.BagCharge}/{BagItems.Charges(item)} KILLS");
            return false;
        }

        if (!Use(item))
        {
            return false;
        }

        RunState.EmptyBag();
        OnUsed?.Invoke(item);
        return true;
    }

    private bool Use(BagItem item)
    {
        switch (item)
        {
            case BagItem.Mulligan: return Mulligan();
            case BagItem.MagnetPutt: return MagnetPutt();
            case BagItem.TeeBomb: return DropBomb();
            case BagItem.SlowMoSwing:
                GameFeel.SlowMotion(SlowScale, SlowSeconds);
                Say("SLOW-MO SWING!", "TIME SLOWS DOWN");
                return true;
            case BagItem.RakeWall: return RakeWall();
            default: return false;
        }
    }

    private void Say(string title, string subtitle)
    {
        if (hud != null)
        {
            hud.ShowCallout(title, subtitle);
        }
    }

    // ------------------------------------------------------------------ Mulligan

    private bool Mulligan()
    {
        if (ball.Strokes <= 0)
        {
            Say("NO SHOT TO TAKE BACK", "");
            return false;
        }

        Vector2 target = ball.RespawnPosition;
        if (LockedAwayFrom(target))
        {
            Say("NOT WHILE LOCKED IN", "THE GATES ARE SHUT");
            return false;
        }

        ball.Teleport(target);
        ball.AddStrokes(-1);
        if (hud != null)
        {
            hud.SetStrokes(ball.Strokes);
        }

        GameFeel.Shake(0.15f);
        Say("MULLIGAN!", "-1 STROKE");
        return true;
    }

    /// <summary>Is a locked room or boss arena fighting, with <paramref name="point"/> outside it?</summary>
    private bool LockedAwayFrom(Vector2 point)
    {
        if (generator == null)
        {
            return false;
        }

        foreach (RoomController room in generator.Encounters)
        {
            if (room != null && room.State == RoomController.RoomState.Fighting && !Inside(room.Rect, point))
            {
                return true;
            }
        }

        BossRoom arena = generator.BossArena;
        return arena != null && (arena.State == BossRoom.BossState.Intro || arena.State == BossRoom.BossState.Fighting)
               && !Inside(arena.Rect, point);
    }

    private static bool Inside(RectInt rect, Vector2 point)
    {
        return point.x > rect.xMin && point.x < rect.xMax && point.y > rect.yMin && point.y < rect.yMax;
    }

    // ------------------------------------------------------------------ Magnet Putt

    private bool MagnetPutt()
    {
        Cup cup = generator != null ? generator.CurrentCup : null;
        if (cup == null || !cup.gameObject.activeInHierarchy || cup.Holed)
        {
            Say("THE CUP IS CLOSED", "");
            return false;
        }

        Vector2 toCup = (Vector2)cup.transform.position - ball.Body.position;
        if (toCup.magnitude > MagnetRange)
        {
            Say("TOO FAR FROM THE CUP", $"GET WITHIN {MagnetRange:0} TILES");
            return false;
        }

        if (!AbilityUtil.HasLineOfSight(ball.Body.position, cup.transform.position))
        {
            Say("NO CLEAR LINE TO THE CUP", "");
            return false;
        }

        magnetUntil = Time.time + MagnetSeconds;
        Say("MAGNET PUTT!", "");
        return true;
    }

    private void FixedUpdate()
    {
        if (ball == null)
        {
            return;
        }

        Cup cup = generator != null ? generator.CurrentCup : null;
        if (magnetUntil < 0f || Time.time > magnetUntil || ball.IsFrozen || cup == null || cup.Holed)
        {
            if (magnetUntil >= 0f)
            {
                magnetUntil = -1f;
                ball.MagnetPush = Vector2.zero;
            }

            return;
        }

        // Steer towards the cup, slowing as it gets close, so it drops in rather than lipping out.
        Vector2 toCup = (Vector2)cup.transform.position - ball.Body.position;
        float distance = toCup.magnitude;
        Vector2 desired = distance > 0.01f ? toCup / distance * Mathf.Min(MagnetTopSpeed, distance * 2.5f) : Vector2.zero;
        ball.MagnetPush = Vector2.ClampMagnitude((desired - ball.Body.velocity) * 6f, 14f);
    }

    // ------------------------------------------------------------------ Tee Bomb

    private bool DropBomb()
    {
        Transform parent = generator != null ? generator.PropRoot : null;
        TeeBomb.Drop(ball.Body.position, parent, BombDelay, BombRadius, BombDamage);
        Say("TEE BOMB!", "");
        return true;
    }

    // ------------------------------------------------------------------ Rake Wall

    private bool RakeWall()
    {
        LevelLayout layout = generator != null ? generator.Layout : null;
        if (layout == null)
        {
            return false;
        }

        Vector2 direction = WallDirection();
        Vector2 position = ball.Body.position;
        Vector2Int cell = new Vector2Int(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
        bool alongX = Mathf.Abs(direction.x) >= Mathf.Abs(direction.y);
        int sign = (alongX ? direction.x : direction.y) >= 0f ? 1 : -1;

        // Blocking travel along x takes a wall standing along y (vertical gates), and the other way round.
        StartCoroutine(RaiseWall(layout, cell, alongX, sign));
        return true;
    }

    /// <summary>Where the wall goes: across the aim, else across the ball's roll, else towards the nearest enemy.</summary>
    private Vector2 WallDirection()
    {
        if (ball.IsAiming && ball.AimDirection.sqrMagnitude > 0.01f)
        {
            return ball.AimDirection;
        }

        if (ball.Body.velocity.sqrMagnitude > 1f)
        {
            return ball.Body.velocity;
        }

        HealthController enemy = AbilityUtil.NearestEnemy(ball.Body.position, 12f);
        return enemy != null ? (Vector2)enemy.transform.position - ball.Body.position : Vector2.right;
    }

    private IEnumerator RaiseWall(LevelLayout layout, Vector2Int ballCell, bool alongX, int sign)
    {
        System.Collections.Generic.List<RakeGate> gates = new System.Collections.Generic.List<RakeGate>();
        for (int k = -1; k <= 1; k++)
        {
            Vector2Int cell = alongX
                ? new Vector2Int(ballCell.x + sign * WallDistance, ballCell.y + k)
                : new Vector2Int(ballCell.x + k, ballCell.y + sign * WallDistance);
            if (!layout.IsFloor(cell.x, cell.y))
            {
                continue;
            }

            RakeGate gate = generator.SpawnGate(LevelLayout.CellCenter(cell), alongX);
            if (gate != null)
            {
                gate.SetClosed(true);
                gates.Add(gate);
            }
        }

        Say("RAKE WALL!", "");
        GameFeel.Shake(0.15f);
        yield return new WaitForSeconds(WallSeconds);

        foreach (RakeGate gate in gates)
        {
            if (gate != null)
            {
                gate.SetClosed(false);
            }
        }

        yield return new WaitForSeconds(0.5f);
        foreach (RakeGate gate in gates)
        {
            if (gate != null)
            {
                Destroy(gate.gameObject);
            }
        }
    }
}
