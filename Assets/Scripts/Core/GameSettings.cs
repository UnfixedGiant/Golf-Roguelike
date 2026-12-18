using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Player settings (pause menu > SETTINGS), stored in PlayerPrefs and applied at startup.
/// Fullscreen and resolution are remembered by Unity itself in builds; they only take effect
/// in a build, not in the editor's Game view.
/// </summary>
public static class GameSettings
{
    private const string VolumeKey = "settings.volume";
    private const string ShakeKey = "settings.shake";
    private const string VSyncKey = "settings.vsync";

    public static readonly string[] ShakeNames = { "OFF", "LOW", "FULL" };
    private static readonly float[] ShakeScales = { 0f, 0.5f, 1f };

    /// <summary>Master volume, 0..1 (AudioListener.volume).</summary>
    public static float Volume { get; private set; } = 1f;
    /// <summary>Index into ShakeNames.</summary>
    public static int ShakeLevel { get; private set; } = 2;
    public static bool VSync { get; private set; } = true;

    /// <summary>Multiplier GameFeel applies to every screen shake.</summary>
    public static float ShakeScale => ShakeScales[Mathf.Clamp(ShakeLevel, 0, ShakeScales.Length - 1)];

    public static bool Fullscreen => Screen.fullScreenMode != FullScreenMode.Windowed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Load()
    {
        Volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 1f));
        ShakeLevel = Mathf.Clamp(PlayerPrefs.GetInt(ShakeKey, 2), 0, ShakeNames.Length - 1);
        VSync = PlayerPrefs.GetInt(VSyncKey, 1) == 1;

        AudioListener.volume = Volume;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
    }

    public static void SetVolume(float volume)
    {
        Volume = Mathf.Clamp01(Mathf.Round(volume * 10f) / 10f);
        AudioListener.volume = Volume;
        PlayerPrefs.SetFloat(VolumeKey, Volume);
        PlayerPrefs.Save();
    }

    public static void SetShakeLevel(int level)
    {
        ShakeLevel = Mathf.Clamp(level, 0, ShakeNames.Length - 1);
        PlayerPrefs.SetInt(ShakeKey, ShakeLevel);
        PlayerPrefs.Save();
    }

    public static void SetVSync(bool on)
    {
        VSync = on;
        QualitySettings.vSyncCount = on ? 1 : 0;
        PlayerPrefs.SetInt(VSyncKey, on ? 1 : 0);
        PlayerPrefs.Save();
    }

    public static void SetFullscreen(bool on)
    {
        Screen.fullScreenMode = on ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
    }

    /// <summary>The monitor's resolutions, one entry per size (refresh rates folded together), smallest first.</summary>
    public static List<Vector2Int> Resolutions()
    {
        List<Vector2Int> sizes = new List<Vector2Int>();
        foreach (Resolution r in Screen.resolutions)
        {
            Vector2Int size = new Vector2Int(r.width, r.height);
            if (!sizes.Contains(size))
            {
                sizes.Add(size);
            }
        }

        Vector2Int current = CurrentResolution;
        if (!sizes.Contains(current))
        {
            sizes.Add(current);
        }

        sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
        return sizes;
    }

    public static Vector2Int CurrentResolution => new Vector2Int(Screen.width, Screen.height);

    public static void SetResolution(Vector2Int size)
    {
        Screen.SetResolution(size.x, size.y, Screen.fullScreenMode);
    }
}
