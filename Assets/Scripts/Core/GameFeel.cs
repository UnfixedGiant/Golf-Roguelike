using System.Collections;
using UnityEngine;

/// <summary>
/// Small "juice" helpers shared by gameplay scripts: hit-stop and screen shake.
/// Safe to call from anywhere; a hidden runner object is created on first use.
/// </summary>
public static class GameFeel
{
    private const float HitStopTimeScale = 0.05f;

    private static Runner runner;
    private static float slowScale = 1f;
    private static float slowLeft;
    private static float defaultFixedDelta = -1f;

    /// <summary>
    /// The speed time runs at when nothing is paused: 1, or less during the caddie bag's Slow-mo
    /// Swing. Menus that pause (timeScale 0) put this back when they close, not a flat 1.
    /// </summary>
    public static float BaseTimeScale => slowLeft > 0f ? slowScale : 1f;

    public static bool SlowMotionActive => slowLeft > 0f;

    /// <summary>
    /// Run the game at <paramref name="scale"/> for <paramref name="seconds"/> of real, unpaused time
    /// (menus don't use it up). Physics steps shrink with it, so motion stays smooth.
    /// </summary>
    public static void SlowMotion(float scale, float seconds)
    {
        EnsureRunner();
        slowScale = Mathf.Clamp(scale, 0.05f, 1f);
        slowLeft = Mathf.Max(slowLeft, seconds);
        runner.StartSlowMotion();
    }

    /// <summary>Back to full speed at once (the scene is reloading).</summary>
    public static void ClearSlowMotion()
    {
        slowLeft = 0f;
        RestoreFixedDelta();
    }

    private static void ApplyFixedDelta(float scale)
    {
        if (defaultFixedDelta < 0f)
        {
            defaultFixedDelta = Time.fixedDeltaTime;
        }

        Time.fixedDeltaTime = defaultFixedDelta * Mathf.Clamp(scale, 0.05f, 1f);
    }

    private static void RestoreFixedDelta()
    {
        if (defaultFixedDelta > 0f)
        {
            Time.fixedDeltaTime = defaultFixedDelta;
        }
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
                Time.timeScale = BaseTimeScale;
            }

            hitStop = null;
        }

        private Coroutine slowMotion;

        public void StartSlowMotion()
        {
            if (slowMotion == null)
            {
                slowMotion = StartCoroutine(SlowMotionRoutine());
            }
        }

        private IEnumerator SlowMotionRoutine()
        {
            while (slowLeft > 0f)
            {
                // Paused menus and hit-stops own the time scale while they last.
                if (Time.timeScale > 0f && hitStop == null)
                {
                    Time.timeScale = slowScale;
                    ApplyFixedDelta(slowScale);
                    slowLeft -= Time.unscaledDeltaTime;
                }

                yield return null;
            }

            slowLeft = 0f;
            RestoreFixedDelta();
            if (Mathf.Approximately(Time.timeScale, slowScale))
            {
                Time.timeScale = 1f;
            }

            slowMotion = null;
        }
    }
}
