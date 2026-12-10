using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using TMPro;

// CONVERSATION (talks between two or more people, e.g. LolaYardConversation, TambayConversation)
// Triggered by: a cutscene script calling Play() (TalkToLola, LolaYardEvent, TambayEncounter...).
// Does: shows each line in the dialogue box with the speaker's name, types it out with a babble
//       voice, waits for a tap, then goes to the next line. SKIP ends the whole talk.
// Triggers: On Finished when the last line is closed. Scripts can also read CurrentLine
//           (e.g. Lola hands over the bucket at a certain line).
public class Conversation : MonoBehaviour
{
    [Serializable]
    public class Line
    {
        public string speaker = "Omar";
        [Tooltip("Speaker name shown in English mode. Uses the Tagalog name if empty.")]
        public string speakerEnglish;
        [TextArea(2, 4)] public string text;
        [TextArea(2, 4)] public string english;
        public AudioClip voice;
        [Tooltip("Go to the next line by itself once typed (no tap). For a line that gets cut off.")]
        public bool autoAdvance;
        [Tooltip("Wait before this line until a script calls Resume() (to match a cutscene).")]
        public bool waitForResume;

        public string Text(Language lang)
        {
            if (lang == Language.English && !string.IsNullOrEmpty(english)) return english;
            return text;
        }

        public string Name(Language lang)
        {
            if (lang == Language.English && !string.IsNullOrEmpty(speakerEnglish)) return speakerEnglish;
            return speaker;
        }
    }

    // A speaker's babble voice: a short gibberish clip that loops while their text types
    [Serializable]
    public class SpeakerVoice
    {
        [Tooltip("Matches a line's Speaker name (not case-sensitive).")]
        public string speaker = "Omar";
        public AudioClip babble;
        [Tooltip("Typing speed for this speaker.")]
        public float charsPerSecond = 22f;
        [Tooltip("Higher (>1) or lower (<1) voice, e.g. 0.8 for Lola.")]
        [Range(0.5f, 1.5f)] public float pitch = 1f;
    }

    public List<Line> lines = new List<Line>();
    [Tooltip("Babble voice per speaker, used for lines without their own voice clip.")]
    public List<SpeakerVoice> speakerVoices = new List<SpeakerVoice>();
    [Tooltip("Typing speed for lines without a voice.")]
    public float charsPerSecond = 32f;
    [Tooltip("Pause after each sentence inside a line (seconds).")]
    public float sentencePause = 2f;
    [Range(0f, 1f)] public float voiceVolume = 1f;

    [Header("UI (the shared dialogue box)")]
    public CanvasGroup box;
    public TMP_Text nameText;
    public TMP_Text bodyText;
    public GameObject continueIndicator;
    public RectTransform skipButton;
    public TMP_Text skipLabel;
    public LocalizedText skipText = new LocalizedText("LAKTAWAN »", "SKIP »");
    public float skipDelay = 3f;

    public UnityEvent onFinished;

    public bool IsRunning { get; private set; }
    public bool IsWaiting { get; private set; }
    public int CurrentLine { get; private set; } = -1;

    AudioSource source;
    bool resumeRequested;
    bool skipRequested;
    bool forcedTap;
    float skipTimer;
    CanvasGroup skipGroup;
    Language lang;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
    }

    // ---------- Called by other scripts ----------

    public void Play()
    {
        if (!IsRunning) StartCoroutine(Run());
    }

    // Lets a "wait for resume" line continue
    public void Resume()
    {
        resumeRequested = true;
    }

    public void Skip()
    {
        if (IsRunning) skipRequested = true;
    }

    // Acts like a tap (used for testing)
    public void Tap()
    {
        forcedTap = true;
    }

    void LateUpdate()
    {
        forcedTap = false;
    }

    // ---------- The conversation ----------

    IEnumerator Run()
    {
        IsRunning = true;
        skipRequested = false;
        resumeRequested = false;
        skipTimer = 0f;
        lang = GameLanguage.Current;
        source.volume = voiceVolume;

        yield return OpenBox();

        for (int i = 0; i < lines.Count && !skipRequested; i++)
        {
            CurrentLine = i;
            Line line = lines[i];

            yield return WaitForResumeIfNeeded(line);
            if (skipRequested) break;

            yield return TypeLine(line);
            if (skipRequested) break;

            if (line.autoAdvance)
            {
                yield return new WaitForSeconds(0.15f);
                continue;
            }

            // Wait for a tap to go to the next line
            if (continueIndicator != null) continueIndicator.SetActive(true);
            yield return null;
            while (!TapPressed() && !skipRequested)
            {
                UpdateSkipButton();
                yield return null;
            }
            if (source.isPlaying) source.Stop();
        }

        yield return CloseBox();

        CurrentLine = -1;
        IsRunning = false;
        if (onFinished != null) onFinished.Invoke();
    }

    IEnumerator OpenBox()
    {
        if (skipButton != null)
        {
            skipGroup = skipButton.GetComponent<CanvasGroup>();
            if (skipGroup == null) skipGroup = skipButton.gameObject.AddComponent<CanvasGroup>();
            skipGroup.alpha = 0f;
            skipButton.gameObject.SetActive(false);
            if (skipLabel != null) skipLabel.text = skipText.Get(); // UI: English-locked
        }
        if (continueIndicator != null) continueIndicator.SetActive(false);
        bodyText.text = "";
        bodyText.maxVisibleCharacters = 0;

        box.gameObject.SetActive(true);
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            box.alpha = t / 0.25f;
            yield return null;
        }
        box.alpha = 1f;
    }

    IEnumerator CloseBox()
    {
        if (source.isPlaying) source.Stop();
        source.loop = false;
        source.pitch = 1f;
        if (skipButton != null) skipButton.gameObject.SetActive(false);
        if (continueIndicator != null) continueIndicator.SetActive(false);

        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            box.alpha = 1f - t / 0.25f;
            yield return null;
        }
        box.alpha = 0f;
        box.gameObject.SetActive(false);
    }

    IEnumerator WaitForResumeIfNeeded(Line line)
    {
        if (line.waitForResume && !resumeRequested)
        {
            IsWaiting = true;
            while (!resumeRequested && !skipRequested)
            {
                UpdateSkipButton();
                yield return null;
            }
            IsWaiting = false;
        }
        resumeRequested = false;
    }

    // Types one line out. A tap shows the whole line at once.
    IEnumerator TypeLine(Line line)
    {
        nameText.text = line.Name(lang) + ":";
        string text = line.Text(lang);
        bodyText.text = text;
        bodyText.maxVisibleCharacters = 0;
        if (continueIndicator != null) continueIndicator.SetActive(false);

        SpeakerVoice voice = line.voice == null ? VoiceFor(line.speaker) : null;
        bool babbling = false;
        float[] letterTimes = null; // when each letter appears (no voice clip)
        float typeTime;
        float speed = 0f;

        if (line.voice != null)
        {
            // Recorded voice clip: spread the letters over the clip
            typeTime = Mathf.Max(0.3f, line.voice.length * 0.92f);
            source.loop = false;
            source.pitch = 1f;
            source.clip = line.voice;
            source.Play();
        }
        else
        {
            // Babble voice (or silent): letters at a fixed speed, with pauses after sentences
            bool hasBabble = voice != null && voice.babble != null;
            speed = hasBabble ? voice.charsPerSecond : charsPerSecond;
            letterTimes = CharTimes(text, speed, line.autoAdvance ? 0f : sentencePause);
            typeTime = letterTimes.Length > 0 ? letterTimes[letterTimes.Length - 1] : 0f;

            if (hasBabble)
            {
                // Start the babble at a random spot so every line sounds a bit different
                babbling = true;
                source.loop = true;
                source.clip = voice.babble;
                source.pitch = voice.pitch;
                source.time = UnityEngine.Random.Range(0f, voice.babble.length * 0.9f);
                source.Play();
            }
        }

        float time = 0f;
        yield return null;
        while (time < typeTime && !skipRequested)
        {
            time += Time.deltaTime;

            if (letterTimes == null)
            {
                bodyText.maxVisibleCharacters = Mathf.RoundToInt(text.Length * Mathf.Clamp01(time / typeTime));
            }
            else
            {
                int shown = 0;
                while (shown < letterTimes.Length && letterTimes[shown] <= time) shown++;
                bodyText.maxVisibleCharacters = shown;

                // Babble only while letters are coming, quiet in the pause after a sentence
                if (babbling)
                {
                    bool talking = shown < letterTimes.Length && letterTimes[shown] - time <= 1.5f / Mathf.Max(1f, speed);
                    if (talking && !source.isPlaying) source.UnPause();
                    else if (!talking && source.isPlaying) source.Pause();
                }
            }

            UpdateSkipButton();
            if (TapPressed()) break; // tap = show the whole line now
            yield return null;
        }

        bodyText.maxVisibleCharacters = text.Length;
        if (babbling)
        {
            source.Stop();
            source.loop = false;
            source.pitch = 1f;
        }
    }

    // When each letter appears: one every 1/speed seconds, plus a pause after each sentence
    // (. ! ? … followed by a space), but not after the last one. Also used by VoicedDialogue.
    public static float[] CharTimes(string text, float speed, float pause)
    {
        var times = new float[text.Length];
        float step = 1f / Mathf.Max(1f, speed);
        float t = 0f;
        for (int i = 0; i < text.Length; i++)
        {
            t += step;
            times[i] = t;
            if (pause > 0f && IsSentenceEnd(text, i)) t += pause;
        }
        return times;
    }

    static bool IsSentenceEnd(string s, int i)
    {
        char c = s[i];
        if (c != '.' && c != '!' && c != '?' && c != '…') return false;

        // Skip closing quotes and brackets
        int next = i + 1;
        while (next < s.Length && (s[next] == '"' || s[next] == '”' || s[next] == '\'' || s[next] == ')')) next++;

        if (next >= s.Length) return false;              // end of the text: no pause needed
        if (!char.IsWhiteSpace(s[next])) return false;   // "..." or "1.5": not the end yet

        // Only pause if more text comes after
        for (int k = next; k < s.Length; k++)
            if (!char.IsWhiteSpace(s[k])) return true;
        return false;
    }

    SpeakerVoice VoiceFor(string speaker)
    {
        foreach (var v in speakerVoices)
            if (v != null && string.Equals(v.speaker, speaker, StringComparison.OrdinalIgnoreCase)) return v;
        return null;
    }

    // ---------- Input ----------

    // The SKIP button fades in after skipDelay seconds; tapping it (or Esc) skips
    void UpdateSkipButton()
    {
        if (skipGroup == null) return;
        skipTimer += Time.unscaledDeltaTime;
        if (skipTimer < skipDelay) return;

        if (!skipButton.gameObject.activeSelf) skipButton.gameObject.SetActive(true);
        skipGroup.alpha = Mathf.Clamp01((skipTimer - skipDelay) / 0.25f);

        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame &&
            RectTransformUtility.RectangleContainsScreenPoint(skipButton, pointer.position.ReadValue(), null))
            skipRequested = true;

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) skipRequested = true;
    }

    bool TapPressed()
    {
        if (forcedTap)
        {
            forcedTap = false;
            return true;
        }

        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame)
        {
            // A tap on the SKIP button is a skip, not "next"
            bool onSkip = skipButton != null && skipButton.gameObject.activeInHierarchy &&
                          RectTransformUtility.RectangleContainsScreenPoint(skipButton, pointer.position.ReadValue(), null);
            return !onSkip;
        }

        Keyboard kb = Keyboard.current;
        return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
    }
}
