using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Makes the run's relics (RunState.Relics) work, on the ball. Added by HoleManager at the start of a run.
/// It follows the current shot (wall bounces, enemies hit, launch speed) and gives PlayerDamage the relics'
/// share of a ball hit. Caddie items (Bump, Stop) aren't shots, so they carry on with the last one.
/// Critical hits run through here too, relics or not. Provisional Ball and Eagle Eye's gold are in HoleManager.
/// </summary>
[DefaultExecutionOrder(100)] // reads the ball's velocity after everything else has pushed it for this step
public class RelicEffects : MonoBehaviour
{
    /// <summary>Slower than this into the wall is rolling along it, not a bounce (Physics2D doesn't bounce it either).</summary>
    private const float MinBounceSpeed = 1f;
    private const float PracticeSpeed = 10f;
    private const float PracticeSpread = 25f;
    private const float PracticeLifetime = 1.2f;
    private const float ForePointBlank = 0.7f; // enemies this close are caught whatever their angle
    private const float LethalDamage = 1000000f;

    /// <summary>The run's one, or null outside a run.</summary>
    public static RelicEffects Active { get; private set; }

    private Ball ball;
    private HealthController health;
    private readonly List<HealthController> caught = new List<HealthController>();

    // The current shot.
    private bool shotActive;
    private float launchSpeed;
    private int bounces;
    private int followed;
    private bool manualUsed;
    private bool bucketUsed;
    private bool quick;
    private bool fromSand;
    private bool sweet;

    private Vector2 incoming;  // the ball's velocity going into this physics step
    private bool bounced;      // a wall bounce waiting for the next step (see FixedUpdate)
    private float bounceSpeed;

    private bool wasReady;
    private float readyAt;
    private float nextFore;
    private bool covered;      // Headcover: no hit taken yet in this fight
    private int coinHole;
    private int coins;
    private SpriteRenderer aura;

    private static Sprite[] Art(string prefix) => HudArt.Default != null ? HudArt.Default.Frames(prefix) : null;

    private void Awake()
    {
        Active = this;
        ball = GetComponent<Ball>();
        health = GetComponent<HealthController>();
        ball.OnShot += HandleShot;
        ball.OnStopped += HandleStopped;
        ball.OnTeleported += HandleTeleported;
        PlayerDamage.BallKilled += HandleBallKill;
        RoomController.OnRoomLocked += HandleRoomLocked;
        RoomController.OnRoomCleared += HandleRoomCleared;
        BossRoom.OnBossLocked += HandleBossLocked;
        BossRoom.OnBossDefeated += HandleBossDefeated;
    }

    private void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }

        ball.OnShot -= HandleShot;
        ball.OnStopped -= HandleStopped;
        ball.OnTeleported -= HandleTeleported;
        PlayerDamage.BallKilled -= HandleBallKill;
        RoomController.OnRoomLocked -= HandleRoomLocked;
        RoomController.OnRoomCleared -= HandleRoomCleared;
        BossRoom.OnBossLocked -= HandleBossLocked;
        BossRoom.OnBossDefeated -= HandleBossDefeated;
        if (aura != null)
        {
            Destroy(aura.gameObject);
        }
    }

    /// <summary>Take a relic, and apply the ones that change something once and for all.</summary>
    public void Gain(Relic relic)
    {
        if (!RunState.AddRelic(relic))
        {
            return;
        }

        switch (relic)
        {
            case Relic.CrackedDriver:
                health.SetMaximumHealth(health.MaximumHealth - Relics.DriverHealthCost, false);
                break;

            case Relic.BunkerBuster:
                ball.IgnoresSand = true;
                break;

            case Relic.SecondCaddie:
                ball.SpaceCooldown = Relics.CaddieCooldown;
                break;

            case Relic.EagleEye:
                if (TryGetComponent(out AimPreview line))
                {
                    line.Bounces = 1;
                    line.LengthMultiplier = Relics.EagleLineLength;
                }

                break;

            case Relic.SweetSpot:
                if (TryGetComponent(out AimPreview dots))
                {
                    dots.SweetSpotPower = Ball.FullPower;
                }

                break;
        }
    }

    // ------------------------------------------------------------------ the shot

    private void HandleShot(Vector2 launch)
    {
        ClearShot();
        shotActive = true;
        launchSpeed = launch.magnitude;
        quick = !wasReady || Time.time - readyAt <= Relics.QuickSeconds;
        wasReady = false;
        fromSand = ball.OnSand;
        sweet = Relics.Has(Relic.SweetSpot) && ball.LastShotPower01 >= Ball.FullPower;

        if (Relics.Has(Relic.Fore) && launch.sqrMagnitude > 0.0001f && Time.time >= nextFore)
        {
            nextFore = Time.time + Relics.ForeCooldown;
            ShoutFore(launch.normalized);
        }
    }

    private void HandleStopped() => sweet = false;

    /// <summary>A new hole or a water respawn ends the shot; a rabbit warren or a Magpie doesn't.</summary>
    private void HandleTeleported(Vector2 from, Vector2 to)
    {
        if (!ball.IsWarping)
        {
            ClearShot();
        }
    }

    private void ClearShot()
    {
        shotActive = false;
        launchSpeed = 0f;
        bounces = 0;
        followed = 0;
        manualUsed = false;
        bucketUsed = false;
        quick = false;
        fromSand = false;
        sweet = false;
        bounced = false;
    }

    private void Update()
    {
        bool ready = ball.IsReady && !ball.IsFrozen;
        if (ready && !wasReady)
        {
            readyAt = Time.time;
        }

        wasReady = ready;
    }

    // ------------------------------------------------------------------ wall bounces

    private void OnCollisionEnter2D(Collision2D coll)
    {
        if (!shotActive || !coll.gameObject.CompareTag("Wall")
            || Mathf.Abs(Vector2.Dot(incoming, coll.GetContact(0).normal)) < MinBounceSpeed)
        {
            return;
        }

        bounces++;
        bounced = true;
        bounceSpeed = incoming.magnitude;
    }

    private void FixedUpdate()
    {
        // A step late, so a bumper's kick or a blessing set off by the same bounce has had its say.
        if (bounced)
        {
            bounced = false;
            ApplyBounce();
        }

        incoming = ball.Body.velocity;
    }

    private void ApplyBounce()
    {
        Vector2 velocity = ball.Body.velocity;
        float speed = velocity.magnitude;
        if (speed < 0.1f)
        {
            return; // stopped dead since (the Stop item)
        }

        Vector2 direction = velocity / speed;
        if (Relics.Has(Relic.RangeBucket) && !bucketUsed)
        {
            bucketUsed = true;
            ThrowPracticeBalls(direction);
        }

        // Only ever faster: a bumper may have kicked it harder than this.
        float target = speed;
        if (Relics.Has(Relic.SolidCore))
        {
            target = Mathf.Max(target, bounceSpeed);
        }

        if (Relics.Has(Relic.SpringLoadedCore) && bounces <= Relics.SpringBounces)
        {
            target = Mathf.Max(target, Mathf.Min(bounceSpeed * Relics.SpringBoost, launchSpeed * Relics.SpeedCap));
        }

        float turn = 0f;
        if (Relics.Has(Relic.HomingDimples))
        {
            HealthController nearest = AbilityUtil.NearestEnemy(ball.Body.position, Relics.HomingRange, null, true);
            if (nearest != null)
            {
                Vector2 to = (Vector2)nearest.transform.position - ball.Body.position;
                turn = Mathf.Clamp(Vector2.SignedAngle(direction, to), -Relics.HomingDegrees, Relics.HomingDegrees);
            }
        }

        if (target > speed || turn != 0f)
        {
            ball.Redirect(Quaternion.Euler(0f, 0f, turn) * direction * target);
        }
    }

    private void ThrowPracticeBalls(Vector2 direction)
    {
        for (int i = 0; i < Relics.BucketBalls; i++)
        {
            float angle = Mathf.Lerp(-PracticeSpread, PracticeSpread, i / (Relics.BucketBalls - 1f));
            StraightProjectile shot = BlessingProjectile.Spawn<StraightProjectile>(ball.Body.position, Art("PracticeBall"))
                .Launch(Quaternion.Euler(0f, 0f, angle) * direction * PracticeSpeed);
            shot.Damage = Relics.BucketDamage;
            shot.Pierce = 1;
            shot.Bounces = 1;
            shot.Lifetime = PracticeLifetime;
            shot.ImpactFrames = Art("HitSpark-Sheet_");
            shot.HitEffect = enemy => RunState.RecordDamage(null, Relics.BucketDamage);
        }
    }

    // ------------------------------------------------------------------ ball hits

    /// <summary>What the relics multiply a ball hit by right now. Their bonuses add up. Asking changes nothing.</summary>
    public float BallDamageMultiplier
    {
        get
        {
            float bonus = 0f;
            if (Relics.Has(Relic.BankStatement))
            {
                bonus += Relics.BankDamagePerBounce * Mathf.Min(bounces, Relics.BankMaxBounces);
            }

            if (Relics.Has(Relic.DownTheMiddle) && shotActive && bounces == 0)
            {
                bonus += Relics.MiddleDamage;
            }

            if (Relics.Has(Relic.CrackedDriver))
            {
                bonus += Relics.DriverDamage;
            }

            if (Relics.Has(Relic.QuickDraw) && quick)
            {
                bonus += Relics.QuickDamage;
            }

            if (Relics.Has(Relic.BunkerBuster) && fromSand)
            {
                bonus += Relics.BunkerDamage;
            }

            if (sweet)
            {
                bonus += Relics.SweetDamage;
            }

            return 1f + bonus;
        }
    }

    private bool ManualReady => Relics.Has(Relic.TrickShotManual) && !manualUsed && bounces >= Relics.ManualBounces;

    /// <summary>Is a ball hit landing now critical? Uses nothing up: call HandleBallHit once it has landed.</summary>
    public bool RollBallCrit() => ManualReady || RollCrit();

    /// <summary>The HP below which a ball hit finishes <paramref name="enemy"/> off (Closing Putt), or 0.</summary>
    public static float FinishBelow(HealthController enemy)
    {
        return Relics.Has(Relic.ClosingPutt) && enemy.GetComponent<BossBase>() == null
            ? enemy.MaximumHealth * Relics.FinishShare
            : 0f;
    }

    /// <summary>Closing Putt: finish off an enemy the ball's hit has left weak enough.</summary>
    public static void Finish(HealthController enemy)
    {
        if (!enemy.IsDead && enemy.CurrentHealth < FinishBelow(enemy))
        {
            enemy.TakeDamage(LethalDamage, true); // past the invincibility the hit itself just started
        }
    }

    /// <summary>The ball's own hit landed: use up what it used and speed the ball up.</summary>
    public void HandleBallHit(Vector2 point)
    {
        if (bounces >= Relics.ManualBounces)
        {
            manualUsed = true;
        }

        if (sweet)
        {
            sweet = false;
            AbilityUtil.SpawnSized(Art("SweetStrike-Sheet_"), point, 2f, 20f);
            GameFeel.Shake(0.25f);
            GameFeel.HitStop(0.08f);
        }

        if (Relics.Has(Relic.FollowThrough) && followed < Relics.FollowHits)
        {
            Vector2 velocity = ball.Body.velocity;
            float speed = velocity.magnitude;
            float target = Mathf.Min(speed * Relics.FollowBoost, launchSpeed * Relics.SpeedCap);
            if (target > speed && ball.Redirect(velocity / speed * target))
            {
                followed++;
            }
        }
    }

    private void HandleBallKill(HealthController enemy)
    {
        if (!Relics.Has(Relic.CoinOpBall))
        {
            return;
        }

        if (coinHole != RunState.CurrentHole)
        {
            coinHole = RunState.CurrentHole;
            coins = 0;
        }

        if (coins < Relics.CoinsPerHole)
        {
            coins++;
            RunState.AddGold(1);
        }
    }

    // ------------------------------------------------------------------ critical hits

    /// <summary>Roll for a critical hit. Roll once per hit; it deals Relics.CritMultiplier times the damage.</summary>
    public static bool RollCrit() => Random.value < Relics.CritChance;

    /// <summary>
    /// A critical hit landed on <paramref name="target"/>, which had <paramref name="healthBefore"/> HP: show it,
    /// and maybe strike again (Double Eagle). <paramref name="source"/> is the blessing that hit, or null for the ball.
    /// </summary>
    public static void CritLanded(HealthController target, float healthBefore, AbilityDefinition source)
    {
        Vector2 at = target.transform.position;
        SpriteFx.Spawn(Art("CritSpark"), at, 20f, AbilityUtil.FxSortingLayer, 6);
        SpriteFx pop = SpriteFx.Spawn(Art("CritPop"), at + Vector2.up * 0.7f, 14f, AbilityUtil.FxSortingLayer, 8);
        if (pop != null)
        {
            pop.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
        }

        if (Active != null && !target.IsDead && Relics.Has(Relic.DoubleEagle) && Random.value < Relics.EchoChance)
        {
            // The damage before the target's own multipliers, which the second strike goes through again.
            float dealt = healthBefore - target.CurrentHealth;
            float scale = target.DamageTakenMultiplier * target.DifficultyMultiplier;
            Active.StartCoroutine(Active.StrikeAgain(target, scale > 0f ? dealt / scale : dealt, source));
        }
    }

    private IEnumerator StrikeAgain(HealthController target, float damage, AbilityDefinition source)
    {
        yield return new WaitForSeconds(Relics.EchoDelay);
        if (target == null)
        {
            yield break;
        }

        float before = target.CurrentHealth;
        if (!target.TakeDamage(damage, true))
        {
            yield break;
        }

        AbilityUtil.RecordDamage(source, target, before);
        SpriteFx.Spawn(Art("CritSpark"), target.transform.position, 20f, AbilityUtil.FxSortingLayer, 6);
        GameFeel.Shake(0.15f);
        if (source == null)
        {
            PlayerDamage.ReportBallKill(target);
        }
        else
        {
            AbilityUtil.ReportIfKilled(target);
        }
    }

    // ------------------------------------------------------------------ Headcover

    private void HandleRoomLocked(RoomController room) => Cover();
    private void HandleBossLocked(BossRoom room) => Cover();
    private void HandleRoomCleared(RoomController room) => covered = false;
    private void HandleBossDefeated(BossRoom room) => covered = false;

    private void Cover()
    {
        covered = true;
        health.DamageFilters.Remove(SoftenHit);
        health.DamageFilters.Add(SoftenHit); // last, so a hit Halo Ward blocks doesn't use it up
    }

    private float SoftenHit(float damage)
    {
        if (!covered)
        {
            return damage;
        }

        covered = false;
        return Relics.Has(Relic.Headcover) ? damage * Relics.HeadcoverDamageTaken : damage;
    }

    // ------------------------------------------------------------------ Fore!

    /// <summary>A shout down the line of the shot. Bosses take the damage but aren't stunned.</summary>
    private void ShoutFore(Vector2 aim)
    {
        Vector2 origin = ball.Body.position;
        Sprite[] waveFrames = Art("ForeWave-Sheet_");
        SpriteFx wave = SpriteFx.Spawn(waveFrames, origin, 16f, AbilityUtil.FxSortingLayer, 2);
        if (wave != null)
        {
            wave.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg);
            wave.transform.localScale = Vector3.one * (Relics.ForeRange / waveFrames[0].bounds.size.x);
        }

        SpriteFx.Spawn(Art("ForeShout-Sheet_"), origin + Vector2.up * 0.9f, 12f, AbilityUtil.FxSortingLayer, 8);
        GameFeel.Shake(0.08f);

        // Copied: a kill can run code (XP, room clear, blessings) that queries enemies again.
        caught.Clear();
        foreach (HealthController enemy in AbilityUtil.EnemiesInRadius(origin, Relics.ForeRange, null, true))
        {
            Vector2 to = (Vector2)enemy.transform.position - origin;
            if (to.magnitude <= ForePointBlank || Vector2.Angle(aim, to) <= Relics.ForeCone * 0.5f)
            {
                caught.Add(enemy);
            }
        }

        foreach (HealthController enemy in caught)
        {
            float before = enemy.CurrentHealth;
            if (AbilityUtil.Damage(enemy, Relics.ForeDamage, Art("HitSpark-Sheet_")))
            {
                AbilityUtil.RecordDamage(null, enemy, before);
            }

            if (!enemy.IsDead && enemy.GetComponent<BossBase>() == null)
            {
                EnemyStatus.Of(enemy).Daze(Relics.ForeStun);
            }
        }
    }

    // ------------------------------------------------------------------ Sweet Spot's ring

    private void LateUpdate()
    {
        bool show = sweet && !ball.IsFrozen;
        if (aura == null)
        {
            if (!show)
            {
                return;
            }

            // Its own object, so the ball's squash never bends the ring.
            aura = new GameObject("Sweet Spot Aura").AddComponent<SpriteRenderer>();
            aura.transform.localScale = Vector3.one * BlessingProjectile.ArtScale;
            aura.sortingLayerName = AbilityUtil.FxSortingLayer;
        }

        aura.enabled = show;
        Sprite[] frames = show ? Art("SweetAura-Sheet_") : null;
        if (frames != null)
        {
            aura.sprite = frames[Mathf.FloorToInt(Time.time * 12f) % frames.Length];
            aura.transform.position = transform.position;
        }
    }
}
