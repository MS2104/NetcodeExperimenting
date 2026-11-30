using UnityEngine;
using UnityEngine.UI;

// Opens and closes the settings panel from the main menu's settings button.
// Put this on an object that stays active (the Canvas), not on the panel itself.
public class ManageSettingsPanel : MonoBehaviour
{
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button settingsButton;

    private void Start()
    {
        settingsButton.onClick.AddListener(TogglePanel);
        settingsPanel.SetActive(false);
    }

    // Hiding the panel makes LocalPlayerSettings save
    private void TogglePanel()
    {
        settingsPanel.SetActive(!settingsPanel.activeSelf);
    }
}
