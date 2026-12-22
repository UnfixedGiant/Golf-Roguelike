using UnityEngine;

/// <summary>
/// Laser flag: its eye charges while a thin red aim line follows the ball, the line locks for a
/// moment (the cue to move), then a beam fires down it and sweeps after the ball at a limited
/// turn rate. A ball that keeps rolling outruns the sweep; one sitting still gets hit. The beam
/// stops at walls, gates and solid props, and hurts on every touch (with a short cooldown).
/// </summary>
public class LaserFlag : PlantedEnemy
{
    private const float PixelsPerUnit = 16f;

    [Header("Beam")]
    [SerializeField] private float maxLength = 12f;
    [SerializeField] private float beamDuration = 1.3f;
    [Tooltip("How fast the beam swings after the ball (degrees per second).")]
    [SerializeField] private float turnRate = 25f;
    [Tooltip("The aim line stops following the ball for this long before firing.")]
    [SerializeField] private float aimLockTime = 0.75f;
    [Tooltip("Half the beam's hurting width (the art is 7 px wide; the hot core is about 5).")]
    [SerializeField] private float beamHalfWidth = 2.5f / 16f;
    [SerializeField] private float damage = 10f;
    [Tooltip("Seconds before the beam can hurt the ball again (the ball's own invincibility after a hit " +
             "also applies, so a ball left in the beam is hit about once a second).")]
    [SerializeField] private float hitCooldown = 0.5f;

    [Header("Beam Art")]
    [Tooltip("Cross-sections of the beam, 1 px long, pivot on the left edge (stretched along the beam).")]
    [SerializeField] private Sprite[] beamFrames;
    [SerializeField] private Sprite aimSprite;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private Sprite[] hitSparkFrames;
    [SerializeField] private float beamFps = 20f;

    private SpriteRenderer beam;
    private SpriteRenderer aim;
    private SpriteRenderer impact;
    private float aimAngle;
    private float beamAngle;
    private float beamTimer;
    private float fxTime;
    private float hurtReadyAt;

    protected override void Awake()
    {
        base.Awake();
        beam = CreatePart("Beam", 4);
        aim = CreatePart("Aim Line", 3);
        impact = CreatePart("Impact", 5);
        HideAll();
    }

    private SpriteRenderer CreatePart(string partName, int order)
    {
        GameObject go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = "Ability";
        sr.sortingOrder = order;
        return sr;
    }

    // The aim line locks before firing; turning after that would move the eye off the line.
    protected override bool FacesBallDuringWindup => false;

    protected override void BeginWindup()
    {
        aimAngle = AngleToBall();
        fxTime = 0f;
        aim.sprite = aimSprite;
        aim.enabled = true;
    }

    protected override void UpdateWindup(float dt)
    {
        fxTime += dt;
        bool locked = WindupProgress >= 1f - aimLockTime / Mathf.Max(0.01f, WindupDuration);
        if (!locked)
        {
            FaceTowards(BallPosition - (Vector2)transform.position);
            aimAngle = AngleToBall();
        }

        // Flickers while tracking, blinks hard once locked.
        float rate = locked ? 24f : 10f;
        float alpha = Mathf.FloorToInt(fxTime * rate) % 2 == 0 ? (locked ? 1f : 0.75f) : 0.35f;
        aim.color = new Color(1f, 1f, 1f, alpha);
        PlaceStrip(aim.transform, aimAngle, out _);
    }

    protected override void BeginAttack()
    {
        aim.enabled = false;
        beamAngle = aimAngle;
        beamTimer = beamDuration;
        fxTime = 0f;
        beam.enabled = true;
        impact.enabled = true;
        GameFeel.Shake(0.12f);
    }

    protected override bool UpdateAttack(float dt)
    {
        beamTimer -= dt;
        fxTime += dt;
        beamAngle = Mathf.MoveTowardsAngle(beamAngle, AngleToBall(), turnRate * dt);
        // Swing round with the beam once it is well past vertical (the dead zone stops flicker there).
        FaceTowards(new Vector2(Mathf.Cos(beamAngle * Mathf.Deg2Rad), Mathf.Sin(beamAngle * Mathf.Deg2Rad)), 0.3f);

        if (beamFrames != null && beamFrames.Length > 0)
        {
            beam.sprite = beamFrames[Mathf.FloorToInt(fxTime * beamFps) % beamFrames.Length];
        }

        PlaceStrip(beam.transform, beamAngle, out Vector2 end);
        impact.transform.position = end;
        impact.transform.rotation = Quaternion.identity;
        impact.transform.localScale = Vector3.one;
        if (impactFrames != null && impactFrames.Length > 0)
        {
            impact.sprite = impactFrames[Mathf.FloorToInt(fxTime * beamFps) % impactFrames.Length];
        }

        TryHurtBall(end);
        return beamTimer > 0f;
    }

    protected override void EndAttack()
    {
        HideAll();
    }

    private void HideAll()
    {
        if (beam != null) beam.enabled = false;
        if (aim != null) aim.enabled = false;
        if (impact != null) impact.enabled = false;
    }

    private void TryHurtBall(Vector2 end)
    {
        if (Time.time < hurtReadyAt || Ball == null || Ball.IsOutOfReach)
        {
            return;
        }

        Vector2 start = Muzzle;
        Vector2 ball = BallPosition;
        Vector2 closest = ClosestOnSegment(ball, start, end);
        if ((ball - closest).sqrMagnitude > Sqr(BallRadius + beamHalfWidth))
        {
            return;
        }

        hurtReadyAt = Time.time + hitCooldown;
        if (ShotShields.Catch(closest, end - start, this))
        {
            return;
        }

        HealthController ballHealth = Ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(damage))
        {
            EliteEnemy.Leech(this, damage);
            SpriteFx.Spawn(hitSparkFrames, closest, 20f, "Ability", 6);
            GameFeel.HitStop(0.04f);
            GameFeel.Shake(0.25f);
        }
    }

    /// <summary>Stretch a 1 px wide strip from the muzzle to the first wall (or max length).</summary>
    private void PlaceStrip(Transform strip, float angle, out Vector2 end)
    {
        Vector2 start = Muzzle;
        Vector2 dir = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        float length = WallDistance(start, dir, maxLength);
        end = start + dir * length;

        strip.position = start;
        strip.rotation = Quaternion.Euler(0f, 0f, angle);
        strip.localScale = new Vector3(Mathf.Max(1f, length * PixelsPerUnit), 1f, 1f);
    }

    /// <summary>The aim line leads a moving ball (EnemyDifficulty.AimLead), so rolling through it isn't a free dodge.</summary>
    private float AngleToBall()
    {
        Vector2 d = LeadBallPosition - Muzzle;
        return d.sqrMagnitude > 0.0001f ? Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg : (Facing > 0 ? 0f : 180f);
    }

    private static Vector2 ClosestOnSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 0.0001f)
        {
            return a;
        }

        return a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq);
    }

    private static float Sqr(float v) => v * v;
}
