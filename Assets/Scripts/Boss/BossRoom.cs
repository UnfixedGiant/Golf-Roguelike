using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The boss arena that takes the green room's place on holes 9 and 18 (built by CourseGenerator).
///   Waiting  -> the ball rolls a full tile into the arena: rake gates rise, the camera pulls back
///   Intro    -> a dust puff, then the Golf Cart appears and revs up
///   Fighting -> until the cart is wrecked
///   Defeated -> gates open, the camera comes back in, and the cup (hidden until now) pops up
/// HoleManager listens to the static events for the banners, boss bar and rewards.
/// </summary>
public class BossRoom : MonoBehaviour
{
    public enum BossState { Waiting, Intro, Fighting, Defeated }

    public static event Action<BossRoom> OnBossLocked;
    /// <summary>The cart is on the field (BossRoom.Cart is set).</summary>
    public static event Action<BossRoom> OnBossSpawned;
    public static event Action<BossRoom, int> OnBossPhase;
    public static event Action<BossRoom> OnBossDefeated;

    [SerializeField] private float introDelay = 0.6f;
    [SerializeField] private float spawnTelegraph = 0.5f;
    [Tooltip("Camera reference resolution during the fight (shows the whole arena).")]
    [SerializeField] private Vector2Int fightResolution = new Vector2Int(384, 216);

    public RectInt Rect { get; private set; }
    public bool Hard { get; private set; }
    public BossState State { get; private set; } = BossState.Waiting;
    public GolfCart Cart { get; private set; }

    private List<RakeGate> gates;
    private Ball ball;
    private Cup cup;
    private float bossHealth;
    private GameObject teePrefab;
    private Sprite[] spawnFrames;
    private Transform propRoot;
    private ObstaclePlan obstacles;
    private float teeHealthMultiplier = 1f;

    public void Setup(RectInt rect, List<RakeGate> doorGates, Ball player, Cup hiddenCup, bool hard, float health,
                      GameObject tee, Sprite[] spawnFx, Transform props, ObstaclePlan obstaclePlan,
                      float enemyHealthMultiplier)
    {
        Rect = rect;
        gates = doorGates;
        ball = player;
        cup = hiddenCup;
        Hard = hard;
        bossHealth = health;
        teePrefab = tee;
        spawnFrames = spawnFx;
        propRoot = props;
        obstacles = obstaclePlan;
        teeHealthMultiplier = enemyHealthMultiplier;

        if (cup != null)
        {
            cup.gameObject.SetActive(false); // under the turf until the cart is beaten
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
            CameraRig.Instance.SetReferenceResolution(fightResolution.x, fightResolution.y);
            CameraRig.Instance.SetFocus(Rect.center, 0.5f);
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

        Cart = GolfCart.Create(propRoot, spawn, Rect, Hard, bossHealth, teePrefab, spawnFrames,
                               teeHealthMultiplier, obstacles);
        Cart.OnPhaseChanged += phase => OnBossPhase?.Invoke(this, phase);
        Cart.OnDefeated += HandleDefeated;
        GameFeel.Shake(0.35f);
        State = BossState.Fighting;
        OnBossSpawned?.Invoke(this);
    }

    /// <summary>The arena's far third from where the ball came in, on a free spot.</summary>
    private Vector2 SpawnPoint()
    {
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        float x = ballPos.x < Rect.center.x ? Rect.xMax - 4.5f : Rect.xMin + 4.5f;
        return new Vector2(x, Rect.center.y);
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
            }
        }
    }
}
