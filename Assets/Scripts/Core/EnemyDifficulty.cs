using UnityEngine;

/// <summary>
/// How hard enemies play on the current hole, set by CourseGenerator from the hole's band
/// (LevelSettings) every time a hole is built. Enemies read it when they act, so nothing has to be
/// passed down to them when they spawn. Outside a run (the clubhouse) the defaults apply.
/// </summary>
public static class EnemyDifficulty
{
    /// <summary>Scales every enemy telegraph: tee and flag wind-ups, the gopher's shake, the ball machine's lamp.</summary>
    public static float Telegraph { get; private set; } = 1f;

    /// <summary>Enemies aim where the ball will be this many seconds ahead (tee dashes, ball machine volleys, the laser's aim line).</summary>
    public static float AimLead { get; private set; } = 0.25f;

    /// <summary>Dashes in a row once a tee commits to an attack (2 from hole 10: it re-aims between them).</summary>
    public static int TeeDashes { get; private set; } = 1;

    /// <summary>A ball at least this fast bowls through enemies without taking their contact damage (PlayerDamage.Overpowers).</summary>
    public static float BowlThroughSpeed { get; private set; } = 7f;

    /// <summary>
    /// Scales how fast enemies get about: tee walks and dashes (a dash keeps its length, it's just
    /// quicker), gopher tunnelling, the Umbrella Caddie's walk. Telegraphs and attack timers don't
    /// change, so attacks stay as readable. Bosses aren't affected (each is tuned on its own).
    /// </summary>
    public const float MoveSpeed = 1.2f;

    /// <summary>From hole 4: one enemy in each spawn group lands right beside where the ball will stop.</summary>
    public static bool Ambushes { get; private set; }

    /// <summary>
    /// This enemy's telegraph multiplier: the hole's <see cref="Telegraph"/>, shorter for a Swift elite.
    /// </summary>
    public static float TelegraphFor(Component enemy)
    {
        return Telegraph * EliteEnemy.TelegraphFactor(enemy);
    }

    /// <summary>
    /// A winter course: its enemies can be chilled but not frozen (a freeze only slows them), and take
    /// <see cref="WinterBornFireDamage"/> times the damage from Fire blessings.
    /// </summary>
    public static bool WinterBorn { get; private set; }
    public const float WinterBornFireDamage = 1.25f;
    /// <summary>How much a freeze slows a winter-born enemy instead.</summary>
    public const float WinterBornFreezeSlow = 0.5f;

    private static readonly RaycastHit2D[] WallHits = new RaycastHit2D[1];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDefaults()
    {
        Apply(null, false);
    }

    public static void Apply(LevelSettings settings, bool winterBorn)
    {
        WinterBorn = winterBorn;
        Telegraph = settings != null ? Mathf.Max(0.1f, settings.telegraphMultiplier) : 1f;
        AimLead = settings != null ? Mathf.Max(0f, settings.aimLead) : 0.25f;
        TeeDashes = settings != null ? Mathf.Max(1, settings.teeDashes) : 1;
        BowlThroughSpeed = settings != null ? settings.bowlThroughSpeed : 7f;
        Ambushes = settings != null && settings.ambushes;
    }

    /// <summary>
    /// Where to aim at the ball: its position <see cref="AimLead"/> seconds ahead at its current
    /// velocity, stopped short of the first wall on the way (the ball bounces there, it doesn't
    /// go through).
    /// </summary>
    public static Vector2 LeadTarget(Ball ball)
    {
        if (ball == null || ball.Body == null)
        {
            return Vector2.zero;
        }

        Vector2 position = ball.Body.position;
        Vector2 step = ball.Body.velocity * AimLead;
        float distance = step.magnitude;
        if (distance < 0.01f)
        {
            return position;
        }

        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Wall"));
        Vector2 direction = step / distance;
        if (Physics2D.Raycast(position, direction, filter, WallHits, distance) > 0)
        {
            distance = Mathf.Max(0f, WallHits[0].distance - 0.25f);
        }

        return position + direction * distance;
    }
}
