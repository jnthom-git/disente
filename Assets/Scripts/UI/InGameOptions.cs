using UnityEngine;
using UnityEngine.UI;

// IN-GAME OPTIONS (OptionsUI in Day 1 / Day 2)
// Triggered by: the ||| button (top left) opens it, BACK closes it.
// Does when opening: takes a screenshot for the save slots, pauses the game, stops Omar,
//                    and remembers if saving is allowed (not allowed during cutscenes).
// Triggers: SaveSlotsUI inside the panel uses CanSave, PlayClick and player.
public class InGameOptions : MonoBehaviour
{
    public Button optionsButton;
    public GameObject panel;
    public Button backButton;
    public OmarController player;
    public AudioClip clickSound;
    [Range(0f, 1f)] public float clickVolume = 1f;

    public bool IsOpen { get { return panel != null && panel.activeSelf; } }

    // False if a cutscene or dialogue was playing when the options opened
    public bool CanSave { get; private set; }

    float timeScaleBefore = 1f;
    bool playerWasEnabled;
    AudioSource clickSource;

    void Awake()
    {
        if (panel != null) panel.SetActive(false);

        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
        clickSource.ignoreListenerPause = true;

        if (optionsButton != null) optionsButton.onClick.AddListener(Open);
        if (backButton != null) backButton.onClick.AddListener(Close);
    }

    void OnEnable()
    {
        // Touches on the ||| button shouldn't also turn the camera
        if (optionsButton != null) OmarController.TouchBlockers.Add((RectTransform)optionsButton.transform);
    }

    void OnDisable()
    {
        if (optionsButton != null) OmarController.TouchBlockers.Remove((RectTransform)optionsButton.transform);
        if (IsOpen) Close();
    }

    public void Open()
    {
        if (IsOpen || panel == null) return;
        PlayClick();

        // Picture for the save slot (what the camera sees right now, without the UI)
        if (player != null && player.cameraTransform != null)
            SaveSystem.LastShot = SaveSystem.CaptureShot(player.cameraTransform.GetComponent<Camera>());

        // Pause the game
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;

        // Saving is only allowed if Omar was walking around freely
        playerWasEnabled = player != null && player.enabled;
        CanSave = playerWasEnabled && !player.lookLocked && player.speedMultiplier >= 0.999f;

        if (player != null) player.enabled = false;
        panel.SetActive(true);
    }

    public void Close()
    {
        if (!IsOpen) return;
        PlayClick();
        panel.SetActive(false);

        // Unpause and give control back
        Time.timeScale = timeScaleBefore <= 0f ? 1f : timeScaleBefore;
        if (player != null && playerWasEnabled) player.enabled = true;
    }

    public void PlayClick()
    {
        if (clickSound != null && clickSource != null) clickSource.PlayOneShot(clickSound, clickVolume);
    }
}
