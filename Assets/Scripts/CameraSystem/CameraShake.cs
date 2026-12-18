using Cinemachine;
using UnityEngine;

/// <summary>
/// Trauma-based screen shake as a Cinemachine extension. Call GameFeel.Shake(amount) from gameplay code.
/// Shake strength is trauma squared, so small hits are subtle and big hits are punchy.
/// Uses unscaled time so it keeps moving during hit-stop.
/// </summary>
[AddComponentMenu("Golf Roguelike/Camera Shake")]
public class CameraShake : CinemachineExtension
{
    [Tooltip("Largest offset in world units at full trauma (16 px = 1 unit).")]
    [SerializeField] private float maxOffset = 0.45f;
    [Tooltip("Trauma lost per second.")]
    [SerializeField] private float traumaDecay = 1.8f;
    [SerializeField] private float frequency = 22f;

    private static float trauma;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        trauma = 0f;
    }

    public static void AddTrauma(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    private void Update()
    {
        trauma = Mathf.Max(0f, trauma - traumaDecay * Time.unscaledDeltaTime);
    }

    protected override void PostPipelineStageCallback(
        CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
    {
        if (stage != CinemachineCore.Stage.Noise || trauma <= 0f)
        {
            return;
        }

        float strength = trauma * trauma * maxOffset;
        float t = Time.unscaledTime * frequency;
        Vector3 offset = new Vector3(
            (Mathf.PerlinNoise(t, 0.37f) - 0.5f) * 2f,
            (Mathf.PerlinNoise(0.71f, t) - 0.5f) * 2f,
            0f);

        state.PositionCorrection += offset * strength;
    }
}
