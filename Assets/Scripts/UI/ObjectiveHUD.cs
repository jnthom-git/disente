using System.Collections;
using TMPro;
using UnityEngine;

// OBJECTIVE HUD (the OBJECTIVE box, top right)
// Triggered by: SetObjective.Apply(), cutscene scripts (WellMinigame, YawnAfterMoving...),
//               SaveRestorer when loading, through ObjectiveHUD.Show() / ObjectiveHUD.Clear().
// Does: fades the box in with the new objective (and plays a sound), or fades it out.
//       Switches language when the player changes it.
[RequireComponent(typeof(CanvasGroup))]
public class ObjectiveHUD : MonoBehaviour
{
    public static ObjectiveHUD Instance { get; private set; }

    public TMP_Text headerText;
    public TMP_Text bodyText;
    public LocalizedText header = new LocalizedText("LAYUNIN", "OBJECTIVE");
    public float fadeTime = 0.4f;
    [Tooltip("Optional sound when a new objective appears.")]
    public AudioClip newObjectiveSound;
    [Range(0f, 1f)] public float soundVolume = 1f;

    CanvasGroup group;
    LocalizedText current;
    bool hasObjective;
    Coroutine fade;

    // Objective sent while the HUD was switched off; shown when it wakes up
    static bool hasWaitingText;
    static LocalizedText waitingText;

    public bool HasObjective { get { return hasObjective; } }
    public LocalizedText Current { get { return current; } }

    // ---------- Called by other scripts ----------

    public static void Show(LocalizedText text)
    {
        if (Instance != null)
        {
            Instance.SetText(text);
        }
        else
        {
            waitingText = text;
            hasWaitingText = true;
        }
    }

    public static void Clear()
    {
        if (Instance != null) Instance.Hide();
    }

    // ---------- Unity events ----------

    void Awake()
    {
        Instance = this;
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        if (hasWaitingText)
        {
            current = waitingText;
            hasObjective = true;
            hasWaitingText = false;
            RefreshText();
            group.alpha = 1f;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnStart()
    {
        hasWaitingText = false;
        Instance = null;
    }

    void OnEnable()
    {
        GameLanguage.Changed += OnLanguageChanged;
        // If it was hidden halfway through a fade, snap to the right state
        if (group != null) group.alpha = hasObjective ? 1f : 0f;
    }

    void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void OnLanguageChanged(Language newLanguage)
    {
        if (hasObjective) RefreshText();
    }

    void RefreshText()
    {
        if (headerText != null) headerText.text = header.Get();
        if (bodyText != null) bodyText.text = current.Get();
    }

    // ---------- Showing / hiding ----------

    public void SetText(LocalizedText text)
    {
        // Same objective as now: nothing to do
        if (hasObjective && text.tagalog == current.tagalog && text.english == current.english) return;

        if (fade != null) StopCoroutine(fade);

        if (!isActiveAndEnabled)
        {
            // HUD is hidden right now (e.g. during a cutscene): just change the text
            current = text;
            hasObjective = true;
            RefreshText();
            group.alpha = 1f;
            return;
        }

        fade = StartCoroutine(SwapText(text));
    }

    public void Hide()
    {
        if (!hasObjective) return;
        hasObjective = false;
        if (fade != null) StopCoroutine(fade);

        if (!isActiveAndEnabled)
        {
            group.alpha = 0f;
            return;
        }
        fade = StartCoroutine(FadeTo(0f));
    }

    // Fade out the old text, change it, play the sound, fade back in
    IEnumerator SwapText(LocalizedText text)
    {
        if (group.alpha > 0.01f) yield return FadeTo(0f);

        current = text;
        hasObjective = true;
        RefreshText();
        PlayNewObjectiveSound();

        yield return FadeTo(1f);
        fade = null;
    }

    void PlayNewObjectiveSound()
    {
        if (newObjectiveSound == null) return;
        var go = new GameObject("Objective Sound");
        var src = go.AddComponent<AudioSource>();
        src.clip = newObjectiveSound;
        src.volume = soundVolume;
        src.spatialBlend = 0f;
        src.Play();
        Destroy(go, newObjectiveSound.length + 0.1f);
    }

    IEnumerator FadeTo(float target)
    {
        float start = group.alpha;
        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }
        group.alpha = target;
    }
}
