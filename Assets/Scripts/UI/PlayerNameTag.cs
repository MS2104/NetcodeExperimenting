using TMPro;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Put this on the PlayerNameTag TMP object. Shows the synced nickname and
/// faces each viewer's own camera. Hidden for the owning player.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class PlayerNameTag : NetworkBehaviour
{
    [SerializeField] private float maxVisibleDistance = 30f;
    [SerializeField] private bool hideForOwner = true;

    private TMP_Text label;
    private PlayerData playerData;
    private Canvas canvas;
    private Transform billboardTarget;
    private Camera viewCamera;

    private void Awake()
    {
        label = GetComponent<TMP_Text>();

        // Rotate the whole world-space canvas (name tag, health bar, everything on it)
        var nearestCanvas = GetComponentInParent<Canvas>();
        canvas = nearestCanvas != null ? nearestCanvas.rootCanvas : null;
        billboardTarget = canvas != null ? canvas.transform : transform;
    }

    public override void OnNetworkSpawn()
    {
        playerData = GetComponentInParent<PlayerData>();
        if (playerData == null)
        {
            Debug.LogError("[PlayerNameTag] No PlayerData found on this player prefab!");
            enabled = false;
            return;
        }

        playerData.PlayerNickname.OnValueChanged += OnNicknameChanged;
        label.text = playerData.PlayerNickname.Value.ToString();

        if (hideForOwner && IsOwner && canvas != null)
            canvas.enabled = false;
    }

    public override void OnNetworkDespawn()
    {
        if (playerData != null)
            playerData.PlayerNickname.OnValueChanged -= OnNicknameChanged;
    }

    private void OnNicknameChanged(Unity.Collections.FixedString64Bytes previous, Unity.Collections.FixedString64Bytes current)
    {
        label.text = current.ToString();
    }

    private void LateUpdate()
    {
        if (hideForOwner && IsOwner) return;

        if (viewCamera == null || !viewCamera.isActiveAndEnabled)
            viewCamera = Camera.main;
        if (viewCamera == null) return;

        Vector3 toTag = billboardTarget.position - viewCamera.transform.position;

        if (canvas != null)
            canvas.enabled = toTag.sqrMagnitude <= maxVisibleDistance * maxVisibleDistance;

        // Same rotation as the camera, so the canvas always sits flat against the screen
        billboardTarget.rotation = viewCamera.transform.rotation;
    }
}
