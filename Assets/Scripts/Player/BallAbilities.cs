using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The blessings this run's ball owns, and their levels. Blessings are AbilityDefinition assets
/// (see AbilityLibrary); this component feeds them what the ball does: wall hits, enemy hits and
/// coming to rest, plus the timers of timed blessings.
/// - At most MaxBlessings different blessings. Once that many are owned, level-ups only offer
///   upgrades to them.
/// - At most one blessing of each family (AbilityDefinition.Family): owning Frost Trail rules out
///   every other Trail for the rest of the run.
/// - Blessing state (embers, trails, cooldowns) lives here on the ball, never in the shared assets.
/// - A blessing at its max level can evolve (Evolve): it moves to its EvolvedLevel and keeps its slot.
/// </summary>
public class BallAbilities : MonoBehaviour
{
    public const int MaxBlessings = 5;

    [Header("References")]
    [SerializeField] private Rigidbody2D rb;

    [Header("Testing")]
    [Tooltip("Blessings the ball starts the run with (one level each). For testing.")]
    [SerializeField] private AbilityDefinition[] startingBlessings;

    private readonly List<AbilityDefinition> owned = new List<AbilityDefinition>();
    private readonly Dictionary<AbilityDefinition, int> levels = new Dictionary<AbilityDefinition, int>();
    private readonly Dictionary<AbilityDefinition, float> cooldownUntil = new Dictionary<AbilityDefinition, float>();
    private readonly Dictionary<AbilityDefinition, float> tickTimers = new Dictionary<AbilityDefinition, float>();

    private Ball ball;
    private HealthController health;

    public Rigidbody2D Body => rb;
    public Ball Ball => ball;
    public HealthController Health => health;
    public IReadOnlyList<AbilityDefinition> Owned => owned;
    public int TotalLevels { get; private set; }

    /// <summary>A blessing was gained or upgraded (definition, new level).</summary>
    public event Action<AbilityDefinition, int> OnBlessingChanged;

    private void Awake()
    {
        if (rb == null)
        {
            rb = GetComponent<Rigidbody2D>();
        }

        ball = GetComponent<Ball>();
        health = GetComponent<HealthController>();
    }

    private void OnEnable()
    {
        if (ball != null)
        {
            ball.OnStopped += HandleStopped;
            ball.OnShot += HandleShot;
        }

        if (health != null)
        {
            health.OnDamaged.AddListener(HandleHurt);
        }

        AbilityUtil.EnemyKilled += HandleEnemyKilled;
    }

    private void OnDisable()
    {
        if (ball != null)
        {
            ball.OnStopped -= HandleStopped;
            ball.OnShot -= HandleShot;
        }

        if (health != null)
        {
            health.OnDamaged.RemoveListener(HandleHurt);
        }

        AbilityUtil.EnemyKilled -= HandleEnemyKilled;
    }

    private void Start()
    {
        if (startingBlessings == null)
        {
            return;
        }

        foreach (AbilityDefinition blessing in startingBlessings)
        {
            if (blessing != null)
            {
                Upgrade(blessing);
            }
        }
    }

    // ------------------------------------------------------------------ levels

    public int GetLevel(AbilityDefinition blessing)
    {
        return blessing != null && levels.TryGetValue(blessing, out int level) ? level : 0;
    }

    public bool IsMaxed(AbilityDefinition blessing)
    {
        return GetLevel(blessing) >= blessing.MaxLevel;
    }

    public bool IsEvolved(AbilityDefinition blessing)
    {
        return blessing != null && blessing.IsEvolved(GetLevel(blessing));
    }

    /// <summary>Owned, at its max level, not evolved yet, and it has an evolution.</summary>
    public bool CanEvolve(AbilityDefinition blessing)
    {
        return blessing != null && blessing.HasEvolution && GetLevel(blessing) == blessing.MaxLevel;
    }

    /// <summary>Owned blessings ready to evolve, in the order they were gained.</summary>
    public List<AbilityDefinition> EvolvePool()
    {
        return owned.FindAll(CanEvolve);
    }

    /// <summary>Evolve a maxed blessing (see AbilityDefinition). Returns false if it can't.</summary>
    public bool Evolve(AbilityDefinition blessing)
    {
        if (!CanEvolve(blessing))
        {
            return false;
        }

        int level = blessing.EvolvedLevel;
        TotalLevels += level - levels[blessing];
        levels[blessing] = level;
        RunState.RecordEvolution();
        using (AbilityUtil.Attribute(blessing))
        {
            blessing.OnLevelChanged(this, level);
        }

        OnBlessingChanged?.Invoke(blessing, level);
        return true;
    }

    /// <summary>
    /// A blessing can be picked: owned and not maxed, or new while there's room and no blessing of
    /// its family is owned.
    /// </summary>
    public bool CanUpgrade(AbilityDefinition blessing)
    {
        if (blessing == null || IsMaxed(blessing))
        {
            return false;
        }

        if (GetLevel(blessing) > 0)
        {
            return true;
        }

        return owned.Count < MaxBlessings && OwnedOfFamily(blessing.Family) == null;
    }

    /// <summary>The owned blessing of <paramref name="family"/>, or null (always null for None).</summary>
    public AbilityDefinition OwnedOfFamily(BlessingFamily family)
    {
        if (family == BlessingFamily.None)
        {
            return null;
        }

        for (int i = 0; i < owned.Count; i++)
        {
            if (owned[i].Family == family)
            {
                return owned[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Gain a blessing or raise its level by <paramref name="gain"/> (cards always give 1),
    /// capped at its max level. Returns false if that isn't allowed.
    /// </summary>
    public bool Upgrade(AbilityDefinition blessing, int gain = 1)
    {
        if (!CanUpgrade(blessing))
        {
            return false;
        }

        int before = GetLevel(blessing);
        int level = Mathf.Min(blessing.MaxLevel, before + Mathf.Max(1, gain));
        if (before == 0)
        {
            owned.Add(blessing);
            RunState.RecordBlessingsOwned(owned.Count);
        }

        levels[blessing] = level;
        TotalLevels += level - before;
        using (AbilityUtil.Attribute(blessing))
        {
            blessing.OnLevelChanged(this, level);
        }

        OnBlessingChanged?.Invoke(blessing, level);
        return true;
    }

    /// <summary>
    /// Blessings a level-up may offer: every one that is unlocked (Achievements), can still be upgraded
    /// and hasn't been banished this run. Once MaxBlessings are owned, that means only those.
    /// </summary>
    public List<AbilityDefinition> OfferPool()
    {
        List<AbilityDefinition> pool = new List<AbilityDefinition>();
        foreach (AbilityDefinition blessing in AbilityLibrary.All)
        {
            if (CanUpgrade(blessing) && !RunState.IsBanished(blessing) && Achievements.IsUnlocked(blessing))
            {
                pool.Add(blessing);
            }
        }

        return pool;
    }

    /// <summary>
    /// For blessings with a cooldown: true (and the cooldown starts) if it's ready.
    /// </summary>
    public bool TryUseCooldown(AbilityDefinition blessing, float seconds)
    {
        if (cooldownUntil.TryGetValue(blessing, out float until) && Time.time < until)
        {
            return false;
        }

        cooldownUntil[blessing] = Time.time + seconds;
        return true;
    }

    // ------------------------------------------------------------------ hooks

    /// <summary>Runs the timers of timed blessings (AbilityDefinition.TickInterval).</summary>
    private void FixedUpdate()
    {
        if (owned.Count == 0 || (ball != null && ball.IsFrozen))
        {
            return;
        }

        Vector2 origin = rb.position;
        for (int i = 0; i < owned.Count; i++)
        {
            AbilityDefinition blessing = owned[i];
            int level = levels[blessing];
            float interval = blessing.TickInterval(level);
            if (interval <= 0f)
            {
                continue;
            }

            tickTimers.TryGetValue(blessing, out float timer);
            HealthController nearest = AbilityUtil.NearestEnemy(origin, blessing.TickRange(level), null, true);
            if (nearest == null)
            {
                tickTimers[blessing] = Mathf.Max(timer, interval * 0.5f);
                continue;
            }

            timer += Time.fixedDeltaTime;
            if (timer >= interval)
            {
                timer = 0f;
                using (AbilityUtil.Attribute(blessing))
                {
                    blessing.OnTick(this, level, nearest);
                }
            }

            tickTimers[blessing] = timer;
        }
    }

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (owned.Count == 0 || !coll.gameObject.CompareTag("Wall"))
        {
            return;
        }

        // relativeVelocity is the speed at impact; rb.velocity has already bounced by now.
        Vector2 point = coll.GetContact(0).point;
        float speed = coll.relativeVelocity.magnitude;
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnWallHit(this, levels[owned[i]], point, speed);
            }
        }
    }

    /// <summary>Called by PlayerDamage when the ball's own hit damages an enemy.</summary>
    public void NotifyEnemyHit(HealthController enemy, Vector2 point)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnEnemyHit(this, levels[owned[i]], enemy, point);
            }
        }
    }

    /// <summary>
    /// What the owned blessings multiply the ball's own hit on <paramref name="enemy"/> by.
    /// <paramref name="source"/> is the one adding the most, credited with the extra damage (null: none).
    /// Changes nothing, so it can be asked without a hit.
    /// </summary>
    public float BallHitMultiplier(HealthController enemy, out AbilityDefinition source)
    {
        float total = 1f;
        float best = 1f;
        source = null;
        for (int i = 0; i < owned.Count; i++)
        {
            float multiplier = owned[i].BallHitMultiplier(this, levels[owned[i]], enemy);
            total *= multiplier;
            if (multiplier > best)
            {
                best = multiplier;
                source = owned[i];
            }
        }

        return total;
    }

    /// <summary>Called by HoleManager when the ball is sunk: the gold and healing the blessings add to the reward.</summary>
    public SinkBonus NotifyHoleSunk(int strokes, int par)
    {
        SinkBonus total = default;
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                SinkBonus bonus = owned[i].OnHoleSunk(this, levels[owned[i]], strokes, par);
                total.Gold += bonus.Gold;
                total.Heal += bonus.Heal;
            }
        }

        return total;
    }

    private void HandleStopped()
    {
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnBallStopped(this, levels[owned[i]]);
            }
        }
    }

    private void HandleShot(Vector2 launch)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnShot(this, levels[owned[i]], launch);
            }
        }
    }

    private void HandleEnemyKilled(HealthController enemy)
    {
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnEnemyKilled(this, levels[owned[i]], enemy);
            }
        }
    }

    private void HandleHurt()
    {
        for (int i = 0; i < owned.Count; i++)
        {
            using (AbilityUtil.Attribute(owned[i]))
            {
                owned[i].OnPlayerHurt(this, levels[owned[i]]);
            }
        }
    }

    /// <summary>The component of type T on the ball, added if missing (blessing state).</summary>
    public T GetOrAdd<T>() where T : Component
    {
        return TryGetComponent(out T existing) ? existing : gameObject.AddComponent<T>();
    }
}
