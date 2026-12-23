using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared helpers for blessings: finding enemies, dealing damage, effects.</summary>
public static class AbilityUtil
{
    public const string FxSortingLayer = "Ability";

    private static readonly Collider2D[] Hits = new Collider2D[64];
    private static readonly RaycastHit2D[] RayHits = new RaycastHit2D[8];

    /// <summary>An enemy died to the player's damage: the ball, a blessing or an explosion.</summary>
    public static event Action<HealthController> EnemyKilled;

    /// <summary>A blessing's damage landed on an enemy (the target, the blessing). Burn ticks don't raise it.</summary>
    public static event Action<HealthController, AbilityDefinition> BlessingHit;

    public static void ReportBlessingHit(HealthController target, AbilityDefinition source)
    {
        if (source != null)
        {
            BlessingHit?.Invoke(target, source);
        }
    }

    /// <summary>A Fire blessing's blast went off (centre, radius): on the Glacier it melts drifts and ice blocks.</summary>
    public static event Action<Vector2, float> FireBlast;

    public static void ReportFireBlast(Vector2 centre, float radius) => FireBlast?.Invoke(centre, radius);

    /// <summary>
    /// The blessing whose effect is running right now, credited with the damage it deals in the run
    /// stats (RunState.BlessingDamage). BallAbilities sets it around every blessing hook; blessing
    /// objects that act later (projectiles, embers, holy circles, frost, blasts) keep the one they
    /// were made under and pass it to <see cref="Damage"/>.
    /// </summary>
    public static AbilityDefinition Source { get; private set; }

    /// <summary>Credit damage dealt inside the scope to <paramref name="blessing"/>: <c>using (AbilityUtil.Attribute(b)) ...</c></summary>
    public static SourceScope Attribute(AbilityDefinition blessing) => new SourceScope(blessing);

    public readonly struct SourceScope : IDisposable
    {
        private readonly AbilityDefinition previous;

        public SourceScope(AbilityDefinition blessing)
        {
            previous = Source;
            Source = blessing;
        }

        public void Dispose() => Source = previous;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        EnemyKilled = null;
        BlessingHit = null;
        FireBlast = null;
        Source = null;
    }

    /// <summary>Call after the player's damage lands; raises EnemyKilled if it was the killing blow.</summary>
    public static void ReportIfKilled(HealthController target)
    {
        if (target != null && target.IsDead)
        {
            RunState.RecordKill();
            EnemyKilled?.Invoke(target);
        }
    }

    /// <summary>
    /// Credit the HP a hit took off <paramref name="target"/> (its health before the hit minus now)
    /// to <paramref name="source"/>, a blessing, or the ball's own hit when null. A mark's part goes to
    /// the blessing that marked the target.
    /// </summary>
    public static void RecordDamage(AbilityDefinition source, HealthController target, float healthBefore)
    {
        if (target != null)
        {
            float dealt = healthBefore - Mathf.Max(0f, target.CurrentHealth);
            RunState.RecordDamage(source, EnemyStatus.CreditMark(target, dealt));
        }
    }

    /// <summary>The first wall (a solid collider tagged Wall) along a short move, for projectiles.</summary>
    public static bool WallCast(Vector2 from, Vector2 delta, out RaycastHit2D wall)
    {
        wall = default;
        float distance = delta.magnitude;
        if (distance <= 0f)
        {
            return false;
        }

        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.Raycast(from, delta / distance, filter, RayHits, distance);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            if (RayHits[i].collider.CompareTag("Wall") && RayHits[i].distance < best)
            {
                best = RayHits[i].distance;
                wall = RayHits[i];
            }
        }

        return best < float.MaxValue;
    }

    private static readonly List<HealthController> Found = new List<HealthController>();
    private static Vector2 sortCentre;
    // One shared delegate: these queries run every physics step, so they mustn't allocate.
    private static readonly Comparison<HealthController> NearestFirst = (a, b) =>
        ((Vector2)a.transform.position - sortCentre).sqrMagnitude.CompareTo(((Vector2)b.transform.position - sortCentre).sqrMagnitude);
    private static readonly RaycastHit2D[] SightHits = new RaycastHit2D[1];
    private static ContactFilter2D sightFilter;
    private static bool sightFilterReady;

    /// <summary>
    /// Nothing solid (walls, closed rake gates, trees, windmills, bumpers: the Wall layer) between
    /// the two points. Starts a hair along the line, so a blast set off on a wall's face (Fire
    /// Explosion) still sees into the room; one aimed through that wall starts inside it and is blocked.
    /// </summary>
    public static bool HasLineOfSight(Vector2 from, Vector2 to)
    {
        if (!sightFilterReady)
        {
            sightFilter = new ContactFilter2D { useTriggers = false };
            sightFilter.SetLayerMask(LayerMask.GetMask("Wall"));
            sightFilterReady = true;
        }

        Vector2 delta = to - from;
        float distance = delta.magnitude;
        const float nudge = 0.12f;
        if (distance <= nudge)
        {
            return true;
        }

        Vector2 direction = delta / distance;
        return Physics2D.Raycast(from + direction * nudge, direction, sightFilter, SightHits, distance - nudge) == 0;
    }

    /// <summary>
    /// Can a blessing at <paramref name="from"/> see this enemy (see HasLineOfSight)? It looks at the
    /// nearest point of the enemy's own collider, not its centre: bosses with a solid core inside
    /// their hit area (The Lighthouse's rock) would otherwise block
    /// every line to themselves.
    /// </summary>
    public static bool CanSee(Vector2 from, HealthController enemy)
    {
        if (enemy == null)
        {
            return false;
        }

        Collider2D body = enemy.GetComponent<Collider2D>();
        Vector2 target = body != null && body.enabled ? body.ClosestPoint(from) : (Vector2)enemy.transform.position;
        return HasLineOfSight(from, target);
    }

    /// <summary>
    /// Living enemies (objects tagged Enemy with a HealthController) whose colliders touch the
    /// circle, nearest first. With <paramref name="inSight"/>, only those with nothing solid
    /// between them and the centre: auto-aimed blessings and blasts stop at walls.
    /// The list is reused: copy it if you need to keep it.
    /// </summary>
    public static List<HealthController> EnemiesInRadius(Vector2 centre, float radius, HealthController exclude = null, bool inSight = false)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        return LivingEnemies(Physics2D.OverlapCircle(centre, radius, filter, Hits), centre, exclude, inSight);
    }

    /// <summary>
    /// Living enemies touching the line (<paramref name="halfWidth"/> either side of it) that can be seen
    /// from <paramref name="seenFrom"/>, nearest to it first. The list is reused, like EnemiesInRadius's.
    /// </summary>
    public static List<HealthController> EnemiesOnLine(Vector2 from, Vector2 to, float halfWidth, Vector2 seenFrom)
    {
        Vector2 delta = to - from;
        Vector2 size = new Vector2(delta.magnitude + halfWidth * 2f, halfWidth * 2f);
        float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        int count = Physics2D.OverlapCapsule((from + to) * 0.5f, size, CapsuleDirection2D.Horizontal, angle, filter, Hits);
        return LivingEnemies(count, seenFrom, null, true);
    }

    /// <summary>The living enemies among the first <paramref name="count"/> Hits, nearest to <paramref name="centre"/> first.</summary>
    private static List<HealthController> LivingEnemies(int count, Vector2 centre, HealthController exclude, bool inSight)
    {
        Found.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = Hits[i];
            GameObject go = hit.attachedRigidbody != null ? hit.attachedRigidbody.gameObject : hit.gameObject;
            if (!go.CompareTag("Enemy"))
            {
                continue;
            }

            if (!go.TryGetComponent(out HealthController health) || health.IsDead || health == exclude || Found.Contains(health))
            {
                continue;
            }

            if (inSight && !CanSee(centre, health))
            {
                continue;
            }

            Found.Add(health);
        }

        sortCentre = centre;
        Found.Sort(NearestFirst);
        return Found;
    }

    /// <summary>Nearest living enemy within range (with <paramref name="inSight"/>, nearest one it can see), or null.</summary>
    public static HealthController NearestEnemy(Vector2 centre, float radius, HealthController exclude = null, bool inSight = false)
    {
        // Sight is checked nearest first, so usually one line cast is enough.
        foreach (HealthController enemy in EnemiesInRadius(centre, radius, exclude))
        {
            if (!inSight || CanSee(centre, enemy))
            {
                return enemy;
            }
        }

        return null;
    }

    /// <summary>
    /// Damage an enemy with a blessing and play an impact effect. Returns true if the damage landed.
    /// Blessing damage ignores the enemy's invincibility frames and doesn't start new ones, so
    /// callers must limit how often they hit the same enemy (rehit delays, ticks, cooldowns).
    /// An enemy under an Umbrella Caddie's umbrella takes less. The damage is credited to
    /// <paramref name="source"/>, or else to the blessing whose hook is running (<see cref="Source"/>),
    /// and grows with that blessing's Rare and Epic bonus (RelicEffects.BlessingDamageMultiplier). A blessing's
    /// hit can be critical. <paramref name="burnTick"/>: a burn's damage, which doesn't count as another hit.
    /// </summary>
    public static bool Damage(HealthController target, float amount, Sprite[] impactFrames = null, float fps = 20f,
                              AbilityDefinition source = null, bool burnTick = false)
    {
        if (target == null)
        {
            return false;
        }

        source = source != null ? source : Source;
        amount *= RelicEffects.BlessingDamageMultiplier(source);
        amount *= UmbrellaCaddie.BlessingDamageFactor(target.transform.position);
        bool crit = source != null && RelicEffects.RollCrit(source); // not a bee's sting
        if (crit)
        {
            amount *= Relics.CritMultiplier;
        }

        float before = target.CurrentHealth;
        if (!target.TakeDamage(amount, true))
        {
            return false;
        }

        if (source != null)
        {
            RecordDamage(source, target, before);
        }

        if (crit)
        {
            RelicEffects.CritLanded(target, before, source);
        }

        if (!burnTick)
        {
            ReportBlessingHit(target, source);
        }

        ReportIfKilled(target);

        if (impactFrames != null && impactFrames.Length > 0)
        {
            SpriteFx.Spawn(impactFrames, target.transform.position, fps, FxSortingLayer, 5);
        }

        return true;
    }

    /// <summary>One-shot effect scaled so its frame width covers <paramref name="worldDiameter"/>.</summary>
    public static SpriteFx SpawnSized(Sprite[] frames, Vector2 position, float worldDiameter, float fps)
    {
        SpriteFx fx = SpriteFx.Spawn(frames, position, fps, FxSortingLayer, 4);
        if (fx != null && frames[0] != null)
        {
            float native = frames[0].bounds.size.x;
            if (native > 0f)
            {
                fx.transform.localScale = Vector3.one * (worldDiameter / native);
            }
        }

        return fx;
    }
}
