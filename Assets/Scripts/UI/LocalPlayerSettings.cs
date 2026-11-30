using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Connects the settings menu controls to LookSettings.
// Put this on the settings panel, so it refreshes when shown and saves when hidden.
public class LocalPlayerSettings : MonoBehaviour
{
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TMP_InputField sensitivityInput;

    private void Awake()
    {
        // Set from code so the slider can't drift out of step with the allowed range
        sensitivitySlider.wholeNumbers = false;
        sensitivitySlider.minValue = LookSettings.MinSensitivity;
        sensitivitySlider.maxValue = LookSettings.MaxSensitivity;
        sensitivityInput.contentType = TMP_InputField.ContentType.DecimalNumber;
        // Escape closes the window, and should keep what was typed rather than revert it
        sensitivityInput.restoreOriginalTextOnEscape = false;
    }

    private void OnEnable()
    {
        Refresh();
        sensitivitySlider.onValueChanged.AddListener(OnSliderChanged);
        sensitivityInput.onEndEdit.AddListener(OnInputEntered);
    }

    private void OnDisable()
    {
        sensitivitySlider.onValueChanged.RemoveListener(OnSliderChanged);
        sensitivityInput.onEndEdit.RemoveListener(OnInputEntered);

        // The window can close before the field reports a typed value, so pick it up here.
        // Unchanged text is skipped so its rounding doesn't overwrite the slider's exact value.
        if (sensitivityInput.text != LookSettings.Sensitivity.ToString("0.00")
            && float.TryParse(sensitivityInput.text, out float typed))
            LookSettings.Sensitivity = typed;

        LookSettings.Save();
    }

    private void OnSliderChanged(float value)
    {
        LookSettings.Sensitivity = value;
        Refresh();
    }

    // Fires on Enter or when the field loses focus, so half-typed numbers aren't applied
    private void OnInputEntered(string text)
    {
        if (float.TryParse(text, out float value))
            LookSettings.Sensitivity = value;

        // Also replaces invalid or out-of-range text with the value actually in use
        Refresh();
    }

    // "WithoutNotify" stops one control's update from triggering the other's event
    private void Refresh()
    {
        float value = LookSettings.Sensitivity;
        sensitivitySlider.SetValueWithoutNotify(value);
        sensitivityInput.SetTextWithoutNotify(value.ToString("0.00"));
    }
}
