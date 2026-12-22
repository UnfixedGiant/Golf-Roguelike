using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tee Rex (Phase 8c enemy boss, built from the tee): a 2x2-tile royal purple tee with a tiny crown.
///   1. Combos -> stalks the ball, then dashes 3 times (a long wind-up first, shorter ones between
///                that re-aim). After a combo it's dizzy for a moment: the opening to hit it.
///   2. Stomps -> (below 2/3 HP) combos alternate with a ground pound: it leaps, a shadow marks the
///                landing spot, and the landing sends out a shockwave ring and knocks loose 2 tees.
///   3. Enraged -> (below 1/3 HP) it turns red, combos are 4 dashes, and dashes tear up divots of
///                rough that slow the ball.
/// Any fast ball hit hurts it, like every enemy, but only half as much unless it's dizzy or
/// getting up from a stomp: those are the openings. A dash always hurts the ball (it's the
/// telegraphed attack); walking into it only does if the ball doesn't overpower it.
/// It can't be hurt mid-air. BossBase handles phases, freezing and the defeat.
/// </summary>
public class TeeRex : BossBase
{
    private enum Mode { Intro, Stalk, Windup, Dash, Dizzy, Crouch, Air, Land, Dying, Dead }

    public const string BossName = "TEE REX";

    public override string DisplayName => BossName;
    public override string DefeatTitle => "TEE REX TOPPLED!";

    public override bool PhaseBanner(int phase, out string title, out string subtitle)
    {
        title = phase >= 3 ? "TEE REX IS ENRAGED!" : "TEE REX STOMPS!";
        subtitle = phase >= 3 ? "FOUR DASHES, AND DIVOTS" : "STAY OFF ITS SHADOW";
        return phase >= 2;
    }

    [Header("Stalking")]
    [SerializeField] private float walkSpeed = 1.7f;
    [Tooltip("It stops closing in this far from the ball.")]
    [SerializeField] private float keepDistance = 2.2f;
    [Tooltip("Time it stalks before each attack (random in this range).")]
    [SerializeField] private Vector2 stalkTime = new Vector2(1.0f, 1.8f);
    [SerializeField] private float introTime = 1.0f;

    [Header("Dash combo")]
    [SerializeField] private int comboDashes = 3;
    [SerializeField] private int enragedComboDashes = 4;
    [Tooltip("Wind-up before the first dash of a combo (scaled by the band's telegraph multiplier).")]
    [SerializeField] private float firstWindup = 0.6f;
    [Tooltip("Wind-up between dashes of a combo, re-aiming at the ball.")]
    [SerializeField] private float followWindup = 0.35f;
    [Tooltip("The aim stops following the ball for this last part of every wind-up.")]
    [SerializeField] private float aimLockTime = 0.12f;
    [SerializeField] private float dashSpeed = 13f;
    [SerializeField] private float dashDistance = 4.5f;
    [SerializeField] private float dashDamage = 16f;
    [SerializeField] private float dashKnockback = 9f;
    [SerializeField] private float dizzyTime = 1.2f;
    [Tooltip("Ball hits outside its openings (dizzy, getting up from a stomp) deal this share. Blessings always hit in full.")]
    [SerializeField] private float guardedDamage = 0.5f;

    [Header("Ground pound (phase 2+)")]
    [SerializeField] private float crouchTime = 0.3f;
    [Tooltip("Time in the air: the landing shadow shows for this long.")]
    [SerializeField] private float airTime = 0.8f;
    [SerializeField] private float leapHeight = 2.5f;
    [SerializeField] private float landRecovery = 0.55f;
    [Tooltip("The ring grows to this radius (tiles).")]
    [SerializeField] private float shockwaveRadius = 3f;
    [SerializeField] private float shockwaveTime = 0.45f;
    [Tooltip("How far either side of the ring's edge still hits.")]
    [SerializeField] private float shockwaveBand = 0.45f;
    [SerializeField] private float shockwaveDamage = 14f;
    [SerializeField] private float shockwaveKnockback = 7f;
    [SerializeField] private int teesPerPound = 2;
    [SerializeField] private int maxTees = 4;

    [Header("Enraged (phase 3)")]
    [SerializeField] private float enragedSpeedUp = 1.2f;
    [Tooltip("A divot every this many tiles of a dash.")]
    [SerializeField] private float divotSpacing = 0.8f;
    [SerializeField] private float divotLife = 9f;
    [SerializeField] private int maxDivots = 16;
    [Tooltip("Rolling drag on a divot (the course's rough is 1.35).")]
    [SerializeField] private float divotDrag = 2.4f;

    [Header("Contact")]
    [SerializeField] private float bodyRadius = 0.75f;
    [SerializeField] private float contactDamage = 10f;
    [SerializeField] private float contactKnockback = 6f;
    [SerializeField] private float contactCooldown = 0.6f;
    [Tooltip("How far outside its body the ball's centre still counts as touching (about the ball's radius).")]
    [SerializeField] private float contactReach = 0.3f;

    private static readonly Collider2D[] Overlaps = new Collider2D[4];
    private static readonly Vector2 BodyOffset = new Vector2(0f, 0.15f);

    private BossArt art;
    private SpriteRenderer sr;
    private SpriteRenderer stars;
    private SpriteRenderer landingMark;
    private CircleCollider2D circle;

    private Mode mode = Mode.Intro;
    private float timer;
    private float animTime;
    private int dashesLeft;
    private float dashLeft;
    private float divotCarry;
    private bool poundNext;
    private Vector2 aim = Vector2.down;
    private Vector2 leapFrom;
    private Vector2 leapTo;
    private float contactReadyAt;
    private float noBallDamageUntil;
    private int facing = 1;

    private float ringTime = -1f;
    private float ringRadius;
    private Vector2 ringCentre;
    private bool ringHit;

    private readonly List<HealthController> tees = new List<HealthController>();
    private readonly List<GameObject> divots = new List<GameObject>();
    private readonly List<float> divotDeaths = new List<float>();

    public static TeeRex Create(BossContext context, Vector2 position)
    {
        BossArt art = BossArt.Default;
        // Built active, parts first (see BossBase.AddHealthParts), the boss script last.
        GameObject go = NewBossObject("Tee Rex", context.PropRoot, position);
        Material flashMaterial = art != null ? art.flashMaterial : null;
        SpriteRenderer sr = NewRenderer("Body", go.transform, "Enemy", 1, flashMaterial);
        SpriteRenderer stars = NewRenderer("Dizzy Stars", go.transform, "Ability", 1, null);
        stars.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        stars.transform.localScale = Vector3.one * 1.6f;
        stars.enabled = false;

        AddKinematicBody(go);
        CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
        circle.radius = 0.75f;
        circle.offset = BodyOffset;
        AddHealthParts(go, context.Health);

        TeeRex rex = go.AddComponent<TeeRex>();
        rex.art = art;
        rex.sr = sr;
        rex.stars = stars;
        rex.circle = circle;
        rex.SetBodyParts(sr);
        rex.Init(context);
        return rex;
    }

    private void Init(BossContext context)
    {
        InitBoss(context);
        circle.radius = bodyRadius;
        Health.DamageFilters.Add(damage => Health.TakingBlessingDamage || IsOpen ? damage : damage * guardedDamage);

        GameObject mark = new GameObject("Tee Rex Landing");
        mark.transform.SetParent(context.PropRoot, false);
        landingMark = mark.AddComponent<SpriteRenderer>();
        landingMark.sortingLayerName = "Ground";
        landingMark.sortingOrder = 7;
        landingMark.enabled = false;

        mode = Mode.Intro;
        timer = introTime;
        Animate();
    }

    // ------------------------------------------------------------------ behaviour

    private bool Enraged => Phase >= 3;
    /// <summary>Dizzy after a combo, or getting up after a stomp: ball hits land in full.</summary>
    public bool IsOpen => mode == Mode.Dizzy || mode == Mode.Land;
    private float Speed => Enraged ? enragedSpeedUp : 1f;

    /// <summary>Not during its intro, in the air, or just after it knocked the ball away.</summary>
    protected override bool BlocksDamage => mode == Mode.Intro || mode == Mode.Air || Time.time < noBallDamageUntil;

    protected override void Tick(float dt)
    {
        timer -= dt;
        switch (mode)
        {
            case Mode.Intro:
                if (timer <= 0f)
                {
                    BeginStalk();
                }

                break;

            case Mode.Stalk:
                Stalk(dt);
                if (timer <= 0f && BallInPlay())
                {
                    if (poundNext)
                    {
                        BeginCrouch();
                    }
                    else
                    {
                        dashesLeft = Enraged ? enragedComboDashes : comboDashes;
                        BeginWindup(firstWindup);
                    }
                }

                break;

            case Mode.Windup:
                if (timer > aimLockTime * EnemyDifficulty.Telegraph)
                {
                    AimAtBall();
                }

                if (timer <= 0f)
                {
                    mode = Mode.Dash;
                    dashLeft = dashDistance;
                    divotCarry = divotSpacing * 0.5f;
                    GameFeel.Shake(0.12f);
                }

                break;

            case Mode.Dash:
            {
                float step = Mathf.Min(dashLeft, dashSpeed * Speed * dt);
                Vector2 before = body.position;
                bool clear = Sweep(aim, step);
                dashLeft -= step;
                if (Enraged)
                {
                    DropDivots(before, step);
                }

                if (!clear || dashLeft <= 0.001f)
                {
                    if (!clear)
                    {
                        GameFeel.Shake(0.25f);
                        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + aim * 0.8f, 16f, "Enemy", 3);
                    }

                    dashesLeft--;
                    if (dashesLeft > 0)
                    {
                        BeginWindup(followWindup);
                    }
                    else
                    {
                        mode = Mode.Dizzy;
                        timer = dizzyTime;
                        stars.enabled = true;
                        poundNext = Phase >= 2;
                    }
                }

                break;
            }

            case Mode.Dizzy:
                if (timer <= 0f)
                {
                    stars.enabled = false;
                    BeginStalk();
                }

                break;

            case Mode.Crouch:
                if (timer <= 0f)
                {
                    BeginLeap();
                }

                break;

            case Mode.Air:
            {
                float t = 1f - Mathf.Clamp01(timer / airTime);
                body.MovePosition(Vector2.Lerp(leapFrom, leapTo, t));
                if (timer <= 0f)
                {
                    Land();
                }

                break;
            }

            case Mode.Land:
                if (timer <= 0f)
                {
                    poundNext = false;
                    BeginStalk();
                }

                break;
        }
    }

    protected override void AfterTick()
    {
        TickShockwave();
        CheckBallContact();
        ExpireDivots();
    }

    private void BeginStalk()
    {
        mode = Mode.Stalk;
        timer = Random.Range(stalkTime.x, stalkTime.y) / Speed;
    }

    private void Stalk(float dt)
    {
        if (!BallInPlay())
        {
            return;
        }

        Vector2 to = BallPosition - body.position;
        if (to.sqrMagnitude > keepDistance * keepDistance)
        {
            Sweep(to, walkSpeed * Speed * dt);
        }

        FaceTowards(to.x);
    }

    private void BeginWindup(float time)
    {
        mode = Mode.Windup;
        timer = time * EnemyDifficulty.Telegraph / Speed;
        AimAtBall();
    }

    /// <summary>Where the ball will be a moment from now (the band's aim lead), like the tees.</summary>
    private void AimAtBall()
    {
        Vector2 to = EnemyDifficulty.LeadTarget(ball) - body.position;
        if (ball != null && to.sqrMagnitude > 0.01f)
        {
            aim = to.normalized;
            FaceTowards(aim.x);
        }
    }

    private void FaceTowards(float dx)
    {
        if (Mathf.Abs(dx) > 0.2f)
        {
            facing = dx < 0f ? -1 : 1;
        }
    }

    // ------------------------------------------------------------------ ground pound

    private void BeginCrouch()
    {
        mode = Mode.Crouch;
        timer = crouchTime * EnemyDifficulty.Telegraph;
    }

    private void BeginLeap()
    {
        mode = Mode.Air;
        timer = airTime;
        leapFrom = body.position;
        Vector2 target = BallInPlay() ? EnemyDifficulty.LeadTarget(ball) : (Vector2)Arena.center;
        const float margin = 1.6f;
        target.x = Mathf.Clamp(target.x, Arena.xMin + margin, Arena.xMax - margin);
        target.y = Mathf.Clamp(target.y, Arena.yMin + margin, Arena.yMax - margin);
        leapTo = target;
        landingMark.transform.position = leapTo;
        landingMark.enabled = true;
        circle.enabled = false; // the ball rolls under it
        SpriteFx.Spawn(Frames("Dust-Sheet_"), leapFrom, 14f, "Enemy", 3);
    }

    private void Land()
    {
        body.MovePosition(leapTo);
        landingMark.enabled = false;
        circle.enabled = true;
        mode = Mode.Land;
        timer = landRecovery;
        GameFeel.Shake(0.5f);
        GameFeel.HitStop(0.05f);

        ringCentre = leapTo;
        ringTime = 0f;
        ringRadius = 0f;
        ringHit = false;
        SpriteFx ring = SpriteFx.Spawn(Frames("Shockwave"), ringCentre, 6f / shockwaveTime, "Ground", 8);
        if (ring != null)
        {
            ring.transform.localScale = Vector3.one * (shockwaveRadius / 3f);
        }

        KnockLooseTees();
    }

    /// <summary>The ring grows from the landing spot and hits the ball once as its edge passes.</summary>
    private void TickShockwave()
    {
        if (ringTime < 0f)
        {
            return;
        }

        ringTime += Time.fixedDeltaTime;
        float previous = ringRadius;
        ringRadius = shockwaveRadius * Mathf.Clamp01(ringTime / shockwaveTime);
        if (!ringHit && BallInReach())
        {
            Vector2 away = ball.Body.position - ringCentre;
            float d = away.magnitude;
            if (d >= previous - shockwaveBand && d <= ringRadius + shockwaveBand)
            {
                ringHit = true;
                HurtBall(shockwaveDamage, away.sqrMagnitude > 0.0001f ? away.normalized : Vector2.up,
                         shockwaveKnockback, true);
            }
        }

        if (ringTime >= shockwaveTime)
        {
            ringTime = -1f;
        }
    }

    private void KnockLooseTees()
    {
        GameObject prefab = Context.TeePrefab;
        tees.RemoveAll(t => t == null || t.IsDead || !t.gameObject.activeInHierarchy);
        int count = Mathf.Min(teesPerPound, maxTees - tees.Count);
        for (int i = 0; i < count && prefab != null; i++)
        {
            if (!TryTeeSpot(out Vector2 spot))
            {
                continue;
            }

            SpriteFx.Spawn(Context.SpawnFrames, spot, 12f, "Enemy", 5);
            Vector2 d = BallInPlay() ? ball.Body.position - spot : Vector2.down;
            Quaternion facingTee = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
            GameObject tee = Instantiate(prefab, spot, facingTee, Context.PropRoot);
            tee.SetActive(true);
            HealthController teeHealth = tee.GetComponent<HealthController>();
            if (teeHealth != null)
            {
                if (Context.TeeHealthMultiplier > 1f)
                {
                    teeHealth.IncreaseMaximumHealth(teeHealth.MaximumHealth * (Context.TeeHealthMultiplier - 1f));
                }

                tees.Add(teeHealth);
            }
        }
    }

    /// <summary>A free spot 1.5-2.6 tiles from the landing, at least 2.5 from the ball.</summary>
    private bool TryTeeSpot(out Vector2 spot)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float angle = Random.value * Mathf.PI * 2f;
            Vector2 p = leapTo + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(1.5f, 2.6f);
            Vector2Int cell = new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y));
            if (p.x < Arena.xMin + 0.8f || p.x > Arena.xMax - 0.8f || p.y < Arena.yMin + 0.8f || p.y > Arena.yMax - 0.8f
                || (Context.Obstacles != null && Context.Obstacles.IsNoSpawn(cell))
                || (BallInPlay() && Vector2.Distance(p, ball.Body.position) < 2.5f)
                || Physics2D.OverlapCircle(p, 0.35f, WallFilter, Overlaps) > 0)
            {
                continue;
            }

            bool crowded = false;
            foreach (HealthController other in tees)
            {
                if (other != null && Vector2.Distance(p, other.transform.position) < 1.1f)
                {
                    crowded = true;
                    break;
                }
            }

            if (!crowded)
            {
                spot = p;
                return true;
            }
        }

        spot = default;
        return false;
    }

    // ------------------------------------------------------------------ divots (phase 3)

    private void DropDivots(Vector2 from, float travelled)
    {
        divotCarry += travelled;
        while (divotCarry >= divotSpacing)
        {
            divotCarry -= divotSpacing;
            float back = divotCarry; // how far behind its current spot this divot lies
            SpawnDivot(from + aim * (travelled - back));
        }
    }

    private void SpawnDivot(Vector2 at)
    {
        if (divots.Count >= maxDivots)
        {
            RemoveDivot(0);
        }

        GameObject go = new GameObject("Divot");
        go.transform.SetParent(Context.PropRoot, false);
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-20f, 20f));
        SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
        Sprite[] frames = Frames("Divot");
        renderer.sprite = frames != null ? frames[Random.Range(0, frames.Length)] : null;
        renderer.sortingLayerName = "Ground";
        renderer.sortingOrder = 6;
        CircleCollider2D zone = go.AddComponent<CircleCollider2D>();
        zone.isTrigger = true;
        zone.radius = 0.4f;
        go.AddComponent<SurfaceZone>().Setup(SurfaceZone.SurfaceKind.Rough, divotDrag, 1f, Vector2.zero);
        divots.Add(go);
        divotDeaths.Add(Time.time + divotLife);
    }

    private void ExpireDivots()
    {
        for (int i = divots.Count - 1; i >= 0; i--)
        {
            if (divots[i] == null)
            {
                divots.RemoveAt(i);
                divotDeaths.RemoveAt(i);
            }
            else if (Time.time >= divotDeaths[i])
            {
                RemoveDivot(i);
            }
        }
    }

    private void RemoveDivot(int index)
    {
        if (divots[index] != null)
        {
            Destroy(divots[index]);
        }

        divots.RemoveAt(index);
        divotDeaths.RemoveAt(index);
    }

    // ------------------------------------------------------------------ contact

    /// <summary>
    /// The Enemy and Player layers don't collide, so (like the cart) test the ball against its body
    /// every physics step.
    /// </summary>
    private void CheckBallContact()
    {
        if (!BallInReach() || Time.time < contactReadyAt || Transitioning)
        {
            return;
        }

        if (mode == Mode.Intro || mode == Mode.Dizzy || mode == Mode.Air || mode == Mode.Crouch)
        {
            return;
        }

        if (EnemyStatus.IsFrozenNow(this))
        {
            return;
        }

        Vector2 centre = body.position + BodyOffset;
        Vector2 away = ball.Body.position - centre;
        float reach = bodyRadius + contactReach;
        if (away.sqrMagnitude > reach * reach)
        {
            return;
        }

        // A dash always hurts. Otherwise the ball escapes the bump by hitting it fast enough to bowl through.
        bool dashing = mode == Mode.Dash;
        PlayerDamage attacker = ball.GetComponentInChildren<PlayerDamage>();
        if (!dashing && attacker != null && attacker.Overpowers(Health))
        {
            return;
        }

        away = away.sqrMagnitude > 0.0001f ? away.normalized : -aim;
        if (dashing && Vector2.Dot(away, aim) > 0.5f)
        {
            // Head-on: knock the ball to the side of the dash, or it just gets run over again.
            Vector2 side = new Vector2(-aim.y, aim.x);
            float sign = Vector2.Dot(away, side);
            if (Mathf.Abs(sign) < 0.05f)
            {
                sign = Random.value < 0.5f ? -1f : 1f;
            }

            away = (aim + side * Mathf.Sign(sign) * 1.6f).normalized;
        }

        HurtBall(dashing ? dashDamage : contactDamage, away, dashing ? dashKnockback : contactKnockback, dashing);
    }

    private void HurtBall(float damage, Vector2 direction, float knockback, bool heavy)
    {
        contactReadyAt = Time.time + contactCooldown;
        noBallDamageUntil = Time.time + 0.3f;
        ball.Body.velocity = direction * knockback;
        HealthController ballHealth = ball.GetComponent<HealthController>();
        if (ballHealth != null && ballHealth.TakeDamage(damage))
        {
            GameFeel.HitStop(heavy ? 0.07f : 0.04f);
        }

        GameFeel.Shake(heavy ? 0.4f : 0.2f);
    }

    // ------------------------------------------------------------------ phases and defeat

    protected override void OnTransitionStarted(int phase)
    {
        stars.enabled = false;
        landingMark.enabled = false;
        circle.enabled = true;
        if (mode == Mode.Air)
        {
            body.MovePosition(leapTo); // drop where it was going
        }

        mode = Mode.Stalk;
    }

    protected override void OnPhaseEntered(int phase, int previous)
    {
        // Show off the new move straight away: phase 2 opens with a stomp, phase 3 with a combo.
        poundNext = phase == 2;
        BeginStalk();
        timer = 1.1f; // let the phase banner clear first
    }

    protected override IEnumerator DeathSequence()
    {
        mode = Mode.Dying;
        stars.enabled = false;
        landingMark.enabled = false;
        ringTime = -1f;
        sr.transform.localRotation = Quaternion.identity;
        sr.transform.localPosition = Vector3.zero;
        sr.flipX = false;
        WipeTees();

        // Wobble, the crown flies off, then it topples over.
        Sprite[] death = Frames("TeeRex_Death");
        for (int i = 0; i < 6; i++)
        {
            sr.sprite = death != null ? death[0] : sr.sprite;
            sr.transform.localPosition = new Vector3(i % 2 == 0 ? -0.06f : 0.06f, 0f, 0f);
            if (flash != null)
            {
                flash.Flash();
            }

            GameFeel.Shake(0.12f);
            yield return new WaitForSeconds(0.12f);
        }

        sr.transform.localPosition = Vector3.zero;
        StartCoroutine(CrownFlight());
        if (death != null)
        {
            for (int i = 1; i < death.Length; i++)
            {
                sr.sprite = death[i];
                yield return new WaitForSeconds(0.14f);
            }
        }

        Sprite corpse = art != null ? art.Find("TeeRex_Corpse0") : null;
        if (corpse != null)
        {
            sr.sprite = corpse;
        }

        GameFeel.Shake(0.6f);
        GameFeel.HitStop(0.1f);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position + Vector2.right * 0.6f, 14f, "Enemy", 3);
        SpriteFx.Spawn(Frames("Dust-Sheet_"), body.position - Vector2.right * 0.3f, 12f, "Enemy", 3);

        // The body stays as scenery the ball rolls over (it might be lying on the cup).
        mode = Mode.Dead;
        circle.enabled = false;
        gameObject.tag = "Untagged";
        sr.sortingLayerName = ObstacleUtil.SortingLayer;
        sr.sortingOrder = ObstacleUtil.SortingOrder - 2;
        CompleteDefeat();
    }

    /// <summary>The crown pops off in an arc and lands beside the body, where it stays.</summary>
    private IEnumerator CrownFlight()
    {
        Sprite sprite = art != null ? art.Find("TeeRex_Crown0") : null;
        if (sprite == null)
        {
            yield break;
        }

        GameObject go = new GameObject("Tee Rex Crown");
        go.transform.SetParent(Context.PropRoot, false);
        SpriteRenderer crown = go.AddComponent<SpriteRenderer>();
        crown.sprite = sprite;
        crown.sortingLayerName = "Enemy";
        crown.sortingOrder = 3;
        Vector2 from = body.position + new Vector2(0f, 1.1f);
        Vector2 to = body.position + new Vector2(-1.6f, -0.6f);
        const float time = 0.6f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            go.transform.position = Vector2.Lerp(from, to, k) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 1.4f;
            go.transform.rotation = Quaternion.Euler(0f, 0f, k * 540f);
            yield return null;
        }

        go.transform.position = to;
        go.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
        crown.sortingLayerName = ObstacleUtil.SortingLayer;
        crown.sortingOrder = ObstacleUtil.SortingOrder - 1;
    }

    /// <summary>Tee Rex is down: the tees it knocked loose and its divots go with it.</summary>
    private void WipeTees()
    {
        foreach (HealthController tee in tees)
        {
            if (tee != null && !tee.IsDead && tee.gameObject.activeInHierarchy)
            {
                SpriteFx.Spawn(Context.SpawnFrames, tee.transform.position, 12f, "Enemy", 5);
                tee.gameObject.SetActive(false);
            }
        }

        tees.Clear();
        while (divots.Count > 0)
        {
            RemoveDivot(0);
        }
    }

    private void OnDestroy()
    {
        if (landingMark != null)
        {
            Destroy(landingMark.gameObject);
        }
    }

    // ------------------------------------------------------------------ visuals

    private void Update()
    {
        if (!Ready || mode == Mode.Dead || mode == Mode.Dying)
        {
            return;
        }

        animTime += Time.deltaTime * StatusSpeed;
        if (stars.enabled)
        {
            Sprite[] frames = Frames("Stars");
            if (frames != null)
            {
                stars.sprite = frames[Mathf.FloorToInt(animTime * 10f) % frames.Length];
            }
        }

        if (landingMark.enabled)
        {
            Sprite[] frames = Frames("Landing");
            if (frames != null)
            {
                landingMark.sprite = frames[Mathf.FloorToInt(animTime * 8f) % frames.Length];
            }

            // The shadow grows as it comes down.
            float t = 1f - Mathf.Clamp01(timer / airTime);
            landingMark.transform.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, t);
        }

        Animate();
    }

    private void Animate()
    {
        string pose;
        float fps = 4f;
        Mode shown = Transitioning ? Mode.Windup : mode;
        switch (shown)
        {
            case Mode.Windup:
                pose = "Windup";
                fps = 14f;
                break;
            case Mode.Dash:
                pose = "Dash";
                fps = 12f;
                break;
            case Mode.Dizzy:
                pose = "Dizzy";
                fps = 5f;
                break;
            case Mode.Crouch:
                pose = "Crouch";
                break;
            case Mode.Air:
                pose = "Air";
                break;
            case Mode.Land:
                pose = "Land";
                break;
            case Mode.Stalk:
                pose = "Idle";
                fps = 5f;
                break;
            default:
                pose = "Idle";
                break;
        }

        Sprite[] frames = Frames((Enraged ? "TeeRexRage_" : "TeeRex_") + pose) ?? Frames("TeeRex_" + pose);
        if (frames != null)
        {
            sr.sprite = frames[Mathf.FloorToInt(animTime * fps) % frames.Length];
        }

        // Tip first along the dash (like the tees), upright otherwise; mid-leap it rides up an arc.
        bool tilted = shown == Mode.Windup && !Transitioning || shown == Mode.Dash;
        float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg + 90f;
        sr.transform.localRotation = tilted ? Quaternion.Euler(0f, 0f, angle) : Quaternion.identity;
        float lift = 0f;
        if (mode == Mode.Air)
        {
            float t = 1f - Mathf.Clamp01(timer / airTime);
            lift = Mathf.Sin(t * Mathf.PI) * leapHeight;
        }

        float shake = shown == Mode.Windup ? (Mathf.FloorToInt(animTime * 30f) % 2 == 0 ? -0.04f : 0.04f) : 0f;
        sr.transform.localPosition = new Vector3(shake, lift, 0f);
        sr.flipX = !tilted && facing < 0;
    }

    private Sprite[] Frames(string prefix)
    {
        return art != null ? art.Frames(prefix) : null;
    }
}
