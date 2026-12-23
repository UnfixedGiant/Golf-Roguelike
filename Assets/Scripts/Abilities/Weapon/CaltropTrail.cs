using UnityEngine;

/// <summary>
/// The caltrops on the ground, added to the ball by CaltropsAbility: enemies on one are hurt and
/// slowed. With an endless lifetime (Bed of Nails) they stay until the room or boss is beaten, even
/// if the ball lands in water meanwhile.
/// </summary>
public class CaltropTrail : GroundTrail
{
    private const int RingCount = 8;
    private const float RingRadius = 1.2f;

    private float slow;
    private float slowSeconds;
    private bool untilCleared;
    private int hole;

    protected override string TrailName => "Caltrops";

    public void Configure(Sprite[] caltropFrames, Sprite[] impact, float dropSpeed, float dropSpacing, float touchRadius,
                          float seconds, float tickDamage, float tickSeconds, float scatter, int limit,
                          float slowAmount, float slowFor)
    {
        slow = slowAmount;
        slowSeconds = slowFor;
        untilCleared = float.IsInfinity(seconds);
        hole = RunState.CurrentHole;
        Scatter = scatter;
        MaxPatches = limit;
        ConfigureTrail(caltropFrames, 0f, dropSpeed, dropSpacing, touchRadius, seconds, tickDamage, tickSeconds, impact);
    }

    /// <summary>A handful thrown out round the ball (Full Bag).</summary>
    public void ScatterRing()
    {
        Vector2 centre = Ball.Body.position;
        for (int i = 0; i < RingCount; i++)
        {
            Vector2 at = centre + (Vector2)(Quaternion.Euler(0f, 0f, i * 360f / RingCount) * Vector2.right) * RingRadius;
            if (AbilityUtil.HasLineOfSight(centre, at))
            {
                Drop(at);
            }
        }
    }

    private void OnEnable()
    {
        RoomController.OnRoomCleared += HandleRoomCleared;
        BossRoom.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDisable()
    {
        RoomController.OnRoomCleared -= HandleRoomCleared;
        BossRoom.OnBossDefeated -= HandleBossDefeated;
    }

    private void HandleRoomCleared(RoomController room) => ClearNails();
    private void HandleBossDefeated(BossRoom room) => ClearNails();

    private void ClearNails()
    {
        if (untilCleared)
        {
            Clear();
        }
    }

    protected override void HandleTeleported(Vector2 from, Vector2 to)
    {
        // CurrentHole has already moved on when a new hole places the ball on its tee.
        if (untilCleared && RunState.CurrentHole == hole)
        {
            return;
        }

        hole = RunState.CurrentHole;
        base.HandleTeleported(from, to);
    }

    protected override void OnDamageTick(HealthController enemy, float amount)
    {
        EnemyStatus.Of(enemy).Hobble(slow, slowSeconds);
        base.OnDamageTick(enemy, amount);
    }
}
