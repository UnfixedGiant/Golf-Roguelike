using UnityEngine;

/// <summary>
/// Winter effects on an enemy: frozen (can't move, attack or hurt the ball) or chilled (slower),
/// plus burning (fire evolutions: damage every half second for a while).
/// Added on demand by EnemyStatus.Of, so enemy prefabs don't need it. Enemy movement reads
/// SpeedMultiplier, and EnemyDamage skips contact damage while the enemy is frozen.
/// The tint goes through DamageFlash (the Sprite Flash shader keeps the dark outline), so a red
/// enemy still reads as icy; enemies without DamageFlash get a vertex-colour tint instead.
/// </summary>
[DisallowMultipleComponent]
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

    private float frozenUntil;
    private float dazedUntil;
    private float chilledUntil;
    private float chillSlow;      // 0..1, how much speed a chill takes away
    private float burnUntil;
    private float burnDamage;
    private float nextBurn;
    private AbilityDefinition burnSource;
    private Sprite[] burnFrames;
    private HealthController health;
    private DamageFlash flash;
    private SpriteRenderer[] renderers;
    private Color[] baseColours;
    private int shownState = -1;  // 0 normal, 1 chilled, 2 frozen, 3 burning, 4 dazed

    /// <summary>Frozen, or dazed by mushroom spores: either way it can't move, attack or hurt the ball.</summary>
    public bool IsFrozen => Time.time < frozenUntil || IsDazed;
    public bool IsDazed => Time.time < dazedUntil;
    public bool IsChilled => Time.time < chilledUntil;
    public bool IsBurning => Time.time < burnUntil;

    /// <summary>The enemy's own speed before winter effects (a Swift elite's +40%).</summary>
    public float BaseSpeed { get; set; } = 1f;

    /// <summary>BaseSpeed normally, 0 while frozen, lower while chilled.</summary>
    public float SpeedMultiplier => IsFrozen ? 0f : BaseSpeed * (IsChilled ? 1f - chillSlow : 1f);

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
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseColours = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            baseColours[i] = renderers[i].color;
        }
    }

    public void Freeze(float seconds)
    {
        frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>Dazed by spores (bounce mushrooms): stopped like a freeze, tinted yellow-green instead of icy.</summary>
    public void Daze(float seconds)
    {
        dazedUntil = Mathf.Max(dazedUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>Slow by <paramref name="slow"/> (0.4 = 40% slower). A stronger chill replaces a weaker one.</summary>
    public void Chill(float slow, float seconds)
    {
        if (!IsChilled || slow >= chillSlow)
        {
            chillSlow = Mathf.Clamp01(slow);
        }

        chilledUntil = Mathf.Max(chilledUntil, Time.time + seconds);
        Refresh();
    }

    /// <summary>
    /// Set on fire: <paramref name="damagePerTick"/> every BurnTick seconds for <paramref name="seconds"/>,
    /// credited to <paramref name="source"/>. A hotter burn replaces a weaker one; a new burn extends it.
    /// </summary>
    public void Burn(float damagePerTick, float seconds, AbilityDefinition source, Sprite[] tickFrames = null)
    {
        if (!IsBurning)
        {
            nextBurn = Time.time + BurnTick;
            burnDamage = 0f;
        }

        if (damagePerTick >= burnDamage)
        {
            burnDamage = damagePerTick;
            burnSource = source;
            burnFrames = tickFrames;
        }

        burnUntil = Mathf.Max(burnUntil, Time.time + seconds);
        Refresh();
    }

    private void Update()
    {
        Refresh();
        if (IsBurning && Time.time >= nextBurn && health != null && !health.IsDead)
        {
            nextBurn = Time.time + BurnTick;
            AbilityUtil.Damage(health, burnDamage, burnFrames, source: burnSource);
        }
    }

    private void OnDisable()
    {
        // Pooled or respawned enemies come back clean.
        frozenUntil = 0f;
        dazedUntil = 0f;
        chilledUntil = 0f;
        burnUntil = 0f;
        Refresh();
    }

    private void Refresh()
    {
        int state = Time.time < frozenUntil ? 2 : (IsDazed ? 4 : (IsChilled ? 1 : (IsBurning ? 3 : 0)));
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
