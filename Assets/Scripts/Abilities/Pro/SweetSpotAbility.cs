using UnityEngine;

/// <summary>
/// Pro: a full-power shot (Ball.FullPower) hits the first enemy much harder. The aim dots flash
/// white while the pull is strong enough, and a ring glows round the ball until the bonus is used.
/// Evolution, Perfect Strike: the bonus lasts for the first three enemies, and each of those hits
/// drives the ball on at the speed it was launched at.
/// The ball's own damage grows here, so a Rare or Epic card's bonus is added to the multiplier.
/// </summary>
[CreateAssetMenu(menuName = "Golf Roguelike/Blessings/Sweet Spot", fileName = "SweetSpot")]
public class SweetSpotAbility : AbilityDefinition
{
    [Header("Sweet Spot")]
    [Tooltip("The ring round the ball while the bonus is ready.")]
    [SerializeField] private Sprite[] auraFrames;
    [Tooltip("The burst where the boosted hit lands.")]
    [SerializeField] private Sprite[] strikeFrames;
    [SerializeField] private float baseMultiplier = 1.4f;
    [SerializeField] private float multiplierPerLevel = 0.15f;
    [SerializeField] private float strikeSize = 2f;
    [SerializeField] private float shake = 0.25f;
    [SerializeField] private float hitStop = 0.08f;

    [Header("Evolution: Perfect Strike")]
    [SerializeField] private int perfectHits = 3;

    public float Multiplier(int level) => baseMultiplier + multiplierPerLevel * (level - 1);
    private int Hits(int level) => IsEvolved(level) ? perfectHits : 1;

    protected override string UpgradeText(int level, int next)
    {
        return $"First hit x{Multiplier(level):0.0#} > x{Multiplier(next):0.0#}";
    }

    public override void OnLevelChanged(BallAbilities owner, int level)
    {
        owner.GetOrAdd<SweetSpotStrike>().Configure(auraFrames);
        if (owner.TryGetComponent(out AimPreview preview))
        {
            preview.SweetSpotPower = Ball.FullPower;
        }
    }

    public override void OnShot(BallAbilities owner, int level, Vector2 launch)
    {
        bool full = owner.Ball != null && owner.Ball.LastShotPower01 >= Ball.FullPower;
        owner.GetOrAdd<SweetSpotStrike>().Arm(full ? Hits(level) : 0, launch.magnitude);
    }

    public override float BallHitMultiplier(BallAbilities owner, int level, HealthController enemy)
    {
        return owner.TryGetComponent(out SweetSpotStrike strike) && strike.IsArmed
            ? Multiplier(level) + RunState.BlessingBonus(this)
            : 1f;
    }

    public override void OnEnemyHit(BallAbilities owner, int level, HealthController enemy, Vector2 point)
    {
        if (!owner.TryGetComponent(out SweetSpotStrike strike) || !strike.Use())
        {
            return;
        }

        AbilityUtil.SpawnSized(strikeFrames, point, strikeSize, 20f);
        GameFeel.Shake(shake);
        GameFeel.HitStop(hitStop);

        // Perfect Strike: back up to launch speed. Bosses shove the ball away themselves.
        Vector2 velocity = owner.Body.velocity;
        if (IsEvolved(level) && owner.Ball != null && enemy.GetComponent<BossBase>() == null
            && velocity.magnitude < strike.LaunchSpeed)
        {
            owner.Ball.Redirect(velocity.normalized * strike.LaunchSpeed);
        }
    }
}
