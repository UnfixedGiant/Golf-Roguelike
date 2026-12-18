using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One combat room of a hole (created by CourseGenerator for every room that has an encounter).
///   Waiting  -> the ball rolls into the room: rake gates rise on every doorway (LOCKED IN!)
///   Fighting -> enemies spawn in waves (a dust puff marks each spot first); the next wave comes
///               when the current one is dead
///   Cleared  -> gates sink back into the turf and the room pays out (see HoleManager)
/// Strokes keep counting while locked in, which is why encounter rooms on the route raise par.
/// </summary>
public class RoomController : MonoBehaviour
{
    public enum RoomState { Waiting, Fighting, Cleared }

    /// <summary>Raised when the gates close.</summary>
    public static event Action<RoomController> OnRoomLocked;
    /// <summary>Raised when each wave starts spawning (wave number is 1-based).</summary>
    public static event Action<RoomController, int> OnWaveStarted;
    /// <summary>Raised when the last enemy of the last wave is dead and the gates open.</summary>
    public static event Action<RoomController> OnRoomCleared;

    [Header("Spawning")]
    [Tooltip("How long the dust puff shows before the enemy appears.")]
    [SerializeField] private float spawnTelegraph = 0.45f;
    [Tooltip("Pause between the room locking and the first wave.")]
    [SerializeField] private float firstWaveDelay = 0.3f;
    [Tooltip("Pause between one wave dying and the next spawning.")]
    [SerializeField] private float waveGap = 0.6f;
    [Tooltip("Enemies never spawn closer than this to the ball (relaxed if the room is too small).")]
    [SerializeField] private float minDistanceFromBall = 3f;
    [SerializeField] private float lockShake = 0.2f;

    public int Index { get; private set; }
    public RectInt Rect { get; private set; }
    /// <summary>On the shortest route from tee to cup. Side rooms are optional and pay extra.</summary>
    public bool OnRoute { get; private set; }
    public RoomState State { get; private set; } = RoomState.Waiting;
    public int WaveCount => waves != null ? waves.Length : 0;
    public int CurrentWave => waveIndex + 1;
    public int TotalEnemies { get; private set; }
    public int AliveEnemies => alive.Count;

    /// <summary>The prefab of every enemy in every wave (tees and flags).</summary>
    private GameObject[][] waves;
    private List<RakeGate> gates;
    private Ball ball;
    private Sprite[] spawnFrames;
    private Transform enemyParent;
    private System.Random rng;
    private ObstaclePlan obstacles;
    private float healthMultiplier = 1f;

    private readonly List<HealthController> alive = new List<HealthController>();
    private int waveIndex = -1;
    private bool spawning;

    public void Setup(int index, RectInt rect, bool onRoute, GameObject[][] waveEnemies,
                      List<RakeGate> doorGates, Ball player, Sprite[] spawnFx, Transform enemies, int seed,
                      ObstaclePlan obstaclePlan = null, float enemyHealthMultiplier = 1f)
    {
        healthMultiplier = enemyHealthMultiplier;
        Index = index;
        Rect = rect;
        OnRoute = onRoute;
        waves = waveEnemies;
        gates = doorGates;
        ball = player;
        spawnFrames = spawnFx;
        enemyParent = enemies;
        rng = new System.Random(seed);
        obstacles = obstaclePlan;

        TotalEnemies = 0;
        foreach (GameObject[] wave in waves)
        {
            TotalEnemies += wave.Length;
        }
    }

    private void Update()
    {
        switch (State)
        {
            case RoomState.Waiting:
                if (ball != null && !ball.IsFrozen && BallInside())
                {
                    Lock();
                }

                break;

            case RoomState.Fighting:
                if (spawning)
                {
                    break;
                }

                alive.RemoveAll(IsGone);
                if (alive.Count > 0)
                {
                    break;
                }

                if (waveIndex + 1 < waves.Length)
                {
                    StartCoroutine(SpawnWave(waveIndex + 1, waveGap));
                }
                else
                {
                    Clear();
                }

                break;
        }
    }

    /// <summary>
    /// The ball has to be a full tile inside the room (not on the doorway or the room's edge row),
    /// so a gate can never close on top of it.
    /// </summary>
    private bool BallInside()
    {
        Vector2 p = ball.transform.position;
        return p.x > Rect.xMin + 1f && p.x < Rect.xMax - 1f
            && p.y > Rect.yMin + 1f && p.y < Rect.yMax - 1f;
    }

    private static bool IsGone(HealthController enemy)
    {
        return enemy == null || enemy.IsDead || !enemy.gameObject.activeInHierarchy;
    }

    private void Lock()
    {
        State = RoomState.Fighting;

        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(true);
        }

        GameFeel.Shake(lockShake);
        OnRoomLocked?.Invoke(this);
        StartCoroutine(SpawnWave(0, firstWaveDelay));
    }

    private void Clear()
    {
        State = RoomState.Cleared;

        foreach (RakeGate gate in gates)
        {
            gate.SetClosed(false);
        }

        OnRoomCleared?.Invoke(this);
    }

    private IEnumerator SpawnWave(int index, float delay)
    {
        spawning = true;
        waveIndex = index;

        yield return new WaitForSeconds(delay);

        GameObject[] prefabs = waves[index];
        List<Vector2> points = PickSpawnPoints(prefabs.Length);
        OnWaveStarted?.Invoke(this, index + 1);

        // Telegraph: a dust puff on each spot, then the enemy pops out of it.
        foreach (Vector2 point in points)
        {
            SpriteFx.Spawn(spawnFrames, point, 12f, "Enemy", 5);
        }

        yield return new WaitForSeconds(spawnTelegraph);

        for (int i = 0; i < points.Count && i < prefabs.Length; i++)
        {
            Vector2 point = points[i];
            if (prefabs[i] == null)
            {
                continue;
            }

            GameObject enemy = Instantiate(prefabs[i], point, FacingBall(point), enemyParent);
            enemy.SetActive(true);
            HealthController health = enemy.GetComponent<HealthController>();
            if (health != null)
            {
                // Tougher bands: more HP (IncreaseMaximumHealth heals by the same amount).
                if (healthMultiplier > 1f)
                {
                    health.IncreaseMaximumHealth(health.MaximumHealth * (healthMultiplier - 1f));
                }

                alive.Add(health);
            }
        }

        spawning = false;
    }

    /// <summary>Tees move tip-first along -transform.up, so point the tip at the ball (flags stand upright).</summary>
    private Quaternion FacingBall(Vector2 point)
    {
        if (ball == null)
        {
            return Quaternion.identity;
        }

        Vector2 d = (Vector2)ball.transform.position - point;
        return Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
    }

    /// <summary>
    /// Random cells at least one tile in from the room's edges, away from the ball and spread apart,
    /// never on a tree, bumper or other solid obstacle.
    /// Constraints are relaxed step by step if a small room can't satisfy them.
    /// </summary>
    private List<Vector2> PickSpawnPoints(int count)
    {
        List<Vector2> cells = new List<Vector2>();
        for (int x = Rect.xMin + 1; x < Rect.xMax - 1; x++)
        {
            for (int y = Rect.yMin + 1; y < Rect.yMax - 1; y++)
            {
                if (obstacles != null && obstacles.IsNoSpawn(new Vector2Int(x, y)))
                {
                    continue;
                }

                cells.Add(new Vector2(x + 0.5f, y + 0.5f));
            }
        }

        // Fisher-Yates with the room's own seeded RNG.
        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }

        // The room usually locks while the ball is still rolling in, and the player keeps shooting
        // between waves, so keep clear of the whole stretch the ball has left to roll, not just
        // where it is right now.
        Vector2 ballPos = ball != null ? (Vector2)ball.transform.position : Rect.center;
        Vector2 restPos = ball != null ? ClampInside(ball.PredictRestPosition()) : ballPos;
        List<Vector2> chosen = new List<Vector2>(count);
        float[] ballDistances = { minDistanceFromBall, 2f, 0f };
        float[] spacings = { 1.5f, 1f, 0f };

        for (int pass = 0; pass < ballDistances.Length && chosen.Count < count; pass++)
        {
            foreach (Vector2 cell in cells)
            {
                if (chosen.Count >= count)
                {
                    break;
                }

                if (DistanceToSegment(cell, ballPos, restPos) < ballDistances[pass] || chosen.Contains(cell))
                {
                    continue;
                }

                bool crowded = false;
                foreach (Vector2 other in chosen)
                {
                    if (Vector2.Distance(cell, other) < spacings[pass])
                    {
                        crowded = true;
                        break;
                    }
                }

                if (!crowded)
                {
                    chosen.Add(cell);
                }
            }
        }

        return chosen;
    }

    /// <summary>The ball bounces off the room's rails, so its predicted stop never leaves the room.</summary>
    private Vector2 ClampInside(Vector2 point)
    {
        return new Vector2(Mathf.Clamp(point.x, Rect.xMin + 0.5f, Rect.xMax - 0.5f),
                           Mathf.Clamp(point.y, Rect.yMin + 0.5f, Rect.yMax - 0.5f));
    }

    private static float DistanceToSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 0.0001f)
        {
            return Vector2.Distance(point, a);
        }

        float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / lengthSq);
        return Vector2.Distance(point, a + ab * t);
    }
}
