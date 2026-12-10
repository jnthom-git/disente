using UnityEngine;
using UnityEngine.UI;
using TMPro;

// LANGUAGE SWITCH (TAGALOG | ENGLISH buttons in the options)
// Triggered by: tapping one of the two buttons.
// Triggers: GameLanguage.Current changes -> every dialogue and label switches language.
// Also colours the picked button (red) and the other one (dark).
public class LanguageSwitch : MonoBehaviour
{
    [SerializeField] Button tagalogButton;
    [SerializeField] Button englishButton;

    [Header("Colors")]
    [SerializeField] Color selectedColor = new Color(1f, 0.78f, 0.25f, 1f);
    [SerializeField] Color selectedTextColor = new Color(0.08f, 0.08f, 0.08f, 1f);
    [SerializeField] Color normalColor = new Color(0.15f, 0.15f, 0.15f, 0.85f);
    [SerializeField] Color normalTextColor = Color.white;

    void Awake()
    {
        if (tagalogButton != null) tagalogButton.onClick.AddListener(PickTagalog);
        if (englishButton != null) englishButton.onClick.AddListener(PickEnglish);
    }

    void OnEnable()
    {
        GameLanguage.Changed += Refresh;
        Refresh(GameLanguage.Current);
    }

    void OnDisable()
    {
        GameLanguage.Changed -= Refresh;
    }

    void PickTagalog()
    {
        GameLanguage.Current = Language.Tagalog;
        Refresh(Language.Tagalog);
    }

    void PickEnglish()
    {
        GameLanguage.Current = Language.English;
        Refresh(Language.English);
    }

    void Refresh(Language current)
    {
        PaintButton(tagalogButton, current == Language.Tagalog);
        PaintButton(englishButton, current == Language.English);
    }

    void PaintButton(Button button, bool selected)
    {
        if (button == null) return;

        if (button.targetGraphic != null) button.targetGraphic.color = selected ? selectedColor : normalColor;

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.color = selected ? selectedTextColor : normalTextColor;
    }
}
