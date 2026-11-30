using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

public class PlayerMovement_NewPIS : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 15f;
    [SerializeField] private Transform cameraTransform;

    [Header("Input Actions")]
    [SerializeField] private InputActionAsset inputActionAsset;
    [SerializeField] private string movementActionName = "Player/Move";
    [SerializeField] private string jumpActionName = "Player/Jump";

    public bool canMove;

    private Rigidbody rb;
    private bool isGrounded;
    private NetworkObject networkObject;
    private bool isLocalPlayer = false;
    private bool hasCheckedOwnership = false;
    private bool ownsInputAsset = false;

    private InputAction moveAction;
    private InputAction jumpAction;
    private Vector2 moveInput;
    private Transform playerObj;
    private PlayerCam playerCam;

    private void Start()
    {
        networkObject = GetComponent<NetworkObject>();

        // Get Rigidbody from Player (root)
        rb = GetComponent<Rigidbody>();

        // Find PlayerObj for rotation
        playerObj = FindPlayerObj();

        if (rb != null)
        {
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
            rb.linearDamping = 0.1f;
            rb.useGravity = true;
        }

        canMove = true;

        // Find PlayerCam
        playerCam = GetComponentInChildren<PlayerCam>();

        InitializeInput();
    }

    private void Update()
    {
        // Check ownership once
        if (!hasCheckedOwnership)
        {
            isLocalPlayer = CheckIfLocalPlayer();
            hasCheckedOwnership = true;
            Debug.Log($"[PlayerMovement] Ownership check complete - IsLocalPlayer: {isLocalPlayer}, NetworkObject: {(networkObject != null ? networkObject.name : "NULL")}");
        }

        if (!isLocalPlayer)
            return;

        // Read movement input. Zero it while paused so FixedUpdate brakes instead of reusing the last value.
        if (moveAction != null)
            moveInput = PauseMenuWindow.IsPaused ? Vector2.zero : moveAction.ReadValue<Vector2>();
    }

    private void FixedUpdate()
    {
        if (!isLocalPlayer)
            return;

        // Debug.Log($"[PlayerMovement] FixedUpdate - playerCam: {(playerCam != null ? "found" : "NULL")}, playerObj: {(playerObj != null ? "found" : "NULL")}, rb: {(rb != null ? "found" : "NULL")}");

        // Rotate PlayerObj to match camera's horizontal direction
        if (playerCam != null && playerObj != null)
        {
            float cameraYRotation = playerCam.GetHorizontalRotation();
            playerObj.localRotation = Quaternion.Euler(0, cameraYRotation, 0);
        }

        // Move the player
        if (canMove && rb != null)
        {
            float moveX = moveInput.x;
            float moveZ = moveInput.y;

            Vector3 moveDirection = cameraTransform.forward * moveZ + cameraTransform.right * moveX;
            moveDirection.y = 0;
            moveDirection = moveDirection.normalized;

            if (moveDirection.sqrMagnitude > 0.01f)
            {
                Vector3 targetVelocity = moveDirection * moveSpeed;
                Vector3 velocityChange = targetVelocity - new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                rb.AddForce(velocityChange, ForceMode.VelocityChange);
            }
            else if (isGrounded)
            {
                Vector3 horizontalVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
                rb.AddForce(-horizontalVelocity * 5f, ForceMode.Acceleration);
            }
        }
    }

    private Transform FindPlayerObj()
    {
        // Try to find PlayerObj as sibling or child
        Transform parent = transform.parent ?? transform;
        Transform playerObjChild = parent.Find("PlayerObj");
        if (playerObjChild != null)
        {
            Debug.Log($"[PlayerMovement] Found PlayerObj: {playerObjChild.name}");
            return playerObjChild;
        }

        // Search in root children
        Transform root = transform.root;
        foreach (Transform child in root.GetComponentsInChildren<Transform>())
        {
            if (child.name == "PlayerObj")
            {
                Debug.Log($"[PlayerMovement] Found PlayerObj: {child.name}");
                return child;
            }
        }

        Debug.LogError("[PlayerMovement] Could not find PlayerObj!");
        return null;
    }

    private bool CheckIfLocalPlayer()
    {
        if (networkObject == null)
        {
            Debug.LogWarning("[PlayerMovement] NetworkObject not found!");
            return false;
        }

        bool isOwner = networkObject.IsOwner;
        bool isSpawned = networkObject.IsSpawned;
        Debug.Log($"[PlayerMovement] CheckIfLocalPlayer - IsOwner: {isOwner}, IsSpawned: {isSpawned}, OwnerClientId: {networkObject.OwnerClientId}");
        return isOwner;
    }

    private void InitializeInput()
    {
        if (inputActionAsset != null)
        {
            // Every player prefab references the same asset, so FindAction would return the SAME action
            // for all players. When a remote player despawns, its OnDisable would then disable the local
            // player's movement. Use a private copy per player instance.
            inputActionAsset = Instantiate(inputActionAsset);
            ownsInputAsset = true;

            moveAction = inputActionAsset.FindAction(movementActionName);
            jumpAction = inputActionAsset.FindAction(jumpActionName);

            if (moveAction != null)
                moveAction.Enable();

            if (jumpAction != null)
            {
                jumpAction.Enable();
                jumpAction.started += OnJumpStarted;
            }
        }
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.Enable();

        if (jumpAction != null)
        {
            jumpAction.Enable();
            jumpAction.started += OnJumpStarted;
        }
    }

    private void OnDisable()
    {
        if (moveAction != null)
            moveAction.Disable();

        if (jumpAction != null)
        {
            jumpAction.started -= OnJumpStarted;
            jumpAction.Disable();
        }
    }

    private void OnDestroy()
    {
        if (ownsInputAsset && inputActionAsset != null)
            Destroy(inputActionAsset);
    }

    private void OnJumpStarted(InputAction.CallbackContext context)
    {
        if (!isLocalPlayer || PauseMenuWindow.IsPaused)
            return;

        if (isGrounded && canMove && rb != null)
        {
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    private void OnCollisionStay(Collision collision)
    {
        isGrounded = collision.contacts[0].normal.y > 0.7f;
        canMove = true;
    }

    private void OnCollisionExit(Collision collision)
    {
        isGrounded = false;
    }
}
