using UnityEngine;

/// <summary>
/// The caltrops on the ground, added to the ball by CaltropsAbility: enemies on one are hurt and
/// slowed. With an endless lifetime (Bed of Nails) they stay until the room or boss is beaten, even
/// if the ball lands in water meanwhile.
/// </summary>
public class CaltropTrail : GroundTrail
{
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
