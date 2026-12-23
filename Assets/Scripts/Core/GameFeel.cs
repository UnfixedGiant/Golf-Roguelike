using System.Collections;
using UnityEngine;

/// <summary>
/// Small "juice" helpers shared by gameplay scripts: hit-stop, slowed time and screen shake.
/// Safe to call from anywhere; a hidden runner object is created on first use.
/// </summary>
public static class GameFeel
{
    private const float HitStopTimeScale = 0.05f;

    private static Runner runner;

    /// <summary>
    /// The speed the game runs at when nothing has paused or stopped it: 1, or less during a Deep Breath. Whatever
    /// changes timeScale for a while sets it back to this.
    /// </summary>
    public static float NormalScale { get; private set; } = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => NormalScale = 1f;

    /// <summary>Slow the game down for some real seconds, not counting time spent paused.</summary>
    public static void SlowTime(float scale, float seconds)
    {
        EnsureRunner();
        runner.StartSlow(scale, seconds);
    }

    /// <summary>Back to full speed at once (the scene is about to change).</summary>
    public static void ResetTime()
    {
        if (runner != null)
        {
            runner.EndSlow();
        }

        Time.timeScale = 1f;
    }

    /// <summary>Briefly freeze the action (in real seconds) to sell an impact.</summary>
    public static void HitStop(float duration)
    {
        if (duration <= 0f || Time.timeScale == 0f)
        {
            return; // never fight a pause menu
        }

        EnsureRunner();
        runner.StartHitStop(duration);
    }

    /// <summary>
    /// Add camera shake. Amount is roughly world units of offset; it stacks and decays.
    /// Scaled by the player's Screen Shake setting.
    /// </summary>
    public static void Shake(float amount)
    {
        CameraShake.AddTrauma(amount * GameSettings.ShakeScale);
    }

    private static void EnsureRunner()
    {
        if (runner != null)
        {
            return;
        }

        GameObject go = new GameObject("[GameFeel]");
        go.hideFlags = HideFlags.HideInHierarchy;
        Object.DontDestroyOnLoad(go);
        runner = go.AddComponent<Runner>();
    }

    private class Runner : MonoBehaviour
    {
        private float hitStopUntil;
        private Coroutine hitStop;
        private float slowLeft;

        public void StartSlow(float scale, float seconds)
        {
            slowLeft = seconds;
            SetNormal(scale);
        }

        public void EndSlow()
        {
            slowLeft = 0f;
            SetNormal(1f);
        }

        private void SetNormal(float scale)
        {
            // Physics steps shrink with the time scale, so enemies don't move in visible jerks.
            Time.fixedDeltaTime *= scale / NormalScale;
            if (Mathf.Approximately(Time.timeScale, NormalScale))
            {
                Time.timeScale = scale; // otherwise a menu or a hit-stop has it, and puts it back to NormalScale
            }

            NormalScale = scale;
        }

        private void Update()
        {
            if (slowLeft > 0f && Time.timeScale > 0f)
            {
                slowLeft -= Time.unscaledDeltaTime;
                if (slowLeft <= 0f)
                {
                    EndSlow();
                }
            }
        }

        public void StartHitStop(float duration)
        {
            hitStopUntil = Mathf.Max(hitStopUntil, Time.unscaledTime + duration);

            if (hitStop == null)
            {
                hitStop = StartCoroutine(HitStopRoutine());
            }
        }

        private IEnumerator HitStopRoutine()
        {
            Time.timeScale = HitStopTimeScale;

            while (Time.unscaledTime < hitStopUntil)
            {
                yield return null;
            }

            // Only restore time if nothing else (e.g. the level-up menu) changed it meanwhile.
            if (Mathf.Approximately(Time.timeScale, HitStopTimeScale))
            {
                Time.timeScale = NormalScale;
            }

            hitStop = null;
        }
    }
}
