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
                Time.timeScale = 1f;
            }

            hitStop = null;
        }
    }
}
