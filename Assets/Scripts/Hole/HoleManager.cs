using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Runs the hole-to-hole loop:
///   generate hole -> place ball on the tee -> count strokes -> ball holed ->
///   score vs par -> gold reward -> fade -> next hole.
/// Also announces locked rooms (LOCKED IN!, extra waves) and pays gold for clearing them;
/// side rooms off the shortest route are optional and pay a bonus.
/// Water hazards cost a stroke and some HP, then put the ball back where the shot was taken.
/// Clearing a room or sinking the ball restores some HP; running out of HP shows KNOCKED OUT
/// and restarts the run (until the Phase 5 results screen exists).
/// Holes 1-18 are the main round; 19-23 are the harder bonus holes from the README
/// (the choice screen to opt in comes with the run structure in Phase 5).
/// </summary>
[RequireComponent(typeof(CourseGenerator))]
public class HoleManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CourseGenerator generator;
    [SerializeField] private TMP_FontAsset hudFont;
    [SerializeField] private Sprite holeIcon;
    [SerializeField] private Sprite strokeIcon;
    [SerializeField] private Sprite goldIcon;

    [Header("Round")]
    [SerializeField] private int mainHoles = 18;
    [SerializeField] private int bonusHoles = 5;

    [Header("Gold Rewards")]
    [SerializeField] private int goldHoleInOne = 25;
    [SerializeField] private int goldEagleOrBetter = 15;
    [SerializeField] private int goldBirdie = 10;
    [SerializeField] private int goldPar = 6;
    [SerializeField] private int goldBogey = 3;
    [SerializeField] private int goldWorse = 1;
    [Tooltip("Bonus holes pay this much more.")]
    [SerializeField] private float bonusHoleGoldMultiplier = 2f;
    [Tooltip("Gold for clearing a locked room.")]
    [SerializeField] private int goldRoomClear = 2;
    [Tooltip("Extra gold for clearing an optional room off the shortest route.")]
    [SerializeField] private int goldSideRoomBonus = 4;

    [Header("Health")]
    [Tooltip("HP restored when a locked room is cleared.")]
    [SerializeField] private float healOnRoomClear = 10f;
    [Tooltip("HP restored when the ball is sunk.")]
    [SerializeField] private float healOnHoleSunk = 20f;
    [Tooltip("Seconds the KNOCKED OUT banner shows before the run restarts.")]
    [SerializeField] private float knockoutHold = 2.5f;

    [Header("Water Hazard")]
    [SerializeField] private int waterPenaltyStrokes = 1;
    [SerializeField] private float waterDamage = 10f;
    [Tooltip("Seconds between the splash and the ball reappearing at its last shot.")]
    [SerializeField] private float waterRespawnDelay = 0.9f;

    [Header("Transitions")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private float resultHold = 1.4f;

    private Ball ball;
    private BallVisuals ballVisuals;
    private HealthController playerHealth;
    private CourseHud hud;
    private int holeNumber;
    private bool transitioning;
    private bool knockedOut;

    public int HoleNumber => holeNumber;
    public int Par => generator.Layout != null ? generator.Layout.Par : 0;

    private void Reset()
    {
        generator = GetComponent<CourseGenerator>();
    }

    private void Awake()
    {
        if (generator == null)
        {
            generator = GetComponent<CourseGenerator>();
        }
    }

    private IEnumerator Start()
    {
        ball = FindObjectOfType<Ball>();
        if (ball == null)
        {
            Debug.LogWarning("HoleManager: no Ball in the scene.", this);
            yield break;
        }

        ballVisuals = ball.GetComponent<BallVisuals>();
        playerHealth = ball.GetComponent<HealthController>();
        hud = CourseHud.Create(hudFont, holeIcon, strokeIcon, goldIcon);
        ball.OnShot += HandleShot;
        ball.OnHazard += HandleHazard;
        if (playerHealth != null)
        {
            playerHealth.OnDeath.AddListener(HandlePlayerDeath);
        }

        RoomController.OnRoomLocked += HandleRoomLocked;
        RoomController.OnWaveStarted += HandleWaveStarted;
        RoomController.OnRoomCleared += HandleRoomCleared;

        ScreenFader.Instance.SetAlpha(1f);
        yield return BeginNextHole();
    }

    private void OnDestroy()
    {
        if (ball != null)
        {
            ball.OnShot -= HandleShot;
            ball.OnHazard -= HandleHazard;
        }

        if (playerHealth != null)
        {
            playerHealth.OnDeath.RemoveListener(HandlePlayerDeath);
        }

        RoomController.OnRoomLocked -= HandleRoomLocked;
        RoomController.OnWaveStarted -= HandleWaveStarted;
        RoomController.OnRoomCleared -= HandleRoomCleared;
    }

    private void HandleShot(Vector2 launch)
    {
        hud.SetStrokes(ball.Strokes);
    }

    // ------------------------------------------------------------------ hazards

    private void HandleHazard(SurfaceZone zone)
    {
        if (!transitioning && !knockedOut)
        {
            StartCoroutine(WaterPenalty(zone));
        }
    }

    /// <summary>Splash, +1 stroke, a little damage, then the ball reappears where it was last hit from.</summary>
    private IEnumerator WaterPenalty(SurfaceZone zone)
    {
        Vector2 splashAt = ball.Body.position;
        ball.SetFrozen(true);
        if (ballVisuals != null)
        {
            ballVisuals.PlayOneShot(null, 1f, true); // hide the ball under the splash
        }

        SpriteFx.Spawn(zone.HazardEffectFrames, splashAt, 14f, "Player", 3);
        GameFeel.Shake(0.15f);

        ball.AddStrokes(waterPenaltyStrokes);
        hud.SetStrokes(ball.Strokes);
        hud.ShowBanner("WATER!", $"+{waterPenaltyStrokes} STROKE", false, 0.8f, RoomBannerSize);
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(waterDamage); // may knock the ball out
        }

        yield return new WaitForSeconds(waterRespawnDelay);
        if (knockedOut || transitioning)
        {
            yield break;
        }

        ball.Teleport(ball.LastShotPosition);
        if (ballVisuals != null)
        {
            ballVisuals.ShowBall();
        }

        ball.SetFrozen(false);
    }

    // ------------------------------------------------------------------ rooms

    private const float RoomBannerSize = 0.65f;

    private void HandleRoomLocked(RoomController room)
    {
        string subtitle = room.WaveCount > 1
            ? $"{room.WaveCount} WAVES"
            : room.OnRoute ? "CLEAR THE ROOM" : "SIDE ROOM";
        hud.ShowBanner("LOCKED IN!", subtitle, false, 0.9f, RoomBannerSize);
    }

    private void HandleWaveStarted(RoomController room, int wave)
    {
        if (wave > 1)
        {
            hud.ShowBanner($"WAVE {wave}/{room.WaveCount}", "", false, 0.7f, RoomBannerSize);
        }
    }

    private void HandleRoomCleared(RoomController room)
    {
        int gold = goldRoomClear + (room.OnRoute ? 0 : goldSideRoomBonus);
        if (holeNumber > mainHoles)
        {
            gold = Mathf.RoundToInt(gold * bonusHoleGoldMultiplier);
        }

        RunState.AddGold(gold);
        RunState.RecordRoomCleared();
        float healed = Heal(healOnRoomClear);
        hud.ShowBanner(room.OnRoute ? "ROOM CLEAR" : "SIDE ROOM CLEAR", Reward(gold, healed), true, 1.0f, RoomBannerSize);
    }

    // ------------------------------------------------------------------ health

    private float Heal(float amount)
    {
        return playerHealth != null && !knockedOut ? playerHealth.AddHealth(amount) : 0f;
    }

    private static string Reward(int gold, float healed)
    {
        int hp = Mathf.RoundToInt(healed);
        return hp > 0 ? $"+{gold} GOLD   +{hp} HP" : $"+{gold} GOLD";
    }

    private void HandlePlayerDeath()
    {
        if (!knockedOut)
        {
            StartCoroutine(KnockOut());
        }
    }

    /// <summary>
    /// The ball ran out of HP: stop play, show the run so far, then start a fresh run.
    /// Placeholder for the end-of-run results screen that comes with the run structure (Phase 5).
    /// </summary>
    private IEnumerator KnockOut()
    {
        knockedOut = true;
        transitioning = true;
        ball.SetFrozen(true);

        string where = holeNumber <= mainHoles ? $"HOLE {holeNumber}" : $"BONUS {holeNumber - mainHoles}";
        hud.ShowBanner("KNOCKED OUT", $"{where}   {RunState.Gold} GOLD", false, knockoutHold);
        GameFeel.Shake(0.4f);

        yield return new WaitForSecondsRealtime(knockoutHold + 0.3f);
        yield return ScreenFader.Instance.FadeOut(fadeDuration);

        // A level-up card or hit-stop could have paused time on the way out.
        Time.timeScale = 1f;
        RunState.Reset();
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ------------------------------------------------------------------ hole loop

    private IEnumerator BeginNextHole()
    {
        holeNumber++;
        if (holeNumber > mainHoles + bonusHoles)
        {
            holeNumber = 1; // placeholder until the end-of-run screen (Phase 5)
        }

        ball.SetFrozen(true);
        LevelLayout layout = generator.Generate(holeNumber);
        if (layout == null)
        {
            yield break;
        }

        ball.Teleport(generator.TeePosition);
        ball.ResetStrokes();
        if (ballVisuals != null)
        {
            ballVisuals.ShowBall();
        }

        if (CameraRig.Instance != null)
        {
            CameraRig.Instance.SnapToTarget();
        }

        generator.CurrentCup.OnBallHoled += HandleHoled;
        hud.SetHole(HoleLabel(holeNumber), layout.Par);
        hud.SetStrokes(0);

        // Let the new wall colliders settle for a physics step before the ball is live.
        yield return new WaitForFixedUpdate();
        yield return ScreenFader.Instance.FadeIn(fadeDuration);
        if (knockedOut)
        {
            yield break; // the run is restarting
        }

        ball.SetFrozen(false);
        transitioning = false;

        hud.ShowBanner(HoleLabel(holeNumber), $"PAR {layout.Par}", false, 1.0f);
    }

    private void HandleHoled()
    {
        if (!transitioning && !knockedOut)
        {
            StartCoroutine(FinishHole());
        }
    }

    private IEnumerator FinishHole()
    {
        transitioning = true;

        int strokes = ball.Strokes;
        int par = Par;
        RunState.RecordHole(strokes, par);

        int gold = GoldFor(strokes, par);
        if (holeNumber > mainHoles)
        {
            gold = Mathf.RoundToInt(gold * bonusHoleGoldMultiplier);
        }

        RunState.AddGold(gold);
        float healed = Heal(healOnHoleSunk);
        hud.ShowBanner(ScoreName(strokes, par), Reward(gold, healed), strokes <= par, resultHold);

        yield return new WaitForSecondsRealtime(resultHold);
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        yield return BeginNextHole();
    }

    // ------------------------------------------------------------------ scoring

    private string HoleLabel(int hole)
    {
        return hole <= mainHoles ? $"HOLE {hole}/{mainHoles}" : $"BONUS {hole - mainHoles}/{bonusHoles}";
    }

    private int GoldFor(int strokes, int par)
    {
        if (strokes == 1) return goldHoleInOne;

        int diff = strokes - par;
        if (diff <= -2) return goldEagleOrBetter;
        if (diff == -1) return goldBirdie;
        if (diff == 0) return goldPar;
        if (diff == 1) return goldBogey;
        return goldWorse;
    }

    public static string ScoreName(int strokes, int par)
    {
        if (strokes == 1) return "HOLE IN ONE!";

        switch (strokes - par)
        {
            case -3: return "ALBATROSS!";
            case -2: return "EAGLE!";
            case -1: return "BIRDIE!";
            case 0: return "PAR";
            case 1: return "BOGEY";
            case 2: return "DOUBLE BOGEY";
            case 3: return "TRIPLE BOGEY";
            default: return strokes - par < -3 ? "CONDOR!" : $"+{strokes - par}";
        }
    }
}
