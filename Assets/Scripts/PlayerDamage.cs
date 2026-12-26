using System.Collections.Generic;
using UnityEngine;

public class PlayerDamage : MonoBehaviour
{
    /// <summary>The ball's own hit killed an enemy (not a blessing): trick shots count these.</summary>
    public static event System.Action<HealthController> BallKilled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        BallKilled = null;
    }

    /// <summary>The ball's own damage landed on <paramref name="enemy"/>: report the kill if it was one.</summary>
    public static void ReportBallKill(HealthController enemy)
    {
        if (enemy.IsDead)
        {
            AbilityUtil.ReportIfKilled(enemy);
            BallKilled?.Invoke(enemy);
        }
    }

    private Rigidbody2D rb;
    private Ball ball;
    private BallAbilities abilities;

    [Header("Damage")]
    [Tooltip("Flat damage added to every hit. The value saved on Player.prefab is the one the game uses.")]
    [SerializeField] private float damageAmount = 0f;
    [Tooltip("Damage per unit of speed (9: a 10 u/s hit deals 90). The value saved on Player.prefab is the one the game uses.")]
    [SerializeField] private float damageMultiplier = 9f;
    [Tooltip("The ball must be moving at least this fast to hurt anything.")]
    [SerializeField] private float minimumDamageSpeed = 1.5f;

    [Header("Hit Feedback")]
    [SerializeField] private Sprite[] hitSparkFrames;
    [Tooltip("For a middling hit: HitWeight makes it lighter for a tap, and heavier for a full shot or a kill.")]
    [SerializeField] private float hitStopDuration = 0.05f;
    [SerializeField] private float hitShake = 0.35f;

    /// <summary>
    /// True while the ball is moving fast enough to hurt enemies. Enemy contact damage is ignored
    /// then, so a hit that kills an enemy never also hurts the ball (both triggers fire in the same
    /// physics step and their order is arbitrary).
    /// </summary>
    public bool IsDangerous => rb != null && rb.velocity.sqrMagnitude >= minimumDamageSpeed * minimumDamageSpeed;

    /// <summary>What a hit at <paramref name="speed"/> deals (before the target's own modifiers).</summary>
    public float DamageAtSpeed(float speed) => damageAmount + speed * damageMultiplier;

    /// <summary>What a hit on <paramref name="enemy"/> at <paramref name="speed"/> deals, blessings and relics included, if it isn't critical.</summary>
    public float HitDamage(HealthController enemy, float speed) => DamageAtSpeed(speed) * HitMultiplier(enemy, out _, out _);

    /// <summary>
    /// Does the ball win a touch with <paramref name="enemy"/>, so the enemy's contact damage is
    /// ignored? Yes if it's flying over. Otherwise only if it's moving fast enough to bowl straight through (the hole's
    /// EnemyDifficulty.BowlThroughSpeed: 7 u/s, 8 from hole 10, and less for a tee sliding on ice), or its hit right now is enough to
    /// finish the enemy off. A slower ball that only wounds a tough enemy still gets hurt.
    /// </summary>
    public bool Overpowers(HealthController enemy)
    {
        if (ball.IsAirborne)
        {
            return true;
        }

        if (!IsDangerous)
        {
            return false;
        }

        float speed = rb.velocity.magnitude;
        bool sliding = enemy != null && enemy.TryGetComponent(out TeeEnemy tee) && tee.IsSliding;
        if (speed >= EnemyDifficulty.BowlThroughSpeed - (sliding ? TeeEnemy.SlideBowlDiscount : 0f))
        {
            return true;
        }

        if (enemy != null && enemy.TryGetComponent(out EliteEnemy elite) && elite.StopsHit(speed))
        {
            return enemy.IsDead; // its shield stops the hit, so the ball can't win the touch
        }

        return enemy != null && (enemy.IsDead ||
            HitDamage(enemy, speed) * enemy.DamageTakenMultiplier
            >= enemy.CurrentHealth - RelicEffects.FinishBelow(enemy));
    }

    /// <summary>
    /// What blessings (Lightning Rod) and relics multiply this hit by. <paramref name="fromBlessings"/> is the
    /// blessings' part, and <paramref name="source"/> the one that gets the credit for it.
    /// </summary>
    private float HitMultiplier(HealthController enemy, out AbilityDefinition source, out float fromBlessings)
    {
        source = null;
        fromBlessings = abilities != null ? abilities.BallHitMultiplier(enemy, out source) : 1f;
        return fromBlessings * (RelicEffects.Active != null ? RelicEffects.Active.BallDamageMultiplier(enemy) : 1f);
    }

    /// <summary>How heavy a hit feels: 0.4 for the softest tap, 1.4 at full-shot speed, and half as much again for a kill.</summary>
    private float HitWeight(float speed, bool killed) =>
        Mathf.Lerp(0.4f, 1.4f, Mathf.InverseLerp(minimumDamageSpeed, ball.MaxPower, speed)) * (killed ? 1.5f : 1f);

    private void Awake()
    {
        rb = GetComponentInParent<Rigidbody2D>();
        ball = GetComponentInParent<Ball>();
        abilities = GetComponentInParent<BallAbilities>();
    }

    private void OnEnable() => ball.OnLanded += HandleLanded;
    private void OnDisable() => ball.OnLanded -= HandleLanded;

    /// <summary>A lob came down: everything close by takes a ball hit, a guarded front or not.</summary>
    private void HandleLanded(float speed)
    {
        Vector2 at = rb.position;
        AbilityUtil.SpawnSized(HudArt.Default.Frames("LobLand"), at, ClubUpgrades.LandingRadius * 2f, 18f);
        GameFeel.Shake(0.2f);

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        foreach (HealthController enemy in new List<HealthController>(AbilityUtil.EnemiesInRadius(at, ClubUpgrades.LandingRadius, null, true)))
        {
            if (enemy != null && !enemy.IsDead)
            {
                Strike(enemy, speed, enemy.transform.position, true);
                if (ClubUpgrades.Has(ClubUpgrade.SandWedge) && !enemy.IsDead && enemy.GetComponent<BossBase>() == null)
                {
                    EnemyStatus.Of(enemy).Daze(ClubUpgrades.SandDaze);
                }
            }
        }
    }

    private void OnTriggerStay2D(Collider2D coll)
    {
        TryDealDamage(coll);
    }

    private void TryDealDamage(Collider2D coll)
    {
        if (ball.IsAirborne || !coll.TryGetComponent(out HealthController health))
        {
            return;
        }

        float speed = rb.velocity.magnitude;
        if (speed >= minimumDamageSpeed)
        {
            Strike(health, speed, coll.ClosestPoint(rb.position), false);
        }
    }

    /// <summary>The ball hits <paramref name="health"/> at <paramref name="speed"/>, rolling or landing on it.</summary>
    private void Strike(HealthController health, float speed, Vector2 hitPoint, bool fromAbove)
    {
        if (health.TryGetComponent(out Magpie magpie) && magpie.IsHigh)
        {
            return; // the ball rolls by underneath
        }

        // A Shielded or Icebound elite shrugs off slow hits (it sparks instead).
        if (EliteEnemy.ShieldBlocks(health, speed, hitPoint, hitSparkFrames))
        {
            return;
        }

        // A Rake Knight's front turns the ball away, unless it comes down on him.
        if (!fromAbove && FrontGuard.Blocks(health, rb, hitPoint, hitSparkFrames))
        {
            return;
        }

        RelicEffects relics = RelicEffects.Active;
        bool crit = relics != null && relics.RollBallCrit();
        float damage = DamageAtSpeed(speed) * HitMultiplier(health, out AbilityDefinition bonusSource, out float multiplier);
        if (crit)
        {
            damage *= Relics.CritMultiplier;
        }

        float hit = damage; // without the caddie's certain kill, for Shotgun Start
        if (health.TryGetComponent(out UmbrellaCaddie caddie))
        {
            damage = Mathf.Max(damage, caddie.LethalDamage); // goes down to any hit from the ball
        }

        float before = health.CurrentHealth;
        if (!health.TakeDamage(damage))
        {
            return;
        }

        RelicEffects.Finish(health);

        // The run stats: the ball's own hit, and the part a blessing added to it.
        float dealt = EnemyStatus.CreditMark(health, before - Mathf.Max(0f, health.CurrentHealth));
        float bonusShare = bonusSource != null && multiplier > 1f ? 1f - 1f / multiplier : 0f;
        RunState.RecordDamage(null, dealt * (1f - bonusShare));
        RunState.RecordDamage(bonusSource, dealt * bonusShare);

        SpriteFx.Spawn(hitSparkFrames, hitPoint, 20f, "Ability", 5);

        // Asked before the relics and blessings react: one that finishes the enemy off reports that kill itself.
        bool ballKilled = health.IsDead;
        float weight = HitWeight(speed, ballKilled);
        GameFeel.HitStop(hitStopDuration * weight);
        GameFeel.Shake(hitShake * weight);

        if (relics != null)
        {
            relics.HandleBallHit(health, hitPoint, hit);
        }

        if (crit)
        {
            RelicEffects.CritLanded(health, before, null);
        }

        if (abilities != null)
        {
            abilities.NotifyEnemyHit(health, hitPoint); // blessings: Ice Nova, Chain Lightning, ...
        }

        if (ballKilled)
        {
            ReportBallKill(health);
        }
    }
}
