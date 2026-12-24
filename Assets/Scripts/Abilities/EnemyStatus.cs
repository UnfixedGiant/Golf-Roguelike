using UnityEngine;

/// <summary>
/// Winter effects on an enemy: frozen (can't move, attack or hurt the ball) or chilled (slower),
/// plus burning (fire evolutions: damage every half second for a while) and the Void's two: marked
/// (takes more damage from everything) and pulled towards a point.
/// Added on demand by EnemyStatus.Of, so enemy prefabs don't need it. Enemy movement reads
/// SpeedMultiplier, and EnemyDamage skips contact damage while the enemy is frozen.
/// The tint goes through DamageFlash (the Sprite Flash shader keeps the dark outline), so a red
/// enemy still reads as icy; enemies without DamageFlash get a vertex-colour tint instead.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-50)] // a pull moves the body before the enemy's own step starts from it
public class EnemyStatus : MonoBehaviour
{
    private static readonly Color IceColour = new Color32(0xcb, 0xdb, 0xfc, 0xff);
    private const float FrozenAmount = 0.6f;
    private const float ChilledAmount = 0.3f;
    private static readonly Color FrozenTint = new Color(0.55f, 0.8f, 1f, 1f);  // vertex-colour fallback
    private static readonly Color ChilledTint = new Color(0.78f, 0.9f, 1f, 1f);
    private static readonly Color FireColour = new Color32(0xdf, 0x71, 0x26, 0xff);
    private const float BurningAmount = 0.35f;
    private static readonly Color BurningTint = new Color(1f, 0.72f, 0.5f, 1f);
    private static readonly Color SporeColour = new Color32(0xd9, 0xe0, 0x6a, 0xff);
    private const float DazedAmount = 0.35f;
    private static readonly Color DazedTint = new Color(0.9f, 1f, 0.6f, 1f);
    /// <summary>Seconds between burn damage ticks.</summary>
    public const float BurnTick = 0.5f;
    private const float MaxBurnOut = 3f; // seconds of an endless burn that Matchbook deals

    private float frozenUntil;
    private float dazedUntil;
    private float chilledUntil;
    private float chilledSince;   // when the chill going on now began, or the last freeze ended
    private float chillSlow;      // 0..1, how much speed a chill takes away
    private float hobbledUntil;
    private float hobbleSlow;     // 0..1, how much speed a hobble takes away
    private float burnUntil;
    private float burnDamage;
    private float nextBurn;
    private int burnStacks;       // Eternal Flame: how many times over it burns
    private AbilityDefinition burnSource;
    private Sprite[] burnFrames;
    /// <summary>What a plain mark adds to the damage an enemy takes (Hex's is stronger).</summary>
    public const float BaseMark = 0.25f;
    public const float BaseMarkSeconds = 4f;
    private const float BossMarkShare = 0.6f; // bosses take +15% from a +25% mark
    private float markedUntil;
    private float markBonus;
    private AbilityDefinition markSource;
    private Sprite[] markFrames;
    private SpriteRenderer sigil;
    private Collider2D bodyCollider;
    private Rigidbody2D body;
    private float pulledUntil;
    private Vector2 pullCentre;
    private float pullSpeed;
    private HealthController health;
    private bool isBoss;
    private DamageFlash flash;
    private SpriteRenderer[] renderers;
    private Color[] baseColours;
    private int shownState = -1;  // 0 normal, 1 chilled, 2 frozen, 3 burning, 4 dazed

    /// <summary>Frozen, or dazed by mushroom spores: either way it can't move, attack or hurt the ball.</summary>
    public bool IsFrozen => Time.time < frozenUntil || IsDazed;
    public bool IsDazed => Time.time < dazedUntil;
    public bool IsChilled => Time.time < chilledUntil;
    /// <summary>Frozen by winter effects (IsFrozen also counts the mushrooms' daze).</summary>
    public bool IsIced => Time.time < frozenUntil;
    /// <summary>Chilled or frozen by winter effects.</summary>
    public bool IsCold => IsIced || IsChilled;
    public bool IsBurning => Time.time < burnUntil;
    public bool IsMarked => Time.time < markedUntil;
    public bool IsPulled => Time.time < pulledUntil;
    /// <summary>The blessing that marked it, while it's marked.</summary>
    public AbilityDefinition MarkedBy => IsMarked ? markSource : null;

    /// <summary>The enemy's own speed before winter effects (a Swift elite's +40%).</summary>
    public float BaseSpeed { get; set; } = 1f;

    /// <summary>BaseSpeed normally, 0 while frozen, lower while chilled or hobbled (the stronger of the two counts).</summary>
    public float SpeedMultiplier => IsFrozen ? 0f
        : BaseSpeed * (1f - Mathf.Max(IsChilled ? chillSlow : 0f, Time.time < hobbledUntil ? hobbleSlow : 0f));

    /// <summary>The status component of an enemy, added the first time it's needed.</summary>
    public static EnemyStatus Of(Component enemy)
    {
        if (enemy == null)
        {
            return null;
        }

        return enemy.TryGetComponent(out EnemyStatus status) ? status : enemy.gameObject.AddComponent<EnemyStatus>();
    }

    /// <summary>Speed multiplier for an enemy that may never have been frozen or chilled.</summary>
    public static float SpeedOf(Component enemy)
    {
        return enemy != null && enemy.TryGetComponent(out EnemyStatus status) ? status.SpeedMultiplier : 1f;
    }

    public static bool IsFrozenNow(Component enemy)
    {
        return enemy != null && enemy.TryGetComponent(out EnemyStatus status) && status.IsFrozen;
    }

    private void Awake()
    {
        flash = GetComponent<DamageFlash>();
        health = GetComponent<HealthController>();
        body = GetComponent<Rigidbody2D>();
        isBoss = GetComponent<BossBase>() != null;
        bodyCollider = GetComponent<Collider2D>();
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseColours = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            baseColours[i] = renderers[i].color;
        }
    }

    public void Freeze(float seconds)
    {
        if (EnemyDifficulty.WinterBorn)
        {
            Chill(EnemyDifficulty.WinterBornFreezeSlow, seconds);
            return;
        }

        if (!IsIced && health != null && !health.IsDead)
        {
            RunState.RecordFreeze(); // achievements: Cold Front
        }

        frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
        chilledSince = Mathf.Max(chilledSince, frozenUntil);
        Refresh();
    }

    /// <summary>End a freeze early (Deep Freeze's ice block broke).</summary>
    public void Thaw()
    {
        frozenUntil = 0f;
        Refresh();
    }

    /// <summary>Dazed (bounce mushrooms' spores, Lightning Rod): stopped like a freeze, tinted yellow-green instead of icy.</summary>
    public void Daze(float seconds)
    {
        dazedUntil = Mathf.Max(dazedUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>Slow by <paramref name="slow"/> (0.4 = 40% slower). A stronger chill replaces a weaker one.</summary>
    public void Chill(float slow, float seconds)
    {
        if (!IsChilled)
        {
            chilledSince = Mathf.Max(Time.time, frozenUntil);
        }

        if (!IsChilled || slow >= chillSlow)
        {
            chillSlow = Mathf.Clamp01(slow);
        }

        chilledUntil = Mathf.Max(chilledUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>Slow without the cold (Caltrops): no icy tint, and it doesn't count for Frostbite.</summary>
    public void Hobble(float slow, float seconds)
    {
        hobbleSlow = Mathf.Clamp01(slow);
        hobbledUntil = Time.time + seconds;
    }

    /// <summary>
    /// Set on fire: <paramref name="damagePerTick"/> every BurnTick seconds for <paramref name="seconds"/>,
    /// credited to <paramref name="source"/>. A hotter burn replaces a weaker one; a new burn extends it.
    /// With Eternal Flame burns never go out, and its own stack.
    /// </summary>
    public void Burn(float damagePerTick, float seconds, AbilityDefinition source, Sprite[] tickFrames = null)
    {
        if (!IsBurning)
        {
            nextBurn = Time.time + BurnTick;
            burnDamage = 0f;
            burnStacks = 1;
        }
        else if (source != null && source.IsLegendary)
        {
            burnStacks = Mathf.Min(burnStacks + 1, EternalFlameAbility.MaxStacks);
        }

        if (damagePerTick >= burnDamage)
        {
            burnDamage = damagePerTick;
            burnSource = source;
            burnFrames = tickFrames;
        }

        burnUntil = RunState.Legendary is EternalFlameAbility ? Mathf.Infinity : Mathf.Max(burnUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>
    /// Deal the rest of the burn at once (Matchbook). An endless one (Eternal Flame) deals its next few seconds'
    /// worth, and goes on burning.
    /// </summary>
    public void BurnOut(Sprite[] impactFrames)
    {
        float ticks = Mathf.Ceil(Mathf.Min(burnUntil - Time.time, MaxBurnOut) / BurnTick);
        if (!float.IsInfinity(burnUntil))
        {
            burnUntil = 0f;
        }

        AbilityUtil.Damage(health, burnDamage * burnStacks * ticks, impactFrames, source: burnSource, burnTick: true);
    }

    /// <summary>
    /// Marked: takes <paramref name="bonus"/> more damage from everything (0.25 = +25%; bosses less) for
    /// <paramref name="seconds"/>, with a sigil over its head. The extra is credited to <paramref name="source"/>.
    /// A mark never replaces a stronger one.
    /// </summary>
    public void Mark(float bonus, float seconds, AbilityDefinition source, Sprite[] sigilFrames)
    {
        if (health == null || health.IsDead)
        {
            return;
        }

        if (TryGetComponent(out BossBase _))
        {
            bonus *= BossMarkShare;
        }

        if (IsMarked && bonus < markBonus)
        {
            return;
        }

        markBonus = bonus;
        markedUntil = Mathf.Max(IsMarked ? markedUntil : 0f, Time.time + seconds);
        markSource = source;
        markFrames = sigilFrames;
        health.MarkMultiplier = 1f + bonus;
    }

    /// <summary>
    /// The mark's part of a hit that dealt <paramref name="dealt"/> to <paramref name="target"/>: credits it to
    /// the blessing that marked it (and Absolute Zero's part to Absolute Zero), and returns the rest.
    /// </summary>
    public static float CreditMark(HealthController target, float dealt)
    {
        float rest = dealt;
        if (target.ColdMultiplier > 1f)
        {
            rest = dealt / target.ColdMultiplier;
            RunState.RecordDamage(RunState.Legendary, dealt - rest);
        }

        if (target.TryGetComponent(out EnemyStatus status) && target.MarkMultiplier > 1f && status.markSource != null)
        {
            float unmarked = rest / target.MarkMultiplier;
            RunState.RecordDamage(status.markSource, rest - unmarked);
            rest = unmarked;
        }

        return rest;
    }

    /// <summary>
    /// Drag it towards <paramref name="centre"/> for <paramref name="seconds"/>. Walls stop it; bosses and
    /// enemies that don't walk stay put (EnemyShove.CanMove).
    /// </summary>
    public void Pull(Vector2 centre, float speed, float seconds)
    {
        if (health == null || body == null || !EnemyShove.CanMove(health))
        {
            return;
        }

        pullCentre = centre;
        pullSpeed = speed;
        pulledUntil = Time.time + seconds;
    }

    private void FixedUpdate()
    {
        if (Time.time >= pulledUntil || health.IsDead)
        {
            return;
        }

        Vector2 way = pullCentre - body.position;
        float distance = way.magnitude;
        if (distance > 0.05f)
        {
            EnemyShove.Step(body, way / distance, Mathf.Min(pullSpeed * Time.fixedDeltaTime, distance));
        }
    }

    private void LateUpdate()
    {
        // Hidden while it has no body to stand over (a Gopher underground).
        bool show = IsMarked && markFrames != null && markFrames.Length > 0 && bodyCollider != null && bodyCollider.enabled;
        if (sigil == null)
        {
            if (!show)
            {
                return;
            }

            sigil = new GameObject("Mark").AddComponent<SpriteRenderer>();
            sigil.transform.SetParent(transform, false);
            sigil.sortingLayerName = AbilityUtil.FxSortingLayer;
            sigil.sortingOrder = 6;
        }

        sigil.enabled = show;
        if (show)
        {
            // Over its head and upright, however the enemy turns or is scaled.
            Bounds bounds = bodyCollider.bounds;
            Vector3 scale = transform.lossyScale;
            sigil.transform.SetPositionAndRotation(new Vector3(bounds.center.x, bounds.max.y + 0.35f), Quaternion.identity);
            sigil.transform.localScale = new Vector3(BlessingProjectile.ArtScale / scale.x, BlessingProjectile.ArtScale / scale.y, 1f);
            sigil.sprite = markFrames[Mathf.FloorToInt(Time.time * 4f) % markFrames.Length];
        }
    }

    private void Update()
    {
        Refresh();
        if (health != null && health.MarkMultiplier != 1f && !IsMarked)
        {
            health.MarkMultiplier = 1f;
        }

        if (IsBurning && Time.time >= nextBurn && health != null && !health.IsDead)
        {
            nextBurn = Time.time + BurnTick;
            AbilityUtil.Damage(health, burnDamage * burnStacks, burnFrames, source: burnSource, burnTick: true);
        }

        if (RunState.Legendary is AbsoluteZeroAbility zero && health != null && !health.IsDead)
        {
            bool neverFreezes = isBoss || EnemyDifficulty.WinterBorn;
            if (!neverFreezes && IsChilled && !IsIced && Time.time - chilledSince >= zero.FreezeAfter)
            {
                Freeze(zero.FreezeSeconds);
            }

            health.ColdMultiplier = neverFreezes ? (IsCold ? zero.ColdBossDamageTaken : 1f) : (IsIced ? zero.FrozenDamageTaken : 1f);
        }
    }

    private void OnEnable()
    {
        // Pooled or respawned enemies come back clean. Not cleared in OnDisable: some enemies switch off
        // as they die, before the blessings that ask how cold they were (Frostbite) hear of it.
        frozenUntil = 0f;
        dazedUntil = 0f;
        chilledUntil = 0f;
        hobbledUntil = 0f;
        burnUntil = 0f;
        markedUntil = 0f;
        pulledUntil = 0f;
        Refresh();
    }

    private void Refresh()
    {
        int state = IsIced ? 2 : (IsDazed ? 4 : (IsChilled ? 1 : (IsBurning ? 3 : 0)));
        if (state == shownState || renderers == null)
        {
            return;
        }

        shownState = state;
        if (flash != null)
        {
            if (state == 3)
            {
                flash.SetStatusTint(FireColour, BurningAmount);
                return;
            }

            if (state == 4)
            {
                flash.SetStatusTint(SporeColour, DazedAmount);
                return;
            }

            flash.SetStatusTint(IceColour, state == 2 ? FrozenAmount : (state == 1 ? ChilledAmount : 0f));
            return;
        }

        Color tint = state == 2 ? FrozenTint : (state == 1 ? ChilledTint : (state == 3 ? BurningTint : (state == 4 ? DazedTint : Color.white)));
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].color = baseColours[i] * tint;
            }
        }
    }
}
