using UnityEngine;

// MASTER VOLUME (saved setting)
// Set by: MasterVolumeSlider (main menu and in-game options).
// Does: changes AudioListener.volume, which turns every sound in the game up or down,
//       and saves it so it's the same next time. Applied automatically when the game starts.
public static class MasterVolume
{
    const string PrefKey = "MasterVolume";
    const float DefaultVolume = 1f;

    public static float Value
    {
        get { return PlayerPrefs.GetFloat(PrefKey, DefaultVolume); }
        set
        {
            float v = Mathf.Clamp01(value);
            AudioListener.volume = v;
            PlayerPrefs.SetFloat(PrefKey, v);
        }
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    // Use the saved volume from the very first scene
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplySaved()
    {
        AudioListener.volume = Value;
    }
}
