using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

/// <summary>
/// Runs the hole-to-hole loop:
///   generate hole -> place ball on the tee -> count strokes -> ball holed ->
///   score vs par -> gold reward -> fade -> next hole.
/// Also announces locked rooms (LOCKED IN!, extra waves) and pays gold for clearing them;
/// side rooms off the shortest route are optional and pay a bonus.
/// Water hazards cost a stroke and some HP, then put the ball back where the shot was taken.
/// Clearing a room or sinking the ball restores some HP.
/// Boss holes (every 3rd: Tee Rex and friends, the course's own on 9 and 18) end in an arena
/// (BossRoom): a boss bar, phase callouts, and a bigger reward for beating it.
///
/// Run structure: holes 1-18 are the main round. After each sunk hole the player picks one of
/// three favors (stat upgrades). After hole 18 they choose to finish or to play on for double gold,
/// for as many holes as they like: the choice comes back after every third hole (each boss). The run ends
/// with a results screen (RunSummary: the scorecard, the build and the damage per blessing): when they
/// stop, or straight away when the ball is KNOCKED OUT. The run's gold is then banked and the run added to the history
/// (SaveData), and the player goes back to the clubhouse.
///
/// Trick shots (TrickShots: multi-kills, bank shots, chip-ins...) pay gold as they happen, shown
/// in a small callout under the banner.
///
/// Rewards inside a run (RunRewards): side rooms carry a reward shown by their doorways
/// and left in the room once it's cleared; elites drop chests, which hold relics (RelicEffects); the Caddie Shack opens after every sixth
/// hole. Anything left lying around is picked up when the ball is sunk.
///
/// With no course picked yet (GameSession.InRun is false: the game just started, or a run just
/// ended) it hands over to the Clubhouse, the main menu level, instead of playing holes.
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
    [Tooltip("How many favors to choose from after each hole.")]
    [SerializeField] private int favorChoices = 3;

    [Header("Gold Rewards")]
    [SerializeField] private int goldHoleInOne = 100;
    [SerializeField] private int goldEagleOrBetter = 40;
    [SerializeField] private int goldBirdie = 25;
    [SerializeField] private int goldPar = 15;
    [SerializeField] private int goldBogey = 10;
    [SerializeField] private int goldWorse = 5;
    [Tooltip("Holes after the main round pay this much more.")]
    [SerializeField] private float bonusHoleGoldMultiplier = 2f;
    [Tooltip("Gold for clearing a locked room.")]
    [SerializeField] private int goldRoomClear = 10;
    [Tooltip("Extra gold for clearing an optional room off the shortest route.")]
    [SerializeField] private int goldSideRoomBonus = 6;
    [Tooltip("Gold for beating a Marshal before its first whistle.")]
    [SerializeField] private int goldPaceOfPlay = 3;

    [Header("Health")]
    [Tooltip("HP restored when a locked room is cleared.")]
    [SerializeField] private float healOnRoomClear = 10f;
    [Tooltip("HP restored when the ball is sunk.")]
    [SerializeField] private float healOnHoleSunk = 20f;
    [Tooltip("HP restored when a boss is beaten (its gold is set per boss hole on the CourseGenerator).")]
    [SerializeField] private float healOnBossDefeated = 30f;
    [Tooltip("Seconds the KNOCKED OUT banner shows before the results screen.")]
    [SerializeField] private float knockoutHold = 2.5f;

    [Header("Water Hazard")]
    [SerializeField] private int waterPenaltyStrokes = 1;
    [SerializeField] private float waterDamage = 10f;
    [Tooltip("Seconds between the splash and the ball reappearing at its last shot.")]
    [SerializeField] private float waterRespawnDelay = 0.9f;

    [Header("Magpie")]
    [Tooltip("A ball that sits still this long, anywhere but a boss arena, calls a Magpie.")]
    [SerializeField] private float magpieCallTime = 3f;

    [Header("Transitions")]
    [SerializeField] private float fadeDuration = 0.35f;
    [SerializeField] private float resultHold = 1.4f;

    /// <summary>The Caddie Shack opens after every sixth hole (after the last main hole only if you play on).</summary>
    private const int ShackEvery = 6;
    /// <summary>Past the main round, stopping is offered after every third hole: the boss holes.</summary>
    private const int StopEvery = 3;

    private Ball ball;
    private BallVisuals ballVisuals;
    private HealthController playerHealth;
    private bool hurtThisHole;
    private CourseHud hud;
    private ChoiceScreen screens;
    private ExperienceController experience;
    /// <summary>The Head Start upgrade: a free level (and its card pick) once the first hole is live.</summary>
    private bool headStart;
    private bool warmUp;
    private LevelUpUI levelUpUI;
    private int holeNumber;
    private bool transitioning;
    private float restingFor;
    private bool knockedOut;
    private bool mulliganLeft;
    private bool provisionalUsed;
    private readonly List<BossBar> bossBars = new List<BossBar>();
    private Minimap minimap;
    private TrickShots trickShots;
    private RunRewards rewards;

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

    private void Update()
    {
        // The run's clock for the fastest round: scaled time, so choice screens and the pause menu don't count.
        if (GameSession.InRun && holeNumber > 0 && !transitioning && !knockedOut)
        {
            RunState.AddPlayTime(Time.deltaTime);
            WatchForMagpie();
        }
    }

    /// <summary>A resting ball attracts a Magpie, one at a time, but not while a hot spring heals it, nor before the first shot of a par 3
    /// (lining up an ace takes time). Bosses punish waiting themselves.</summary>
    private void WatchForMagpie()
    {
        bool resting = ball != null && ball.IsStopped && !ball.IsFrozen && !HotSpring.IsSoaking && !(generator.IsPar3 && ball.Strokes == 0)
            && (generator.BossArena == null || !generator.BossArena.Rect.Contains(Vector2Int.FloorToInt(ball.Body.position)));
        restingFor = resting ? restingFor + Time.deltaTime : 0f;
        if (restingFor < magpieCallTime)
        {
            return;
        }

        restingFor = 0f;
        if (FindAnyObjectByType<Magpie>() == null)
        {
            generator.SummonMagpie();
        }
    }

    private IEnumerator Start()
    {
        ball = FindAnyObjectByType<Ball>();
        if (ball == null)
        {
            Debug.LogWarning("HoleManager: no Ball in the scene.", this);
            yield break;
        }

        ballVisuals = ball.GetComponent<BallVisuals>();
        playerHealth = ball.GetComponent<HealthController>();
        if (!ball.TryGetComponent(out experience))
        {
            experience = FindAnyObjectByType<ExperienceController>();
        }

        levelUpUI = FindAnyObjectByType<LevelUpUI>();
        BallCosmetics.For(ball); // the pro shop look, in the clubhouse and on the course
        hud = CourseHud.Create(hudFont, holeIcon, strokeIcon, goldIcon);
        SpaceItemHud.Create(hud, hudFont, ball); // the Space item, bottom left (clubhouse and runs)
        Inventory.Create(ball); // Tab, in the clubhouse and in runs
        screens = ChoiceScreen.Shared; // shared with the level-up cards

        if (!GameSession.InRun)
        {
            Clubhouse clubhouse = Clubhouse.Spawn();
            if (clubhouse != null)
            {
                yield return clubhouse.Run(generator, ball, hud);
                yield break;
            }

            // No clubhouse prefab: play the first course straight away.
            GameSession.StartCourse(Courses.Default);
        }

        // Minimap in the top-right corner, scorecard just below it.
        minimap = Minimap.Create(hud.transform, ball, generator);
        hud.SetScorecardTop(28f + Minimap.Height + 12f);

        RelicEffects relics = ball.gameObject.AddComponent<RelicEffects>();
        if (Relics.Locker.HasValue)
        {
            relics.Gain(Relics.Locker.Value);
        }

        RelicHud.Create(hud);
        rewards = gameObject.AddComponent<RunRewards>();
        rewards.Init(ball, playerHealth, hud, levelUpUI, hudFont, favorChoices, () => holeNumber > mainHoles);

        ball.OnShot += HandleShot;
        ball.OnHazard += HandleHazard;
        trickShots = new TrickShots(ball, experience);
        trickShots.OnTrick += HandleTrick;
        if (playerHealth != null)
        {
            playerHealth.OnDeath.AddListener(HandlePlayerDeath);
            playerHealth.OnDamaged.AddListener(HandlePlayerHurt);
        }

        // Permanent upgrades from the pro shop's upgrade board.
        headStart = MetaUpgrades.ApplyToRun(ball, playerHealth, experience);
        warmUp = MetaUpgrades.HasWarmUp;
        mulliganLeft = MetaUpgrades.HasMulligan;
        if (playerHealth != null)
        {
            playerHealth.ReviveHealth = Revive;
        }

        RoomController.OnRoomLocked += HandleRoomLocked;
        RoomController.OnWaveStarted += HandleWaveStarted;
        RoomController.OnRoomCleared += HandleRoomCleared;
        RoomController.OnEliteSpawned += HandleEliteSpawned;
        Marshal.OnSlowPlay += HandleSlowPlay;
        Marshal.OnBeatenInTime += HandlePaceOfPlay;
        BossRoom.OnBossLocked += HandleBossLocked;
        BossRoom.OnBossSpawned += HandleBossSpawned;
        BossRoom.OnBossPhase += HandleBossPhase;
        BossRoom.OnBossDown += HandleBossDown;
        BossRoom.OnBossDefeated += HandleBossDefeated;

        ScreenFader.Instance.SetAlpha(1f);
        if (BossTest.Active)
        {
            holeNumber = BossTest.FirstHole - 1; // a dev boss test starts on its boss hole
        }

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
            playerHealth.OnDamaged.RemoveListener(HandlePlayerHurt);
        }

        trickShots?.Dispose();

        RoomController.OnRoomLocked -= HandleRoomLocked;
        RoomController.OnWaveStarted -= HandleWaveStarted;
        RoomController.OnRoomCleared -= HandleRoomCleared;
        RoomController.OnEliteSpawned -= HandleEliteSpawned;
        Marshal.OnSlowPlay -= HandleSlowPlay;
        Marshal.OnBeatenInTime -= HandlePaceOfPlay;
        BossRoom.OnBossLocked -= HandleBossLocked;
        BossRoom.OnBossSpawned -= HandleBossSpawned;
        BossRoom.OnBossPhase -= HandleBossPhase;
        BossRoom.OnBossDown -= HandleBossDown;
        BossRoom.OnBossDefeated -= HandleBossDefeated;
    }

    private void HandlePlayerHurt() => hurtThisHole = true;

    private void HandleShot(Vector2 launch)
    {
        hud.SetStrokes(ball.Strokes);
    }

    private void HandleTrick(TrickShots.Result result)
    {
        if (!knockedOut)
        {
            hud.ShowCallout(result.Titles, TrickReward(result));
        }
    }

    private static string TrickReward(TrickShots.Result result)
    {
        string reward = $"+{result.Gold} GOLD";
        return result.Experience > 0 ? reward + $"   +{result.Experience} XP" : reward;
    }

    // ------------------------------------------------------------------ hazards

    private void HandleHazard(SurfaceZone zone)
    {
        if (!transitioning && !knockedOut)
        {
            StartCoroutine(WaterPenalty(zone));
        }
    }

    /// <summary>
    /// Head Start: once the first hole's banner has had a moment, call out the free level and give it.
    /// The level-up opens its card pick as usual (LevelTrigger), so the run starts at level 2.
    /// </summary>
    private IEnumerator GiveHeadStart()
    {
        yield return new WaitForSecondsRealtime(1.2f);
        if (experience == null || knockedOut)
        {
            yield break;
        }

        hud.ShowCallout("HEAD START", "LEVEL 2", 1.2f);
        experience.GainLevel();
    }

    /// <summary>The first hole ever on the Glacier: once its banner (and a Head Start's cards) are out of the way.</summary>
    private IEnumerator ShowWinterTip()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        yield return new WaitWhile(() => ChoiceScreen.AnyOpen);
        hud.ShowCallout("FIRE MELTS", "ICE ONLY SLOWS", 3f);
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
        hud.ShowBanner(zone.Kind == SurfaceZone.SurfaceKind.Chasm ? "CREVASSE!" : "WATER!", $"+{waterPenaltyStrokes} STROKE", false, 0.8f, RoomBannerSize);
        if (playerHealth != null)
        {
            playerHealth.TakeDamage(waterDamage); // may knock the ball out
        }

        yield return new WaitForSeconds(waterRespawnDelay);
        if (knockedOut || transitioning)
        {
            yield break;
        }

        ball.Teleport(ball.RespawnPosition);
        if (ballVisuals != null)
        {
            ballVisuals.ShowBall();
        }

        ball.SetFrozen(false);
    }

    // ------------------------------------------------------------------ rooms

    private const float RoomBannerSize = 0.65f;
    private const float TrophyHold = 1.8f;
    private const float StageHold = 3f;

    private void HandleRoomLocked(RoomController room)
    {
        string subtitle = room.WaveCount > 1
            ? $"{room.WaveCount} WAVES"
            : room.OnRoute ? "CLEAR THE ROOM" : "SIDE ROOM";
        if (room.SidePar > 0)
        {
            generator.Layout.Par += room.SidePar;
            hud.SetHole(HoleLabel(holeNumber), Par);
            hud.SetStrokes(ball.Strokes); // recolour against the new par
            subtitle += $"   PAR +{room.SidePar}";
        }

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
        // A side room with a reward pays that instead of the side-room gold bonus.
        bool rewarded = room.Reward != RewardKind.None;
        int gold = goldRoomClear + (room.OnRoute || rewarded ? 0 : goldSideRoomBonus);
        gold = RunState.AddGold(ForHole(gold), room.OnRoute ? GoldSource.Rooms : GoldSource.SideRooms); // after favors like Sponsor Deal
        RunState.RecordRoomCleared();
        float healed = Heal(healOnRoomClear);
        string line = Reward(gold, healed);
        if (rewarded)
        {
            RewardPickup.SpawnReward(room.Reward, room.PickupPoint(), generator.PropRoot, room);
            line += "   " + RoomRewards.ClearLine(room.Reward) + " AWAITS";
        }

        hud.ShowBanner(room.OnRoute ? "ROOM CLEAR" : "SIDE ROOM CLEAR", line, true, 1.0f, RoomBannerSize);
    }

    private void HandleEliteSpawned(RoomController room, EliteEnemy elite)
    {
        if (!knockedOut && elite != null)
        {
            hud.ShowCallout($"ELITE {elite.KindName}!", EliteEnemy.Describe(elite.Trait));
        }
    }

    /// <summary>A Marshal's ring filled.</summary>
    private void HandleSlowPlay()
    {
        if (transitioning || knockedOut)
        {
            return;
        }

        ball.AddStrokes(1);
        hud.SetStrokes(ball.Strokes);
        hud.ShowBanner("SLOW PLAY!", "+1 STROKE", false, 0.9f, RoomBannerSize);
        GameFeel.Shake(0.15f);
    }

    /// <summary>A Marshal went down before its first whistle.</summary>
    private void HandlePaceOfPlay()
    {
        RunState.RecordMarshalInTime();
        if (!knockedOut)
        {
            hud.ShowCallout("PACE OF PLAY", $"+{RunState.AddGold(goldPaceOfPlay, GoldSource.Other)} GOLD");
        }
    }

    // ------------------------------------------------------------------ boss

    private void HandleBossLocked(BossRoom room)
    {
        if (room.Finale)
        {
            // The line under the title as the gates close (the bosses themselves aren't built yet).
            string names = string.Join(" AND ", room.Contexts.Select(context => BossCatalog.NameOf(context.Kind, context.Hard)));
            hud.ShowBanner("DOUBLE TROUBLE!", names, false, 1.5f);
            return;
        }

        hud.ShowBanner("BOSS!", BossCatalog.NameOf(room.Kind, room.Hard), false, 1.3f);
    }

    private void HandleBossSpawned(BossRoom room)
    {
        ClearBossBars(false);
        // Left to right in the order they stand, so each bar sits over its boss.
        List<BossBase> bosses = room.Bosses.OrderBy(boss => boss.Position.x).ToList();
        for (int i = 0; i < bosses.Count; i++)
        {
            bossBars.Add(BossBar.Show(hudFont, bosses[i].DisplayName, bosses[i].Health, i, bosses.Count));
        }
    }

    /// <summary>Fade the boss bars out (or drop them at once).</summary>
    private void ClearBossBars(bool fade)
    {
        foreach (BossBar bar in bossBars)
        {
            if (bar == null)
            {
                continue;
            }

            if (fade)
            {
                bar.Hide();
            }
            else
            {
                Destroy(bar.gameObject);
            }
        }

        bossBars.Clear();
    }

    private void HandleBossPhase(BossRoom room, BossBase boss, int phase)
    {
        if (boss != null && boss.PhaseBanner(phase, out string title, out string subtitle))
        {
            hud.ShowBanner(title, subtitle, false, 1.0f, RoomBannerSize);
        }
    }

    /// <summary>A two-boss fight: one boss is down, the other fights on (enraged into phase 3, unless it already was).</summary>
    private void HandleBossDown(BossRoom room, BossBase boss, bool enraged)
    {
        BossBase survivor = room.Boss;
        if (survivor == null || survivor.IsDying)
        {
            return; // both are going down together: the last one's banner says it all
        }

        GameFeel.Shake(0.3f);
        string line = enraged ? $"{survivor.DisplayName} IS ENRAGED!" : $"{survivor.DisplayName} FIGHTS ON";
        hud.ShowBanner(boss.DefeatTitle, line, true, 1.2f, RoomBannerSize);
    }

    private void HandleBossDefeated(BossRoom room)
    {
        ClearBossBars(true);
        foreach (BossContext context in room.Contexts)
        {
            RunState.RecordBossBeaten(context.Kind); // achievements
        }

        int gold = room.Gold;
        gold = RunState.AddGold(gold, GoldSource.Bosses); // after favors like Sponsor Deal
        RunState.RecordRoomCleared();
        float healed = Heal(healOnBossDefeated);
        GameFeel.Shake(0.3f);
        string title = room.Finale ? "BOTH BEATEN!" : room.Boss != null ? room.Boss.DefeatTitle : "BOSS BEATEN!";
        string line = Reward(gold, healed);
        if (ball != null)
        {
            RewardPickup.SpawnChest(BossChestPoint(room), generator.PropRoot, null, true);
            line += "   A CHEST DROPS";
        }

        hud.ShowBanner(title, line + "   THE CUP IS OPEN", true, 1.8f);
    }

    /// <summary>
    /// Where an enemy boss's chest lands: a little way from the ball towards the arena's middle (pillars can
    /// stand in the middle itself), else right by the ball. Never in water (the Emperor breaks up the ice).
    /// </summary>
    private Vector2 BossChestPoint(BossRoom room)
    {
        bool Wet(Vector2 at) => generator.Obstacles.Water.Contains(Vector2Int.FloorToInt(at));
        Vector2 from = Wet(ball.Body.position) ? ball.RespawnPosition : ball.Body.position;
        Vector2 toMiddle = room.Rect.center - from;
        if (toMiddle.sqrMagnitude < 0.01f)
        {
            return from + Vector2.up;
        }

        Vector2 point = Vector2.MoveTowards(from, room.Rect.center, 1.5f);
        return AbilityUtil.HasLineOfSight(from, point) && !Wet(point) ? point : from;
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

    /// <summary>A lethal hit: the HP to get back up with, once from the Mulligan upgrade, then once from the Provisional Ball relic.</summary>
    private float Revive()
    {
        if (knockedOut)
        {
            return 0f;
        }

        string title;
        float share;
        if (mulliganLeft)
        {
            mulliganLeft = false;
            title = "MULLIGAN!";
            share = MetaUpgrades.MulliganHealth;
        }
        else if (!provisionalUsed && Relics.Has(Relic.ProvisionalBall))
        {
            provisionalUsed = true;
            title = "PROVISIONAL BALL!";
            share = Relics.ProvisionalHealth;
        }
        else
        {
            return 0f;
        }

        GameFeel.Shake(0.4f);
        hud.ShowBanner(title, "BACK ON YOUR FEET", true, 1.4f);
        return playerHealth.MaximumHealth * share;
    }

    private void HandlePlayerDeath()
    {
        if (!knockedOut)
        {
            StartCoroutine(KnockOut());
        }
    }

    /// <summary>The ball ran out of HP: stop play, then show the results screen.</summary>
    private IEnumerator KnockOut()
    {
        knockedOut = true;
        transitioning = true;
        ball.SetFrozen(true);

        string where = $"HOLE {holeNumber}";
        hud.ShowBanner("KNOCKED OUT", where, false, knockoutHold);
        GameFeel.Shake(0.4f);

        yield return new WaitForSecondsRealtime(knockoutHold + 0.3f);
        yield return EndRun("KNOCKED OUT", $"ON {where}", RunState.Ending.KnockedOut);
    }

    // ------------------------------------------------------------------ run structure

    /// <summary>
    /// Level-up cards, chests or rewards can still be open when a hole ends: pick up whatever was
    /// left lying around, then let the player finish picking first.
    /// </summary>
    private IEnumerator WaitForLevelUps()
    {
        while ((levelUpUI != null && levelUpUI.IsOpen) || (rewards != null && rewards.Busy))
        {
            yield return null;
        }

        if (rewards != null)
        {
            yield return rewards.CollectLeftovers();
        }

        while (levelUpUI != null && levelUpUI.IsOpen)
        {
            yield return null;
        }
    }

    private IEnumerator OfferFavors()
    {
        RunState.HoleScore hole = RunState.Holes[RunState.Holes.Count - 1];
        yield return rewards.FavorHand($"HOLE {hole.Hole}", $"PAR {hole.Par}   STROKES {hole.Strokes}",
                                       ScoreName(hole.Strokes, hole.Par).TrimEnd('!'));
    }

    /// <summary>After every sixth hole: the Caddie Shack.</summary>
    private IEnumerator MaybeVisitShack()
    {
        if (rewards == null || holeNumber % ShackEvery != 0)
        {
            yield break;
        }

        yield return rewards.CaddieShack(false);
    }

    /// <summary>After hole 18 and every third hole from there: finish now, or play on.</summary>
    private IEnumerator OfferPlayOn(System.Action<bool> playOn)
    {
        ChoiceScreen.Card[] cards =
        {
            new ChoiceScreen.Card("Call It A Round", "Finish now and see your scorecard", "FINISH", ChoiceScreen.Ice)
            {
                Icon = CardStyle.FindIcon("Icon_Finish"),
                Tag = "SEE YOUR SCORE",
            },
            new ChoiceScreen.Card("Play On", $"{StopEvery} more holes, harder each time\n\nGold pays x{bonusHoleGoldMultiplier:0.#}", "PLAY ON", ChoiceScreen.Gold)
            {
                Icon = CardStyle.FindIcon("Icon_Bonus"),
                Tag = "HARDER, RICHER",
            },
        };

        int picked = 0;
        yield return screens.Choose(holeNumber == mainHoles ? "ROUND COMPLETE" : $"{holeNumber} HOLES DONE", $"{ToParPhrase(RunState.ScoreToPar)}   {RunState.Gold} GOLD", cards, i => picked = i);
        playOn(picked == 1);
    }

    /// <summary>Bank the run's gold and record it, show the results screen, then go back to the clubhouse.</summary>
    private IEnumerator EndRun(string title, string subtitle, RunState.Ending ending)
    {
        bool newBest = GameSession.FinishRun(ending, experience != null ? experience.CurrentLevel : 0);
        string played = holeNumber > mainHoles ? $"{RunState.HolesPlayed}" : $"{RunState.HolesPlayed}/{mainHoles}";
        RunSummary.Info info = new RunSummary.Info
        {
            Title = title,
            Subtitle = $"{(RunState.Course != null ? RunState.Course.Title + "   " : "")}{subtitle}   {played} HOLES",
            MainHoles = mainHoles,
            LastHole = holeNumber,
            KnockoutHole = ending == RunState.Ending.KnockedOut ? holeNumber : 0,
            KnockoutPar = ending == RunState.Ending.KnockedOut ? Par : 0,
            NewBest = newBest,
            Blessings = ball != null ? ball.GetComponent<BallAbilities>() : null,
            Experience = experience,
            BallIcon = strokeIcon,
        };

        IReadOnlyList<Achievement> trophies = Achievements.EarnedThisRun;
        yield return RunSummary.Show(screens, info, trophies.Count > 0 ? "NEXT" : "BACK TO CLUBHOUSE");
        if (trophies.Count > 0)
        {
            yield return TrophyCase.ShowUnlocks(screens, trophies, "BACK TO CLUBHOUSE");
        }

        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        GameSession.ReloadScene();
    }

    /// <summary>A TROPHY callout for each achievement a sunk hole earned (they're saved already).</summary>
    private IEnumerator AnnounceTrophies(List<Achievement> earned)
    {
        foreach (Achievement achievement in earned)
        {
            string unlock = Achievements.UnlockLine(achievement);
            hud.ShowCallout($"TROPHY: {achievement.Name.ToUpperInvariant()}",
                            unlock.Length > 0 ? unlock + " NEXT RUN" : achievement.Hint.ToUpperInvariant(), TrophyHold);
            yield return new WaitForSecondsRealtime(TrophyHold + 0.25f);
        }
    }

    public static string ToParPhrase(int toPar)
    {
        if (toPar == 0) return "EVEN PAR";
        return toPar < 0 ? $"{-toPar} UNDER PAR" : $"{toPar} OVER PAR";
    }

    // ------------------------------------------------------------------ hole loop

    private IEnumerator BeginNextHole()
    {
        holeNumber++;
        RunState.CurrentHole = holeNumber;
        hurtThisHole = false;
        ball.SetFrozen(true);
        generator.SignFont = hudFont;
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

        if (minimap != null)
        {
            minimap.SetHole(layout);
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

        if (warmUp)
        {
            warmUp = false;
            yield return rewards.FavorHand("WARM-UP"); // the ball is still held, so no shot slips in
        }

        ball.SetFrozen(false);
        transitioning = false;
        if (headStart)
        {
            headStart = false;
            StartCoroutine(GiveHeadStart());
        }

        if (EnemyDifficulty.WinterBorn && !BossTest.Active && SaveData.TakeWinterTip())
        {
            StartCoroutine(ShowWinterTip());
        }

        string course = holeNumber == 1 && GameSession.ActiveCourse != null ? GameSession.ActiveCourse.Title + "   " : "";
        string holeName = generator.HoleName.Length > 0 ? generator.HoleName.ToUpperInvariant() + "   " : "";
        hud.ShowBanner(HoleLabel(holeNumber), $"{course}{holeName}PAR {layout.Par}", false, holeName.Length > 0 ? 1.4f : 1.0f);
        if (generator.IsPar3)
        {
            hud.ShowCallout("ONE SHOT CAN MAKE IT", $"HOLE IN ONE PAYS {ForHole(goldHoleInOne)} GOLD", 2.5f);
        }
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
        RunState.RecordHole(holeNumber, strokes, par, generator.BossArena != null);
        if (!hurtThisHole)
        {
            RunState.RecordCleanHole(); // achievements: Guardian
        }

        if (holeNumber == mainHoles)
        {
            RunState.RecordRoundComplete();
        }

        UnlockStage opened = UnlockStages.HoleSunk(holeNumber); // saved now, told below

        TrickShots.Result sinkTricks = trickShots.Sink(generator.CurrentCup.transform.position);

        int gold = ForHole(GoldFor(strokes, par));

        // Blessings that act on sinking, and the Eagle Eye relic's gold.
        BallAbilities abilities = ball.GetComponent<BallAbilities>();
        SinkBonus bonus = abilities != null ? abilities.NotifyHoleSunk(strokes, par) : default;
        bonus.Gold += Relics.SinkGold(strokes, par);

        gold = RunState.AddGold(gold + bonus.Gold, GoldSource.Holes); // after favors like Sponsor Deal
        float healed = Heal(healOnHoleSunk + MetaUpgrades.HoleHealBonus + bonus.Heal); // Tough Love
        hud.ShowBanner(ScoreName(strokes, par), Reward(gold, healed), strokes <= par, resultHold);
        if (sinkTricks.Tricks.Count > 0)
        {
            hud.ShowCallout(sinkTricks.Titles, TrickReward(sinkTricks), resultHold);
        }
        else if (bonus.Gold > 0)
        {
            hud.ShowCallout("EAGLE EYE", $"+{bonus.Gold} GOLD FOR {par - strokes} UNDER", resultHold);
        }

        yield return new WaitForSecondsRealtime(resultHold);
        yield return AnnounceTrophies(Achievements.CheckDuringRun());
        if (opened != null)
        {
            hud.ShowCallout(opened.Title, opened.Line, StageHold);
            yield return new WaitForSecondsRealtime(StageHold + 0.25f);
        }

        yield return WaitForLevelUps();

        if (holeNumber >= mainHoles && (holeNumber - mainHoles) % StopEvery == 0)
        {
            bool playOn = false;
            yield return OfferPlayOn(choice => playOn = choice);
            if (!playOn)
            {
                bool extra = holeNumber > mainHoles;
                yield return EndRun(extra ? "RUN COMPLETE" : "ROUND COMPLETE", ToParPhrase(RunState.ScoreToPar),
                                    extra ? RunState.Ending.BonusFinished : RunState.Ending.Finished);
                yield break;
            }
        }

        if (holeNumber == mainHoles / 2 && rewards != null)
        {
            yield return rewards.ClubFitting();
        }

        yield return OfferFavors();
        yield return MaybeVisitShack();
        yield return ScreenFader.Instance.FadeOut(fadeDuration);
        yield return BeginNextHole();
    }

    // ------------------------------------------------------------------ scoring

    private string HoleLabel(int hole)
    {
        return hole <= mainHoles ? $"HOLE {hole}/{mainHoles}" : $"HOLE {hole}";
    }

    /// <summary>Gold as this hole pays it: more after the main round.</summary>
    private int ForHole(int gold) => holeNumber > mainHoles ? Mathf.RoundToInt(gold * bonusHoleGoldMultiplier) : gold;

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
