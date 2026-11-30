using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class PlayerCam : NetworkBehaviour
{
    [Header("Base sensitivity (scaled by the player's LookSettings)")]
    [Range(0.01f, 5f)] public float sensX = 1f;
    [Range(0.01f, 5f)] public float sensY = 1f;

    [Header("Controller look speed in degrees per second at full stick (also scaled by LookSettings)")]
    [Range(10f, 720f)] public float gamepadSensX = 200f;
    [Range(10f, 720f)] public float gamepadSensY = 140f;

    [Tooltip("Logs the stick value, mouse delta and LookSettings sensitivity about once a second.")]
    [SerializeField] private bool debugLook;
    private float nextDebugLogTime;

    [SerializeField] private Camera plrCamObj;

    [SerializeField] private InputActionAsset inputActionAsset;
    [SerializeField] private string lookActionName = "Player/Look";

    private InputAction lookAction;
    private Vector2 lookInput;
    private float xRotation;
    private float yRotation;
    private bool isLocalPlayer = false;

    private void Awake()
    {
        if (plrCamObj == null)
            plrCamObj = GetComponentInChildren<Camera>(true);

        if (plrCamObj == null)
            Debug.LogError("[PlayerCam] No Camera found in children!");
    }

    public override void OnNetworkSpawn()
    {
        isLocalPlayer = IsOwner;

        // Only the owning client renders and listens through this player's camera
        if (plrCamObj != null)
        {
            plrCamObj.enabled = isLocalPlayer;
            var listener = plrCamObj.GetComponent<AudioListener>();
            if (listener != null)
                listener.enabled = isLocalPlayer;
        }

        if (isLocalPlayer)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            InitializeInput();
        }
    }

    private void Update()
    {
        if (!isLocalPlayer || PauseMenuWindow.IsPaused)
            return;

        // Read every control bound to Look separately, so gamepad and mouse each get their own scaling.
        // (Reading the action as a whole only gives the one "winning" control's value.)
        Vector2 stickInput = Vector2.zero;
        Vector2 pointerInput = Vector2.zero;
        if (lookAction != null)
        {
            foreach (InputControl control in lookAction.controls)
            {
                if (control is not InputControl<Vector2> vectorControl)
                    continue;

                Vector2 value = vectorControl.ReadValue();
                if (control.device is Gamepad)
                {
                    if (value.sqrMagnitude > stickInput.sqrMagnitude)
                        stickInput = value;
                }
                else if (control.device is Pointer)
                {
                    pointerInput += value;
                }
            }
        }
        lookInput = pointerInput;

        float playerSensitivity = LookSettings.Sensitivity;

        // A mouse reports how far it moved this frame. A stick reports a held position (-1..1),
        // so it becomes a turn speed in degrees per second and is scaled by frame time.
        float mouseX = pointerInput.x * sensX * playerSensitivity
                     + stickInput.x * gamepadSensX * playerSensitivity * Time.deltaTime;
        float mouseY = pointerInput.y * sensY * playerSensitivity
                     + stickInput.y * gamepadSensY * playerSensitivity * Time.deltaTime;

        if (debugLook && Time.unscaledTime >= nextDebugLogTime)
        {
            nextDebugLogTime = Time.unscaledTime + 1f;
            Debug.Log($"[PlayerCam] stick={stickInput} pointer={pointerInput} LookSettings.Sensitivity={playerSensitivity} " +
                      $"gamepadSens=({gamepadSensX},{gamepadSensY}) stickDegrees/frame=({mouseX:0.00},{mouseY:0.00})");
        }

        yRotation += mouseX;
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -90f, 90f);

        // Rotate camera
        if (plrCamObj != null)
        {
            plrCamObj.transform.localRotation = Quaternion.Euler(xRotation, yRotation, 0);
        }
        else
        {
            Debug.LogWarning("[PlayerCam] Camera object not assigned!");
        }
    }

    public float GetHorizontalRotation()
    {
        return yRotation;
    }

    private void InitializeInput()
    {
        if (inputActionAsset != null)
        {
            lookAction = inputActionAsset.FindAction(lookActionName);
            if (lookAction != null)
            {
                lookAction.Enable();
            }
        }
    }

    private void OnDisable()
    {
        if (lookAction != null)
        {
            lookAction.Disable();
        }
    }
}
