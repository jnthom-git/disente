using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using TMPro;

// VOICED DIALOGUE (one speaker's lines, e.g. ArrivalDialogue, WellIntroDialogue, YawnDialogue)
// Triggered by: Play On Start when the scene begins, or a script calling Play()
//               (cutscenes, the well, the papag...).
// Does: opens the dialogue box, types the text in "chunks" in time with a voice clip
//       (or with a looping babble voice), shows SKIP after a few seconds, waits for a tap.
//       Hides/disables the listed controls while talking and brings them back after.
// Triggers: On Finished when the box closes (e.g. sets the next objective).
public class VoicedDialogue : MonoBehaviour
{
    [Serializable]
    public class Chunk
    {
        [Tooltip("Tagalog text.")]
        [TextArea(1, 3)] public string text;
        [Tooltip("English text. Uses Tagalog if empty.")]
        [TextArea(1, 3)] public string english;
        [Tooltip("Seconds into the voice clip when this chunk starts being spoken.")]
        public float start;
        [Tooltip("Seconds into the voice clip when this chunk finishes being spoken.")]
        public float end;
        [Tooltip("Clear the box and start a new page at this chunk.")]
        public bool newPage;
        [Tooltip("Hold the voice before this chunk until a script calls Resume() (to match a cutscene).")]
        public bool waitForResume;

        public string Get(Language language)
        {
            if (language == Language.English && !string.IsNullOrEmpty(english)) return english;
            return text;
        }
    }

    [Header("Dialogue")]
    public string speakerName = "Omar";
    public AudioClip voice;
    [Range(0f, 1f)] public float voiceVolume = 1f;
    [Tooltip("Babble voice used when there is no Voice clip: a short gibberish clip that loops while the text types.")]
    public AudioClip babble;
    [Tooltip("Typing speed with the babble voice.")]
    public float charsPerSecond = 22f;
    [Tooltip("Pause between chunks with the babble voice (seconds).")]
    public float chunkGap = 2f;
    [Tooltip("Pause after a sentence inside a chunk with the babble voice (seconds).")]
    public float sentencePause = 2f;
    public List<Chunk> chunks = new List<Chunk>();
    public bool playOnStart = true;
    [Tooltip("Seconds to wait before the voice begins.")]
    public float startDelay = 0.3f;

    [Header("UI")]
    public CanvasGroup box;
    public TMP_Text nameText;
    public TMP_Text bodyText;
    public GameObject continueIndicator;
    public float boxFadeTime = 0.3f;

    [Header("Skip button")]
    [Tooltip("Button inside the box that skips the whole dialogue.")]
    public RectTransform skipButton;
    public TMP_Text skipLabel;
    public LocalizedText skipText = new LocalizedText("LAKTAWAN »", "SKIP »");
    [Tooltip("Seconds after the voice starts before the skip button pops up.")]
    public float skipDelay = 3f;

    [Header("Player controls (locked while talking)")]
    public Behaviour[] disableWhileTalking;
    public GameObject[] hideWhileTalking;
    public float controlsFadeTime = 0.35f;

    [Header("Events")]
    public UnityEvent onFinished;

    AudioSource source;
    AudioSource babbleSource;
    Language language;

    // When each chunk starts and ends this time (from the clip, or worked out from the text)
    float[] chunkStart = new float[0];
    float[] chunkEnd = new float[0];
    float[][] letterTimes; // babble mode: when each letter of a chunk appears

    bool running;
    bool skipRequested;
    bool continueRequested;
    bool resumeRequested;
    bool paused;          // holding at a "wait for resume" chunk
    int nextPauseChunk;
    int currentPage = -1;
    CanvasGroup skipGroup;

    public bool IsRunning { get { return running; } }
    public bool IsWaiting { get { return paused; } }

    bool UseBabble { get { return voice == null && babble != null; } }

    // ---------- Called by other scripts / buttons ----------

    public void Play()
    {
        if (!running) StartCoroutine(Run());
    }

    // Lets the voice go on past a "wait for resume" chunk
    public void Resume()
    {
        resumeRequested = true;
    }

    // Closes the box after the voice is done (same as a tap)
    public void Continue()
    {
        continueRequested = true;
    }

    // Skips the whole dialogue (what the SKIP button does)
    public void Skip()
    {
        if (running) skipRequested = true;
    }

    // ---------- Unity events ----------

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = voiceVolume;

        babbleSource = gameObject.AddComponent<AudioSource>();
        babbleSource.playOnAwake = false;
        babbleSource.spatialBlend = 0f;
        babbleSource.loop = true;
        babbleSource.volume = voiceVolume;

        if (box != null)
        {
            box.alpha = 0f;
            box.gameObject.SetActive(false);
        }
        if (playOnStart) SetControls(false);
    }

    void Start()
    {
        if (playOnStart) Play();
    }

    // ---------- The dialogue ----------

    IEnumerator Run()
    {
        running = true;
        SetControls(false);
        language = GameLanguage.Current;
        BuildTimeline();

        if (nameText != null) nameText.text = speakerName + ":";
        if (bodyText != null)
        {
            bodyText.text = "";
            bodyText.maxVisibleCharacters = 0;
        }
        if (continueIndicator != null) continueIndicator.SetActive(false);
        currentPage = -1;
        skipRequested = false;
        paused = false;
        resumeRequested = false;
        nextPauseChunk = FindPauseChunk(0);
        SetupSkipButton();

        if (box != null)
        {
            box.gameObject.SetActive(true);
            yield return Fade(box, 0f, 1f, boxFadeTime);
        }

        if (startDelay > 0f) yield return new WaitForSeconds(startDelay);

        yield return TypeAllChunks();

        UpdateBabble(false);
        if (skipButton != null) skipButton.gameObject.SetActive(false);

        if (skipRequested)
        {
            source.Stop();
        }
        else
        {
            // Show everything and wait for a tap to close
            UpdateText(float.MaxValue);
            if (continueIndicator != null) continueIndicator.SetActive(true);
            yield return null;
            continueRequested = false;
            while (!ContinuePressed() && !continueRequested) yield return null;
            if (continueIndicator != null) continueIndicator.SetActive(false);
        }

        if (box != null)
        {
            yield return Fade(box, 1f, 0f, boxFadeTime);
            box.gameObject.SetActive(false);
        }

        SetControls(true);
        running = false;
        if (onFinished != null) onFinished.Invoke();
    }

    // Plays the voice and types the text along with it until the end (or SKIP)
    IEnumerator TypeAllChunks()
    {
        float clipLength = voice != null ? voice.length : 0f;
        float lastChunkEnd = chunkEnd.Length > 0 ? chunkEnd[chunkEnd.Length - 1] : 0f;
        float endTime = Mathf.Max(clipLength, lastChunkEnd);

        if (voice != null)
        {
            source.clip = voice;
            source.Play();
        }

        float clock = 0f; // used when there is no voice clip
        float skipTimer = 0f;

        while (true)
        {
            // 1. What time are we at in the dialogue?
            float t;
            if (paused)
            {
                t = PauseTime(nextPauseChunk);
                if (resumeRequested)
                {
                    resumeRequested = false;
                    paused = false;
                    if (voice != null) source.UnPause();
                    nextPauseChunk = FindPauseChunk(nextPauseChunk + 1);
                }
            }
            else if (voice != null && source.isPlaying)
            {
                t = source.timeSamples / (float)voice.frequency;
            }
            else if (voice != null)
            {
                t = endTime; // the clip finished
            }
            else
            {
                clock += Time.deltaTime;
                t = clock;
            }

            // 2. Reached a chunk that waits for the cutscene? Hold here.
            if (!paused && nextPauseChunk >= 0 && t >= PauseTime(nextPauseChunk))
            {
                if (resumeRequested)
                {
                    // the cutscene already said "go"
                    resumeRequested = false;
                    nextPauseChunk = FindPauseChunk(nextPauseChunk + 1);
                }
                else
                {
                    paused = true;
                    if (voice != null) source.Pause();
                    t = PauseTime(nextPauseChunk);
                }
            }

            // 3. Show the letters for this time
            UpdateText(t);
            UpdateBabble(!paused && t < endTime && IsTypingAt(t));
            if (t >= endTime) yield break;

            // 4. SKIP button appears after the delay
            skipTimer += Time.unscaledDeltaTime;
            if (skipGroup != null && skipTimer >= skipDelay)
            {
                if (!skipGroup.gameObject.activeSelf) skipGroup.gameObject.SetActive(true);
                skipGroup.alpha = Mathf.Clamp01((skipTimer - skipDelay) / 0.25f);
                if (SkipPressed()) skipRequested = true;
            }
            if (skipRequested) yield break;

            yield return null;
        }
    }

    // Shows the right page and the right number of letters for time t
    void UpdateText(float t)
    {
        if (bodyText == null || chunks.Count == 0) return;

        // The page starts at the newest chunk that has begun, going back to its "new page" chunk
        int activeChunk = 0;
        for (int i = 0; i < chunks.Count; i++)
            if (t >= chunkStart[i]) activeChunk = i;
        int pageStart = activeChunk;
        while (pageStart > 0 && !chunks[pageStart].newPage) pageStart--;

        // New page: put all its text in the box first (so word wrapping doesn't jump while typing)
        if (pageStart != currentPage)
        {
            currentPage = pageStart;
            var sb = new StringBuilder();
            for (int i = pageStart; i < chunks.Count && (i == pageStart || !chunks[i].newPage); i++)
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(chunks[i].Get(language));
            }
            bodyText.text = sb.ToString();
            bodyText.maxVisibleCharacters = 0;
        }

        // Count how many letters should be visible
        int visible = 0;
        for (int i = pageStart; i < chunks.Count && (i == pageStart || !chunks[i].newPage); i++)
        {
            int space = i == pageStart ? 0 : 1; // the space joining chunks
            int length = chunks[i].Get(language).Length + space;

            if (t >= chunkEnd[i])
            {
                visible += length; // whole chunk shown
            }
            else if (t > chunkStart[i])
            {
                // Chunk is being typed right now
                if (letterTimes != null)
                {
                    float sinceStart = t - chunkStart[i];
                    float[] times = letterTimes[i];
                    int shown = 0;
                    while (shown < times.Length && times[shown] <= sinceStart) shown++;
                    visible += space + shown;
                }
                else
                {
                    float progress = (t - chunkStart[i]) / Mathf.Max(0.01f, chunkEnd[i] - chunkStart[i]);
                    visible += Mathf.RoundToInt(length * Mathf.Clamp01(progress));
                }
                break;
            }
            else
            {
                break;
            }
        }
        bodyText.maxVisibleCharacters = visible;
    }

    int FindPauseChunk(int from)
    {
        for (int i = Mathf.Max(0, from); i < chunks.Count; i++)
            if (chunks[i].waitForResume) return i;
        return -1;
    }

    // Where to hold: halfway through the silence before the chunk
    float PauseTime(int i)
    {
        float previousEnd = i > 0 ? chunkEnd[i - 1] : 0f;
        return Mathf.Lerp(previousEnd, chunkStart[i], 0.5f);
    }

    // Works out when each chunk starts and ends: from the clip's Start/End values,
    // or (babble voice) from how long each chunk's text is in the current language
    void BuildTimeline()
    {
        int count = chunks.Count;
        chunkStart = new float[count];
        chunkEnd = new float[count];
        letterTimes = UseBabble ? new float[count][] : null;

        float t = 0f;
        for (int i = 0; i < count; i++)
        {
            if (UseBabble)
            {
                if (i > 0) t += chunkGap;
                chunkStart[i] = t;
                float[] times = Conversation.CharTimes(chunks[i].Get(language), charsPerSecond, sentencePause);
                letterTimes[i] = times;
                if (times.Length > 0) t += times[times.Length - 1];
                chunkEnd[i] = t;
            }
            else
            {
                chunkStart[i] = chunks[i].start;
                chunkEnd[i] = chunks[i].end;
            }
        }
    }

    // True while letters are appearing (not in a gap or the pause after a sentence)
    bool IsTypingAt(float t)
    {
        for (int i = 0; i < chunkStart.Length; i++)
        {
            if (t < chunkStart[i] || t >= chunkEnd[i]) continue;
            if (letterTimes == null) return true;

            float sinceStart = t - chunkStart[i];
            float[] times = letterTimes[i];
            int next = 0;
            while (next < times.Length && times[next] <= sinceStart) next++;
            return next < times.Length && times[next] - sinceStart <= 1.5f / Mathf.Max(1f, charsPerSecond);
        }
        return false;
    }

    // The babble plays only while text is typing, and pauses in the gaps
    void UpdateBabble(bool talking)
    {
        if (!UseBabble || babbleSource == null) return;

        if (talking && !babbleSource.isPlaying)
        {
            if (babbleSource.clip != babble)
            {
                babbleSource.clip = babble;
                babbleSource.time = UnityEngine.Random.Range(0f, babble.length * 0.9f); // so lines don't all sound the same
                babbleSource.Play();
            }
            else
            {
                babbleSource.UnPause();
            }
        }
        else if (!talking && babbleSource.isPlaying)
        {
            babbleSource.Pause();
        }
    }

    // ---------- Skip / continue ----------

    void SetupSkipButton()
    {
        skipGroup = null;
        if (skipButton == null) return;
        skipGroup = skipButton.GetComponent<CanvasGroup>();
        if (skipGroup == null) skipGroup = skipButton.gameObject.AddComponent<CanvasGroup>();
        skipGroup.alpha = 0f;
        skipButton.gameObject.SetActive(false);
        if (skipLabel != null) skipLabel.text = skipText.Get(); // UI: English-locked
    }

    bool SkipPressed()
    {
        if (skipRequested) return true;

        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame &&
            RectTransformUtility.RectangleContainsScreenPoint(skipButton, pointer.position.ReadValue(), null))
            return true;

        Keyboard kb = Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
    }

    static bool ContinuePressed()
    {
        Pointer pointer = Pointer.current;
        if (pointer != null && pointer.press.wasPressedThisFrame) return true;

        Keyboard kb = Keyboard.current;
        return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
    }

    // ---------- Player controls ----------

    // on = false: disable/hide the controls. on = true: bring them back with a fade.
    void SetControls(bool on)
    {
        if (disableWhileTalking != null)
            foreach (var b in disableWhileTalking)
                if (b != null) b.enabled = on;

        if (hideWhileTalking == null) return;
        foreach (var go in hideWhileTalking)
        {
            if (go == null) continue;
            if (!on)
            {
                go.SetActive(false);
                continue;
            }
            go.SetActive(true);
            var group = go.GetComponent<CanvasGroup>();
            if (group == null) group = go.AddComponent<CanvasGroup>();
            StartCoroutine(Fade(group, 0f, 1f, controlsFadeTime));
        }
    }

    static IEnumerator Fade(CanvasGroup group, float from, float to, float time)
    {
        if (time <= 0f)
        {
            group.alpha = to;
            yield break;
        }
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / time);
            yield return null;
        }
        group.alpha = to;
    }
}
