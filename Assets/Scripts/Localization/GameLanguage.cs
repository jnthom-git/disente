using System;
using UnityEngine;

public enum Language
{
    Tagalog,
    English
}

// GAME LANGUAGE (saved setting)
// Set by: LanguageSwitch (TAGALOG / ENGLISH buttons in the options).
// Read by: dialogue only (VoicedDialogue, Conversation). UI text is English-locked (LocalizedText.Get()).
// Triggers: the Changed event, so text already on screen can switch language right away.
public static class GameLanguage
{
    const string PrefKey = "Language";
    const Language DefaultLanguage = Language.Tagalog;

    public static event Action<Language> Changed;

    public static Language Current
    {
        get { return (Language)PlayerPrefs.GetInt(PrefKey, (int)DefaultLanguage); }
        set
        {
            if (value == Current) return;
            PlayerPrefs.SetInt(PrefKey, (int)value);
            PlayerPrefs.Save();
            if (Changed != null) Changed(value);
        }
    }
}

// One piece of text in both languages (set in the Inspector).
// Get() is used by all UI (buttons, objectives, pop-ups, options, skip...) and is LOCKED TO ENGLISH:
// only dialogue follows the Tagalog/English setting (VoicedDialogue / Conversation pass the language in).
// The Tagalog text is kept so UI could be switched back later (change UiLanguage).
[Serializable]
public struct LocalizedText
{
    [TextArea(2, 5)] public string tagalog;
    [TextArea(2, 5)] public string english;

    public LocalizedText(string tagalog, string english)
    {
        this.tagalog = tagalog;
        this.english = english;
    }

    // Language for everything that isn't dialogue
    public const Language UiLanguage = Language.English;

    public string Get()
    {
        return Get(UiLanguage);
    }

    public string Get(Language language)
    {
        string text = language == Language.English ? english : tagalog;

        // If this language wasn't written yet, use the other one
        if (string.IsNullOrEmpty(text)) text = language == Language.English ? tagalog : english;
        return text;
    }

    public override string ToString()
    {
        return Get();
    }
}
