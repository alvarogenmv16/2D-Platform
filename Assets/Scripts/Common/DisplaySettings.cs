using System;
using UnityEngine;

// Fullscreen / windowed, chosen from the pause menu (DisplayModeButton)
// and remembered between sessions (PlayerPrefs).
//
//   DisplaySettings.Toggle();           // switch mode
//   DisplaySettings.IsFullscreen        // current (or just requested) mode
//   DisplaySettings.Label               // "Screen: Fullscreen" / "Screen: Windowed"
//
// Fullscreen = borderless window at the monitor's resolution (the build's
// default, Player Settings > Fullscreen Window). Windowed = the biggest
// 16:9 size that fits comfortably on the monitor.
//
// Only does anything in a build: the Editor's Game view ignores it.
public static class DisplaySettings
{
    private const string PrefKey = "Display.Fullscreen";

    // Windowed sizes to try, biggest first. The first one that fits within
    // MaxScreenFraction of the monitor wins.
    private static readonly Vector2Int[] WindowSizes =
    {
        new Vector2Int(1920, 1080),
        new Vector2Int(1600, 900),
        new Vector2Int(1280, 720),
        new Vector2Int(960, 540),
    };
    private const float MaxScreenFraction = 0.85f;

    public static event Action<bool> OnChanged;

    // Screen.fullScreen only changes on the next frame (or later) after
    // SetResolution, so right after a switch it still reports the old mode.
    // Until it catches up, IsFullscreen answers with what was requested.
    private static bool requested;
    private static float requestedAt = -1f;
    private const float RequestGrace = 0.5f; // seconds, unscaled (works while paused)

    public static bool IsFullscreen
    {
        get
        {
            if (requestedAt >= 0f && Time.unscaledTime - requestedAt < RequestGrace) return requested;
            // Also follows Alt+Enter, which changes the mode by itself.
            return Screen.fullScreen;
        }
    }

    public static string Label => IsFullscreen ? "Screen: Fullscreen" : "Screen: Windowed";

    // No domain reload when entering Play Mode in this project: start clean.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        requestedAt = -1f;
        OnChanged = null;
    }

    // Re-apply the player's choice at startup.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplySaved()
    {
        if (Application.isEditor || !PlayerPrefs.HasKey(PrefKey)) return;

        bool fullscreen = PlayerPrefs.GetInt(PrefKey) == 1;
        if (fullscreen != Screen.fullScreen) Set(fullscreen, save: false);
    }

    public static void Toggle() => Set(!IsFullscreen);

    public static void Set(bool fullscreen, bool save = true)
    {
        if (fullscreen)
        {
            Resolution native = Screen.currentResolution;
            Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
        }
        else
        {
            Vector2Int size = WindowedSize();
            Screen.SetResolution(size.x, size.y, FullScreenMode.Windowed);
        }

        requested = fullscreen;
        requestedAt = Time.unscaledTime;

        if (save)
        {
            PlayerPrefs.SetInt(PrefKey, fullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        OnChanged?.Invoke(fullscreen);
    }

    private static Vector2Int WindowedSize()
    {
        // The monitor's real size, not the current window's.
        int monitorWidth = Display.main.systemWidth;
        int monitorHeight = Display.main.systemHeight;

        foreach (Vector2Int size in WindowSizes)
        {
            if (size.x <= monitorWidth * MaxScreenFraction && size.y <= monitorHeight * MaxScreenFraction)
            {
                return size;
            }
        }
        return WindowSizes[WindowSizes.Length - 1];
    }
}
