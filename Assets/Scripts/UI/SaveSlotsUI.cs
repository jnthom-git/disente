using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// SAVE SLOTS UI (SaveLoadGroup in the in-game options, LoadSlots on the main menu)
// Triggered by: the options panel opening (OnEnable), the SAVE / LOAD tabs, the 4 slots, Yes / No.
// SAVE mode: tap a slot -> saves there (asks "Overwrite?" first if the slot is used).
// LOAD mode: tap a used slot -> asks "Are you sure?" -> Yes -> SaveSystem.LoadSlot() loads that save.
// Load Only (main menu): no SAVE tab, always in LOAD mode.
public class SaveSlotsUI : MonoBehaviour
{
    [System.Serializable]
    public class Slot
    {
        public Button button;
        public RawImage picture;
        public TMP_Text emptyText;
        public GameObject infoBar;
        public TMP_Text infoText;
    }

    public InGameOptions options;
    [Tooltip("Main menu: only loading (no SAVE tab, starts in load mode, works without the in-game options).")]
    public bool loadOnly;
    [Tooltip("Click sound used when there is no InGameOptions (e.g. on the main menu).")]
    public AudioSource clickAudio;
    public AudioClip clickClip;
    public Button saveTab;
    public Button loadTab;
    public Slot[] slots = new Slot[SaveSystem.SlotCount];

    [Header("Confirm pop-up")]
    public GameObject confirmWindow;
    public TMP_Text confirmText;
    public Button yesButton;
    public Button noButton;
    public TMP_Text yesLabel;
    public TMP_Text noLabel;

    [Header("Message")]
    public TMP_Text toast;

    [Header("Tab colours")]
    public Color selectedColor = new Color(0.5f, 0f, 0f, 1f);
    public Color selectedTextColor = new Color(0.08f, 0.08f, 0.08f, 1f);
    public Color normalColor = new Color(0f, 0f, 0f, 0f);
    public Color normalTextColor = Color.white;

    [Header("Text")]
    public LocalizedText saveTabText = new LocalizedText("SAVE", "SAVE");
    public LocalizedText loadTabText = new LocalizedText("LOAD", "LOAD");
    public LocalizedText emptyLabel = new LocalizedText("Walang laman", "Empty");
    public LocalizedText overwriteQuestion = new LocalizedText("I-overwrite ang kasalukuyang save?", "Overwrite current save?");
    public LocalizedText loadQuestion = new LocalizedText("Sigurado ka bang ilo-load ang save na ito?", "Are you sure to load this saved progress?");
    public LocalizedText yesText = new LocalizedText("Oo", "Yes");
    public LocalizedText noText = new LocalizedText("Hindi", "No");
    public LocalizedText savedMessage = new LocalizedText("Na-save!", "Saved!");
    public LocalizedText cantSaveMessage = new LocalizedText("Hindi makakapag-save ngayon", "Can't save right now");
    public LocalizedText dayLabel = new LocalizedText("Ika-{0} Araw", "Day {0}");

    bool loadMode;
    int waitingSlot = -1; // the slot the Yes/No pop-up is asking about
    Coroutine toastRoutine;
    Texture2D[] pictures = new Texture2D[SaveSystem.SlotCount];

    void Awake()
    {
        if (saveTab != null) saveTab.onClick.AddListener(OnSaveTab);
        if (loadTab != null) loadTab.onClick.AddListener(OnLoadTab);

        for (int i = 0; i < slots.Length; i++)
        {
            int slotNumber = i; // each button needs its own copy of the number
            if (slots[i] != null && slots[i].button != null)
                slots[i].button.onClick.AddListener(() => OnSlotTapped(slotNumber));
        }

        if (yesButton != null) yesButton.onClick.AddListener(OnYes);
        if (noButton != null) noButton.onClick.AddListener(CloseConfirm);
    }

    void OnEnable()
    {
        GameLanguage.Changed += OnLanguageChanged;
        loadMode = loadOnly;
        CloseConfirm();
        if (toast != null) toast.gameObject.SetActive(false);
        RefreshAll();
    }

    void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
    }

    void OnLanguageChanged(Language newLanguage)
    {
        RefreshAll();
    }

    void Click()
    {
        if (options != null) options.PlayClick();
        else if (clickAudio != null && clickClip != null) clickAudio.PlayOneShot(clickClip);
    }

    void OnSaveTab()
    {
        Click();
        loadMode = loadOnly; // on the main menu it stays in LOAD mode
        CloseConfirm();
        RefreshAll();
    }

    void OnLoadTab()
    {
        Click();
        loadMode = true;
        CloseConfirm();
        RefreshAll();
    }

    void RefreshAll()
    {
        if (saveTab != null) saveTab.gameObject.SetActive(!loadOnly);
        if (loadTab != null) loadTab.gameObject.SetActive(!loadOnly);
        PaintTab(saveTab, saveTabText, !loadMode);
        PaintTab(loadTab, loadTabText, loadMode);

        for (int i = 0; i < slots.Length; i++) RefreshSlot(i);

        if (yesLabel != null) yesLabel.text = yesText.Get();
        if (noLabel != null) noLabel.text = noText.Get();
    }

    void PaintTab(Button tab, LocalizedText text, bool selected)
    {
        if (tab == null) return;
        if (tab.targetGraphic != null) tab.targetGraphic.color = selected ? selectedColor : normalColor;

        TMP_Text label = tab.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = text.Get();
            label.color = selected ? selectedTextColor : normalTextColor;
        }
    }

    // Shows the screenshot + "Day 1  Nov 12, 5:48 PM" for a used slot, or "Empty"
    void RefreshSlot(int i)
    {
        Slot slot = slots[i];
        if (slot == null) return;

        SaveData data = SaveSystem.Read(i);
        bool used = data != null;

        // Load the slot's picture (free the old one first)
        if (pictures[i] != null)
        {
            Destroy(pictures[i]);
            pictures[i] = null;
        }
        if (used) pictures[i] = SaveSystem.ReadShot(i);

        if (slot.picture != null)
        {
            slot.picture.texture = pictures[i];
            slot.picture.gameObject.SetActive(used && pictures[i] != null);
        }

        if (slot.emptyText != null)
        {
            slot.emptyText.gameObject.SetActive(!used);
            slot.emptyText.text = emptyLabel.Get();
        }

        if (slot.infoBar != null) slot.infoBar.SetActive(used);
        if (slot.infoText != null && used)
        {
            string text = "";
            if (data.day > 0) text = string.Format(dayLabel.Get(), data.day);
            if (data.SavedTime != System.DateTime.MinValue) text += "   " + data.SavedTime.ToString("MMM d, h:mm tt");
            slot.infoText.text = text;
        }

        // In LOAD mode, empty slots can't be tapped
        if (slot.button != null) slot.button.interactable = !loadMode || used;
    }

    void OnSlotTapped(int i)
    {
        Click();
        bool used = SaveSystem.Exists(i);

        if (loadMode)
        {
            if (used) AskConfirm(i, loadQuestion.Get());
            return;
        }

        // SAVE mode
        if (options != null && !options.CanSave)
        {
            ShowToast(cantSaveMessage.Get());
            return;
        }
        if (used) AskConfirm(i, overwriteQuestion.Get());
        else SaveInto(i);
    }

    void AskConfirm(int slot, string question)
    {
        waitingSlot = slot;
        if (confirmText != null) confirmText.text = question;
        if (confirmWindow != null) confirmWindow.SetActive(true);
    }

    // "No" (or switching tabs) closes the pop-up
    void CloseConfirm()
    {
        if (confirmWindow != null && confirmWindow.activeSelf && waitingSlot >= 0) Click();
        waitingSlot = -1;
        if (confirmWindow != null) confirmWindow.SetActive(false);
    }

    void OnYes()
    {
        int slot = waitingSlot;
        Click();
        waitingSlot = -1;
        if (confirmWindow != null) confirmWindow.SetActive(false);
        if (slot < 0) return;

        if (loadMode) SaveSystem.LoadSlot(slot); // loads the saved day
        else SaveInto(slot);
    }

    void SaveInto(int slot)
    {
        OmarController player = options != null ? options.player : null;
        SaveData data = SaveSystem.Capture(player);
        SaveSystem.Write(slot, data, SaveSystem.LastShot);
        RefreshSlot(slot);
        ShowToast(savedMessage.Get());
    }

    void ShowToast(string message)
    {
        if (toast == null) return;
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine(message));
    }

    // "Saved!" message: shows for 1.4 s, then fades out (works while the game is paused)
    IEnumerator ToastRoutine(string message)
    {
        toast.text = message;
        toast.gameObject.SetActive(true);
        toast.alpha = 1f;
        yield return new WaitForSecondsRealtime(1.4f);

        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            toast.alpha = 1f - t / 0.4f;
            yield return null;
        }
        toast.gameObject.SetActive(false);
    }
}
