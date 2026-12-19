using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The boss arena that takes the green room's place on boss holes (built by CourseGenerator).
///   Waiting  -> the ball rolls a full tile into the arena: rake gates rise, the camera pulls back
///   Intro    -> a dust puff, then the boss (BossCatalog: the Golf Cart, Tee Rex, ...) appears
///   Fighting -> until the boss is beaten
///   Defeated -> gates open, the camera comes back in, and the cup (hidden until now) pops up
/// HoleManager listens to the static events for the banners, boss bar and rewards.
/// </summary>
public class BossRoom : MonoBehaviour
{
    public enum BossState { Waiting, Intro, Fighting, Defeated }

    public static event Action<BossRoom> OnBossLocked;
    /// <summary>The boss is on the field (BossRoom.Boss is set).</summary>
    public static event Action<BossRoom> OnBossSpawned;
    public static event Action<BossRoom, int> OnBossPhase;
    public static event Action<BossRoom> OnBossDefeated;

    [SerializeField] private float introDelay = 0.6f;
    [SerializeField] private float spawnTelegraph = 0.5f;
    [Tooltip("Camera reference resolution during the fight (shows the whole arena).")]
    [SerializeField] private Vector2Int fightResolution = new Vector2Int(384, 216);

    public RectInt Rect { get; private set; }
    public BossKind Kind => context.Kind;
    public bool Hard => context.Hard;
    /// <summary>Gold for beating it (before favors like Sponsor Deal).</summary>
    public int Gold { get; private set; }
    public BossState State { get; private set; } = BossState.Waiting;
    public BossBase Boss { get; private set; }

    private BossContext context;
    private List<RakeGate> gates;
    private Ball ball;
    private Cup cup;
    private Sprite[] spawnFrames;

    public void Setup(BossContext bossContext, List<RakeGate> doorGates, Ball player, Cup hiddenCup, int gold)
    {
        context = bossContext;
        Rect = bossContext.Arena;
        gates = doorGates;
        ball = player;
        cup = hiddenCup;
        Gold = gold;
        spawnFrames = bossContext.SpawnFrames;

        if (cup != null)
        {
            cup.gameObject.SetActive(false); // under the turf until the boss is beaten
        }
    }

    private void Update()
    {
        if (State == BossState.Waiting && ball != null && !ball.IsFrozen && BallInside())
        {
            StartCoroutine(Fight());
        }
    }

    /// <summary>A full tile in, so a gate never closes on top of the ball.</summary>
    private bool BallInside()
    {
        Vector2 p = ball.transform.position;
        return p.x > Rect.xMin + 1f && p.x < Rect.xMax - 1f && p.y > Rect.yMin + 1f && p.y < Rect.yMax - 1f;
    }

    private IEnumerator Fight()
    {
        State = BossState.Intro;
        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(true);
        }

        GameFeel.Shake(0.3f);
        if (CameraRig.Instance != null)
        {
            Vector2Int resolution = fightResolution;
            Vector2 focus = Rect.center;
            float weight = 0.5f;
            bool confined = true;
            BossCatalog.Framing(context, ref resolution, ref focus, ref weight, ref confined);
            CameraRig.Instance.SetReferenceResolution(resolution.x, resolution.y);
            CameraRig.Instance.SetFocus(focus, weight);
            CameraRig.Instance.SetConfined(confined);
        }

        OnBossLocked?.Invoke(this);
        yield return new WaitForSeconds(introDelay);

        Vector2 spawn = SpawnPoint();
        SpriteFx fx = SpriteFx.Spawn(spawnFrames, spawn, 10f, "Enemy", 5);
        if (fx != null)
        {
            fx.transform.localScale = Vector3.one * 2.5f;
        }

        yield return new WaitForSeconds(spawnTelegraph);

        Boss = BossCatalog.Create(context, spawn);
        Boss.OnPhaseChanged += phase => OnBossPhase?.Invoke(this, phase);
        Boss.OnDefeated += HandleDefeated;
        GameFeel.Shake(0.35f);
        State = BossState.Fighting;
        OnBossSpawned?.Invoke(this);
    }

    /// <summary>The arena's far third from where the ball came in, on a free spot.</summary>
    private Vector2 SpawnPoint()
    {
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        float x = ballPos.x < Rect.center.x ? Rect.xMax - 4.5f : Rect.xMin + 4.5f;
        return BossCatalog.SpawnPoint(context, new Vector2(x, Rect.center.y));
    }

    private void HandleDefeated()
    {
        State = BossState.Defeated;
        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(false);
        }

        if (CameraRig.Instance != null)
        {
            CameraRig.Instance.ResetReferenceResolution();
            CameraRig.Instance.SetFocus(null);
            CameraRig.Instance.SetConfined(true);
        }

        if (cup != null)
        {
            cup.gameObject.SetActive(true);
            SpriteFx.Spawn(spawnFrames, cup.transform.position, 12f, "Enemy", 5);
        }

        OnBossDefeated?.Invoke(this);
    }

    private void OnDestroy()
    {
        // The hole was cleared mid-fight (knocked out): leave the camera as the next hole expects it.
        if (State == BossState.Intro || State == BossState.Fighting)
        {
            if (CameraRig.Instance != null)
            {
                CameraRig.Instance.ResetReferenceResolution();
                CameraRig.Instance.SetFocus(null);
                CameraRig.Instance.SetConfined(true);
            }
        }
    }
}
