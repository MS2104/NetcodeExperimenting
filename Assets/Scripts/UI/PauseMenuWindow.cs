using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Controls the pause menu and the settings window. Only one of these should exist,
// on an object that stays active (the Canvas), not on either of the windows.
public class PauseMenuWindow : MonoBehaviour
{
    [SerializeField] private Transform pauseMenuObj;
    [SerializeField] private Transform settingsMenuObj;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button continueButton;

    private InputAction cancelAction;

    // Read by local input scripts. Static is fine because pausing only affects this client.
    // Stays true while the settings window is open.
    public static bool IsPaused { get; private set; }

    private void Start()
    {
        cancelAction = InputSystem.actions.FindAction("Cancel");
        settingsButton.onClick.AddListener(OpenSettings);
        continueButton.onClick.AddListener(Resume);

        pauseMenuObj.gameObject.SetActive(false);
        settingsMenuObj.gameObject.SetActive(false);
        IsPaused = false;
    }

    private void Update()
    {
        // WasPressedThisFrame is true only on the frame the key goes down; IsPressed stays true while held
        if (!cancelAction.WasPressedThisFrame())
            return;

        // Escape steps back one level: settings -> pause menu -> game
        if (settingsMenuObj.gameObject.activeSelf)
            CloseSettings();
        else
            SetPaused(!IsPaused);
    }

    private void Resume()
    {
        SetPaused(false);
    }

    private void OpenSettings()
    {
        pauseMenuObj.gameObject.SetActive(false);
        settingsMenuObj.gameObject.SetActive(true);
        SelectFirstIn(settingsMenuObj);
    }

    // Hiding the window makes LocalPlayerSettings save
    private void CloseSettings()
    {
        settingsMenuObj.gameObject.SetActive(false);
        pauseMenuObj.gameObject.SetActive(true);
        Select(settingsButton != null ? settingsButton.gameObject : null);
    }

    private void SetPaused(bool paused)
    {
        IsPaused = paused;
        pauseMenuObj.gameObject.SetActive(paused);

        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;

        // Give controllers something highlighted to navigate from
        if (paused)
            Select(continueButton != null ? continueButton.gameObject : null);
        else
            Select(null);
    }

    private static void SelectFirstIn(Transform root)
    {
        var first = root.GetComponentInChildren<Selectable>();
        Select(first != null ? first.gameObject : null);
    }

    private static void Select(GameObject target)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(target);
    }

    // Statics outlive scene loads, so clear it or input stays blocked after leaving while paused
    private void OnDisable()
    {
        IsPaused = false;
    }
}
