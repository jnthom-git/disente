using UnityEngine;

// CAMERA SENSITIVITY (saved setting)
// Set by: CameraSensitivitySlider (main menu and in-game options).
// Read by: OmarController, every frame the player swipes to look around.
// Saved in PlayerPrefs, so it stays the same after closing the game. 1 = normal speed.
public static class CameraSensitivity
{
    const string PrefKey = "CameraSensitivity";
    public const float Min = 0.25f;
    public const float Max = 2f;
    public const float Default = 1f;

    static bool loaded;
    static float savedValue;

    public static float Value
    {
        get
        {
            // Read from PlayerPrefs only once, then keep it in memory
            if (!loaded)
            {
                savedValue = Mathf.Clamp(PlayerPrefs.GetFloat(PrefKey, Default), Min, Max);
                loaded = true;
            }
            return savedValue;
        }
        set
        {
            savedValue = Mathf.Clamp(value, Min, Max);
            loaded = true;
            PlayerPrefs.SetFloat(PrefKey, savedValue);
        }
    }

    public static void Save()
    {
        PlayerPrefs.Save();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        loaded = false;
    }
}
