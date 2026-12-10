using UnityEngine;
using UnityEngine.UI;

// MASTER VOLUME SLIDER (VOLUME slider in the options)
// Triggered by: the player dragging the slider.
// Triggers: MasterVolume.Value changes -> every sound gets louder or quieter.
// Saves the value when the options panel closes.
[RequireComponent(typeof(Slider))]
public class MasterVolumeSlider : MonoBehaviour
{
    [Tooltip("Optional label that shows the volume as a percentage.")]
    [SerializeField] TMPro.TMP_Text valueLabel;

    Slider slider;

    void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
    }

    void OnEnable()
    {
        slider.SetValueWithoutNotify(MasterVolume.Value);
        UpdateLabel(slider.value);
        slider.onValueChanged.AddListener(OnSliderMoved);
    }

    void OnDisable()
    {
        slider.onValueChanged.RemoveListener(OnSliderMoved);
        MasterVolume.Save();
    }

    void OnSliderMoved(float value)
    {
        MasterVolume.Value = value;
        UpdateLabel(value);
    }

    void UpdateLabel(float value)
    {
        if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
