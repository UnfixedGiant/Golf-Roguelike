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

    private Rigidbody2D rb;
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

    /// <summary>
    /// Does the ball win a touch with <paramref name="enemy"/>, so the enemy's contact damage is
    /// ignored? Only if it's moving fast enough to bowl straight through (the hole's
    /// EnemyDifficulty.BowlThroughSpeed: 7 u/s, 8 from hole 10), or its hit right now is enough to
    /// finish the enemy off. A slower ball that only wounds a tough enemy still gets hurt.
    /// </summary>
    public bool Overpowers(HealthController enemy)
    {
        if (!IsDangerous)
        {
            return false;
        }

        float speed = rb.velocity.magnitude;
        if (speed >= EnemyDifficulty.BowlThroughSpeed)
        {
            return true;
        }

        if (enemy != null && enemy.TryGetComponent(out EliteEnemy elite) && elite.Trait == EliteTrait.Shielded
            && speed < EliteEnemy.ShieldSpeed)
        {
            return enemy.IsDead; // its shield stops the hit, so the ball can't win the touch
        }

        return enemy != null && (enemy.IsDead ||
            DamageAtSpeed(speed) * HitMultiplier(enemy, out _) * enemy.DamageTakenMultiplier >= enemy.CurrentHealth);
    }

    /// <summary>What blessings multiply this hit by (none do now; relics will, PLAN.md Phase 13), and which one gets the credit for the extra.</summary>
    private float HitMultiplier(HealthController enemy, out AbilityDefinition source)
    {
        source = null;
        return abilities != null ? abilities.BallHitMultiplier(enemy, out source) : 1f;
    }

    private void Awake()
    {
        rb = GetComponentInParent<Rigidbody2D>();
        abilities = GetComponentInParent<BallAbilities>();
    }

    private void OnTriggerStay2D(Collider2D coll)
    {
        TryDealDamage(coll);
    }

    private void TryDealDamage(Collider2D coll)
    {
        HealthController health = coll.GetComponent<HealthController>();
        if (health == null)
        {
            return;
        }

        float speed = rb.velocity.magnitude;
        if (speed < minimumDamageSpeed)
        {
            return;
        }

        if (health.TryGetComponent(out Magpie magpie) && magpie.IsHigh)
        {
            return; // the ball rolls by underneath
        }

        // A Shielded elite shrugs off slow hits (it sparks instead).
        if (EliteEnemy.ShieldBlocks(health, speed, coll.ClosestPoint(rb.position), hitSparkFrames))
        {
            return;
        }

        // A Rake Knight's front turns the ball away.
        if (FrontGuard.Blocks(health, rb, coll.ClosestPoint(rb.position), hitSparkFrames))
        {
            return;
        }

        float multiplier = HitMultiplier(health, out AbilityDefinition bonusSource);
        float damage = DamageAtSpeed(speed) * multiplier;
        if (health.TryGetComponent(out UmbrellaCaddie caddie))
        {
            damage = Mathf.Max(damage, caddie.LethalDamage); // goes down to any hit from the ball
        }

        float before = health.CurrentHealth;
        if (!health.TakeDamage(damage))
        {
            return;
        }

        // The run stats: the ball's own hit, and the part a blessing added to it.
        float dealt = EnemyStatus.CreditMark(health, before - Mathf.Max(0f, health.CurrentHealth));
        float bonusShare = bonusSource != null && multiplier > 1f ? 1f - 1f / multiplier : 0f;
        RunState.RecordDamage(null, dealt * (1f - bonusShare));
        RunState.RecordDamage(bonusSource, dealt * bonusShare);

        Vector2 hitPoint = coll.ClosestPoint(rb.position);
        if (hitSparkFrames != null && hitSparkFrames.Length > 0)
        {
            SpriteFx.Spawn(hitSparkFrames, hitPoint, 20f, "Ability", 5);
        }

        GameFeel.HitStop(hitStopDuration);
        GameFeel.Shake(hitShake);

        // Asked before the blessings react: one that finishes the enemy off reports that kill itself.
        bool ballKilled = health.IsDead;
        if (abilities != null)
        {
            abilities.NotifyEnemyHit(health, hitPoint); // blessings: Ice Nova, Chain Lightning, ...
        }

        if (ballKilled)
        {
            AbilityUtil.ReportIfKilled(health);
            BallKilled?.Invoke(health);
        }
    }
}
