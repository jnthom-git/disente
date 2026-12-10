using UnityEngine;

// MOBILE APP SETTINGS
// Triggered by: Unity, automatically, once when the game starts (before the first scene loads).
// Does: 60 fps, screen never sleeps while playing, landscape only.
public static class MobileAppSettings
{
    public const int TargetFps = 60;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        // vSync would ignore targetFrameRate, so turn it off
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = TargetFps;

        // Keep the phone screen on while the game is open
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // Only the two landscape sides, never portrait
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.AutoRotation;
    }
}
