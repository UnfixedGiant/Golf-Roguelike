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
/// The hole-23 finale runs two bosses at once: when one falls (OnBossDown) the other enrages
/// straight to phase 3, and the arena is Defeated once both are.
/// HoleManager listens to the static events for the banners, boss bars and rewards.
/// </summary>
public class BossRoom : MonoBehaviour
{
    public enum BossState { Waiting, Intro, Fighting, Defeated }

    public static event Action<BossRoom> OnBossLocked;
    /// <summary>The boss is on the field (BossRoom.Boss is set).</summary>
    /// <summary>The bosses are on the field (BossRoom.Bosses is filled).</summary>
    public static event Action<BossRoom> OnBossSpawned;
    public static event Action<BossRoom, BossBase, int> OnBossPhase;
    /// <summary>The finale: one boss has fallen and the others fight on (enraged: true if any of them changes phase for it).</summary>
    public static event Action<BossRoom, BossBase, bool> OnBossDown;
    /// <summary>Every boss is beaten.</summary>
    public static event Action<BossRoom> OnBossDefeated;

    [SerializeField] private float introDelay = 0.6f;
    [SerializeField] private float spawnTelegraph = 0.5f;
    [Tooltip("Camera reference resolution during the fight: 320x180 is 6x at 1080p, the same zoom as an " +
             "ordinary hole, so attacks and projectiles stay easy to see. The arena doesn't all fit: the view " +
             "follows the ball, leaning a little towards the arena's middle.")]
    [SerializeField] private Vector2Int fightResolution = new Vector2Int(320, 180);
    [Tooltip("How far (0..1) the fight camera leans from the ball towards the arena's middle.")]
    [SerializeField] private float fightFocusWeight = 0.3f;

    public RectInt Rect { get; private set; }
    public BossKind Kind => contexts[0].Kind;
    public IReadOnlyList<BossContext> Contexts => contexts;
    public bool Hard => contexts[0].Hard;
    /// <summary>The hole-23 finale (more than one boss).</summary>
    public bool Finale => contexts.Count > 1;
    /// <summary>Gold for beating it (before favors like Sponsor Deal).</summary>
    public int Gold { get; private set; }
    public BossState State { get; private set; } = BossState.Waiting;
    /// <summary>The first boss still standing (else the last to fall).</summary>
    public BossBase Boss
    {
        get
        {
            foreach (BossBase boss in bosses)
            {
                if (boss != null && !boss.IsDefeated)
                {
                    return boss;
                }
            }

            return lastDown;
        }
    }

    public IReadOnlyList<BossBase> Bosses => bosses;

    private readonly List<BossContext> contexts = new List<BossContext>();
    private readonly List<BossBase> bosses = new List<BossBase>();
    private BossBase lastDown;
    private List<RakeGate> gates;
    private Ball ball;
    private Cup cup;
    private Sprite[] spawnFrames;

    public void Setup(BossContext bossContext, List<RakeGate> doorGates, Ball player, Cup hiddenCup, int gold)
    {
        Setup(new List<BossContext> { bossContext }, doorGates, player, hiddenCup, gold);
    }

    /// <summary>One arena, one or more bosses (all with the same Arena rect).</summary>
    public void Setup(List<BossContext> bossContexts, List<RakeGate> doorGates, Ball player, Cup hiddenCup, int gold)
    {
        contexts.Clear();
        contexts.AddRange(bossContexts);
        BossContext bossContext = contexts[0];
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
            float weight = fightFocusWeight;
            bool confined = true;
            BossCatalog.Framing(contexts[0], ref resolution, ref focus, ref weight, ref confined);
            CameraRig.Instance.SetReferenceResolution(resolution.x, resolution.y);
            CameraRig.Instance.SetFocus(focus, weight);
            CameraRig.Instance.SetConfined(confined);
        }

        OnBossLocked?.Invoke(this);
        yield return new WaitForSeconds(introDelay);

        List<Vector2> spawns = new List<Vector2>();
        foreach (BossContext context in contexts)
        {
            Vector2 spawn = SpawnPoint(context, spawns);
            spawns.Add(spawn);
            SpriteFx fx = SpriteFx.Spawn(spawnFrames, spawn, 10f, "Enemy", 5);
            if (fx != null)
            {
                fx.transform.localScale = Vector3.one * 2.5f;
            }
        }

        yield return new WaitForSeconds(spawnTelegraph);

        for (int i = 0; i < contexts.Count; i++)
        {
            BossBase boss = BossCatalog.Create(contexts[i], spawns[i]);
            bosses.Add(boss);
            boss.OnPhaseChanged += phase => OnBossPhase?.Invoke(this, boss, phase);
            boss.OnDefeated += () => HandleDefeated(boss);
        }

        GameFeel.Shake(0.35f);
        State = BossState.Fighting;
        OnBossSpawned?.Invoke(this);
    }

    /// <summary>
    /// The arena's far third from where the ball came in, on a free spot. A second boss that moves
    /// about (the finale's Tee Rex beside the Gopher Queen) starts 4 tiles up or down from the first.
    /// </summary>
    private Vector2 SpawnPoint(BossContext context, List<Vector2> taken)
    {
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        float x = ballPos.x < Rect.center.x ? Rect.xMax - 4.5f : Rect.xMin + 4.5f;
        Vector2 suggested = new Vector2(x, Rect.center.y);
        foreach (Vector2 other in taken)
        {
            if ((other - suggested).sqrMagnitude < 9f)
            {
                suggested.y += other.y <= Rect.center.y ? 4f : -4f;
            }
        }

        return BossCatalog.SpawnPoint(context, suggested);
    }

    /// <summary>One boss is beaten: the others enrage, or (the last one) the arena is won.</summary>
    private void HandleDefeated(BossBase boss)
    {
        lastDown = boss;
        bool anyLeft = false;
        bool enraged = false;
        foreach (BossBase other in bosses)
        {
            if (other != null && other != boss && !other.IsDefeated)
            {
                anyLeft = true;
                enraged |= other.Enrage();
            }
        }

        if (anyLeft)
        {
            OnBossDown?.Invoke(this, boss, enraged);
            return;
        }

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
