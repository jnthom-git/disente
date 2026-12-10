using UnityEngine;
using UnityEngine.UI;

// CAMERA SENSITIVITY SLIDER (CAMERA SENSITIVITY slider in the options)
// Triggered by: the player dragging the slider (25% - 200%, 100% = normal).
// Triggers: CameraSensitivity.Value changes -> OmarController turns the camera faster or slower.
// Saves the value when the options panel closes.
[RequireComponent(typeof(Slider))]
public class CameraSensitivitySlider : MonoBehaviour
{
    [Tooltip("Optional label that shows the sensitivity as a percentage.")]
    [SerializeField] TMPro.TMP_Text valueLabel;

    Slider slider;

    void Awake()
    {
        slider = GetComponent<Slider>();
        slider.minValue = CameraSensitivity.Min;
        slider.maxValue = CameraSensitivity.Max;
        slider.wholeNumbers = false;
    }

    void OnEnable()
    {
        slider.SetValueWithoutNotify(CameraSensitivity.Value);
        UpdateLabel(slider.value);
        slider.onValueChanged.AddListener(OnSliderMoved);
    }

    void OnDisable()
    {
        slider.onValueChanged.RemoveListener(OnSliderMoved);
        CameraSensitivity.Save();
    }

    void OnSliderMoved(float value)
    {
        CameraSensitivity.Value = value;
        UpdateLabel(value);
    }

    void UpdateLabel(float value)
    {
        if (valueLabel != null) valueLabel.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
