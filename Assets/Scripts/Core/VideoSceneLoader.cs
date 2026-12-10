using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

// VIDEO SCENE LOADER (VideoCutscene scene)
// Triggered by: the cutscene scene starting (after PLAY on the main menu).
// Does: plays the intro video; after a few seconds shows a SKIP button.
// Triggers: when the video ends or SKIP / Space / Enter is pressed -> loads Day 1 with a fade.
public class VideoSceneLoader : MonoBehaviour
{
    [Header("Video Setup")]
    public VideoPlayer videoPlayer;
    public string nextSceneName = "Day 1";
    [Tooltip("Seconds the next scene takes to fade in from black.")]
    public float fadeInDuration = 3f;

    [Header("Skip Settings")]
    public bool allowSkip = true;
    [Tooltip("Seconds after the scene starts before the player can skip.")]
    public float skipDelay = 7f;

    [Header("Skip Button")]
    public Button skipButton;
    public TMP_Text skipLabel;
    public LocalizedText skipText = new LocalizedText("LAKTAWAN »", "SKIP »");
    public float skipFadeDuration = 0.4f;

    bool isLoading;
    bool videoStarted;
    float startTime;
    CanvasGroup skipGroup;

    void Start()
    {
        startTime = Time.unscaledTime;

        // The skip button starts hidden
        if (skipButton != null)
        {
            skipButton.onClick.AddListener(LoadNextScene);
            skipGroup = skipButton.GetComponent<CanvasGroup>();
            if (skipGroup == null) skipGroup = skipButton.gameObject.AddComponent<CanvasGroup>();
            SetSkipVisible(0f);
        }
        if (skipLabel != null) skipLabel.text = skipText.Get();

        if (videoPlayer == null) videoPlayer = GetComponent<VideoPlayer>();
        if (videoPlayer == null)
        {
            Debug.LogError("VideoSceneLoader: no VideoPlayer assigned.", this);
            return;
        }

        videoPlayer.loopPointReached += OnVideoEnd;
    }

    void OnDestroy()
    {
        if (videoPlayer != null) videoPlayer.loopPointReached -= OnVideoEnd;
    }

    void Update()
    {
        if (isLoading) return;

        CheckVideoFinished();
        if (!allowSkip || isLoading) return;

        float elapsed = Time.unscaledTime - startTime;
        if (elapsed < skipDelay) return;

        // Fade the skip button in
        if (skipGroup != null && skipGroup.alpha < 1f)
        {
            float t = skipFadeDuration > 0f ? (elapsed - skipDelay) / skipFadeDuration : 1f;
            SetSkipVisible(Mathf.Clamp01(t));
        }

        // Space or Enter also skips
        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
            LoadNextScene();
    }

    // Backup in case the "video ended" event is missed (dropped last frames)
    void CheckVideoFinished()
    {
        if (videoPlayer == null || videoPlayer.isLooping) return;

        if (videoPlayer.isPlaying)
        {
            videoStarted = true;
            return;
        }

        long lastFrame = (long)videoPlayer.frameCount - 1;
        if (videoStarted && lastFrame > 0 && videoPlayer.frame >= lastFrame - 1) LoadNextScene();
    }

    void SetSkipVisible(float alpha)
    {
        skipGroup.alpha = alpha;
        bool usable = alpha > 0.5f;
        skipGroup.interactable = usable;
        skipGroup.blocksRaycasts = usable;
    }

    void OnVideoEnd(VideoPlayer vp)
    {
        LoadNextScene();
    }

    public void LoadNextScene()
    {
        if (isLoading) return; // skip + video end could both call this
        isLoading = true;

        if (videoPlayer != null) videoPlayer.Stop();
        SceneFader.LoadSceneWithFadeIn(nextSceneName, fadeInDuration);
    }
}
