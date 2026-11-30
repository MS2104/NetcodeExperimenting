using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Server-authoritative weapon handling for one player.
/// Owner sends fire/reload/equip requests, the server validates and applies them,
/// and syncs ammo/reload/equipped-weapon state through its own NetworkVariables.
/// </summary>
public class WeaponManager : NetworkBehaviour
{
    // ============ SYNCED STATE (server write) ============
    public NetworkVariable<int> CurrentWeaponIndex = new NetworkVariable<int>(0);
    public NetworkVariable<int> CurrentAmmo = new NetworkVariable<int>(0);
    public NetworkVariable<bool> IsReloading = new NetworkVariable<bool>(false);

    [Header("Weapon Library")]
    [SerializeField] private List<WeaponData> weaponDataLibrary = new List<WeaponData>();
    [SerializeField] private Transform weaponHolder;

    [Header("References (auto-found if empty)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private TMP_Text ammoDisplay;
    [SerializeField] private PlayerData playerData;
    [Tooltip("Name of the scene HUD text to find when Ammo Display is empty. The player is spawned in the menu scene, so the lookup is retried until the gameplay scene's HUD exists.")]
    [SerializeField] private string ammoTextObjectName = "AmmoText";

    [Header("Input")]
    [Tooltip("Optional. If empty, the project-wide actions (InputSystem.actions) are used.")]
    [SerializeField] private InputActionAsset inputActionAsset;
    [SerializeField] private string attackActionName = "Player/Attack";
    [SerializeField] private string reloadActionName = "Player/Reload";
    [SerializeField] private string nextWeaponActionName = "Player/Next";
    [SerializeField] private string previousWeaponActionName = "Player/Previous";

    [Header("Server Validation")]
    [Tooltip("Max distance between the player and the claimed shot origin.")]
    [SerializeField] private float maxOriginOffset = 4f;

    private readonly List<BaseWeapon> weapons = new List<BaseWeapon>();
    private BaseWeapon currentWeapon;
    private InputAction attackAction;
    private InputAction reloadAction;
    private InputAction nextWeaponAction;
    private InputAction previousWeaponAction;
    private float localNextFireTime;
    private Coroutine reloadRoutine; // server only
    private float nextAmmoDisplaySearchTime;

    // ============ LIFECYCLE ============
    public override void OnNetworkSpawn()
    {
        if (playerData == null) playerData = GetComponent<PlayerData>();
        if (playerData == null) playerData = GetComponentInParent<PlayerData>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
        if (weaponHolder == null) weaponHolder = transform;

        if (playerData == null)
        {
            Debug.LogError("[WeaponManager] No PlayerData found! Weapons won't work.");
            return;
        }

        SpawnWeapons();

        CurrentWeaponIndex.OnValueChanged += OnWeaponIndexChanged;
        ApplyEquip(CurrentWeaponIndex.Value); // covers late joiners

        if (IsServer && currentWeapon != null)
            CurrentAmmo.Value = currentWeapon.currentAmmo;

        if (IsOwner)
        {
            TryFindAmmoDisplay();

            InputActionAsset actions = inputActionAsset != null ? inputActionAsset : InputSystem.actions;
            if (actions != null)
            {
                attackAction = FindAndEnable(actions, attackActionName);
                reloadAction = FindAndEnable(actions, reloadActionName);
                nextWeaponAction = FindAndEnable(actions, nextWeaponActionName);
                previousWeaponAction = FindAndEnable(actions, previousWeaponActionName);
            }
        }
    }

    private static InputAction FindAndEnable(InputActionAsset actions, string actionName)
    {
        InputAction action = actions.FindAction(actionName);
        action?.Enable();
        return action;
    }

    public override void OnNetworkDespawn()
    {
        CurrentWeaponIndex.OnValueChanged -= OnWeaponIndexChanged;

        if (reloadRoutine != null)
        {
            StopCoroutine(reloadRoutine);
            reloadRoutine = null;
        }
    }

    private void SpawnWeapons()
    {
        weapons.Clear();

        foreach (WeaponData data in weaponDataLibrary)
        {
            if (data == null) continue;

            if (data.weaponType != WeaponData.WeaponType.Raycast)
            {
                Debug.LogWarning($"[WeaponManager] {data.weaponType} weapons not implemented yet ({data.weaponName}).");
                continue;
            }

            GameObject obj;
            if (data.weaponPrefab != null)
            {
                obj = Instantiate(data.weaponPrefab, weaponHolder);
            }
            else
            {
                obj = new GameObject($"Weapon_{data.weaponName}");
                obj.transform.SetParent(weaponHolder, false);
            }

            var weapon = obj.GetComponent<RangedWeapon>();
            if (weapon == null) weapon = obj.AddComponent<RangedWeapon>();

            weapon.Initialize(data);
            obj.SetActive(false);
            weapons.Add(weapon);
        }
    }

    // ============ INPUT (owner only) ============
    private void Update()
    {
        if (!IsSpawned || playerData == null) return;

        if (IsOwner)
        {
            UpdateAmmoUI();

            if (playerData.IsAlive.Value && !PauseMenuWindow.IsPaused)
                HandleInput();
        }
    }

    private void HandleInput()
    {
        if (currentWeapon == null) return;

        // Fire (held)
        if (IsAttackHeld()
            && Time.time >= localNextFireTime
            && CurrentAmmo.Value > 0
            && !IsReloading.Value
            && playerCamera != null)
        {
            localNextFireTime = Time.time + 1f / Mathf.Max(0.01f, currentWeapon.weaponData.fireRate);

            Transform cam = playerCamera.transform;
            currentWeapon.PlayMuzzleEffects(); // instant local feedback
            FireServerRpc(cam.position, cam.forward);
        }

        var keyboard = Keyboard.current;

        // Reload: Player/Reload action (R / gamepad X), falls back to R if the action is missing
        if (reloadAction != null ? reloadAction.WasPressedThisFrame()
                                 : keyboard != null && keyboard.rKey.wasPressedThisFrame)
            ReloadServerRpc();

        // Cycle weapons: Player/Next and Player/Previous (gamepad d-pad), plus Tab for next
        if (weapons.Count > 1)
        {
            int current = CurrentWeaponIndex.Value;
            bool next = (nextWeaponAction != null && nextWeaponAction.WasPressedThisFrame())
                        || (keyboard != null && keyboard.tabKey.wasPressedThisFrame);
            bool previous = previousWeaponAction != null && previousWeaponAction.WasPressedThisFrame();

            if (next)
                EquipServerRpc((current + 1) % weapons.Count);
            else if (previous)
                EquipServerRpc((current - 1 + weapons.Count) % weapons.Count);
        }

        if (keyboard == null) return;

        int count = Mathf.Min(weapons.Count, 9);
        for (int i = 0; i < count; i++)
        {
            if (keyboard[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                EquipServerRpc(i);
        }
    }

    private bool IsAttackHeld()
    {
        if (attackAction != null)
            return attackAction.IsPressed();

        return Mouse.current != null && Mouse.current.leftButton.isPressed;
    }

    // ============ SERVER RPCs ============
    [Rpc(SendTo.Server)]
    private void FireServerRpc(Vector3 origin, Vector3 direction, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (currentWeapon == null || playerData == null) return;
        if (!playerData.IsAlive.Value || IsReloading.Value) return;

        if (!IsFinite(origin) || !IsFinite(direction) || direction.sqrMagnitude < 0.0001f) return;
        if ((origin - transform.position).sqrMagnitude > maxOriginOffset * maxOriginOffset) return;

        if (!currentWeapon.TryConsumeShot(Time.time)) return;

        direction.Normalize();
        ShotResult result = currentWeapon.ServerFire(origin, direction, NetworkObject);

        CurrentAmmo.Value = currentWeapon.currentAmmo;

        if (result.killed)
            playerData.AddKill(result.headshot);

        ShotFiredRpc(origin, result.endPoint, result.hit);

        if (currentWeapon.currentAmmo <= 0)
            StartServerReload();
    }

    [Rpc(SendTo.Server)]
    private void ReloadServerRpc(RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (playerData == null || !playerData.IsAlive.Value) return;

        StartServerReload();
    }

    [Rpc(SendTo.Server)]
    private void EquipServerRpc(int index, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
        if (playerData == null || !playerData.IsAlive.Value) return;
        if (index < 0 || index >= weapons.Count) return;
        if (index == CurrentWeaponIndex.Value) return;

        CancelServerReload();

        CurrentWeaponIndex.Value = index; // triggers ApplyEquip on every peer
        CurrentAmmo.Value = weapons[index].currentAmmo;
    }

    // ============ CLIENT RPC (cosmetics) ============
    [Rpc(SendTo.ClientsAndHost)]
    private void ShotFiredRpc(Vector3 origin, Vector3 endPoint, bool hit)
    {
        if (currentWeapon == null) return;

        if (!IsOwner) // the shooter already played the muzzle effect locally
            currentWeapon.PlayMuzzleEffects();

        currentWeapon.PlayShotVisual(origin, endPoint, hit);
    }

    // ============ SERVER RELOAD ============
    private void StartServerReload()
    {
        if (reloadRoutine != null || currentWeapon == null) return;
        if (currentWeapon.currentAmmo >= currentWeapon.weaponData.maxAmmo) return;

        reloadRoutine = StartCoroutine(ReloadRoutine(currentWeapon));
    }

    private IEnumerator ReloadRoutine(BaseWeapon weapon)
    {
        IsReloading.Value = true;
        yield return new WaitForSeconds(weapon.weaponData.reloadTime);

        weapon.currentAmmo = weapon.weaponData.maxAmmo;
        if (weapon == currentWeapon)
            CurrentAmmo.Value = weapon.currentAmmo;

        IsReloading.Value = false;
        reloadRoutine = null;
    }

    private void CancelServerReload()
    {
        if (reloadRoutine == null) return;

        StopCoroutine(reloadRoutine);
        reloadRoutine = null;
        IsReloading.Value = false;
    }

    // ============ EQUIP / UI ============
    private void OnWeaponIndexChanged(int previous, int current)
    {
        ApplyEquip(current);
    }

    private void ApplyEquip(int index)
    {
        if (weapons.Count == 0) return;
        index = Mathf.Clamp(index, 0, weapons.Count - 1);

        if (currentWeapon != null)
            currentWeapon.gameObject.SetActive(false);

        currentWeapon = weapons[index];
        currentWeapon.gameObject.SetActive(true);
    }

    /// <summary>
    /// The HUD lives in the gameplay scene, but the player object is spawned while the menu
    /// scene is still loaded, so a single lookup at spawn finds nothing. Retry a few times per
    /// second until the HUD text exists (also re-finds it after a scene reload).
    /// </summary>
    private void TryFindAmmoDisplay()
    {
        if (ammoDisplay != null || Time.unscaledTime < nextAmmoDisplaySearchTime) return;
        nextAmmoDisplaySearchTime = Time.unscaledTime + 0.25f;

        GameObject textObject = GameObject.Find(ammoTextObjectName);
        if (textObject != null)
            ammoDisplay = textObject.GetComponent<TMP_Text>();
    }

    private void UpdateAmmoUI()
    {
        if (ammoDisplay == null) TryFindAmmoDisplay();
        if (ammoDisplay == null || currentWeapon == null) return;

        ammoDisplay.text = IsReloading.Value
            ? "Reloading..."
            : $"{CurrentAmmo.Value} / {currentWeapon.weaponData.maxAmmo}";
    }

    private static bool IsFinite(Vector3 v)
    {
        return float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    public string GetCurrentWeaponName()
    {
        return currentWeapon != null ? currentWeapon.weaponData.weaponName : "None";
    }
}
