using TMPro;
using UnityEngine;

/// <summary>
/// Health system that reads/writes to PlayerData.
/// Handles health UI updates and damage feedback.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI healthDisplay;
    [SerializeField] private HealthBar healthBar;

    [Header("Health Regen")]
    [SerializeField] private float healthRegenRate = 0f; // 0 = no regen
    [SerializeField] private float regenDelay = 3f; // Delay before regen starts after damage

    private PlayerData playerData;
    private float lastDamageTime;

    private void Start()
    {
        // Find PlayerData on same object or parent
        playerData = GetComponent<PlayerData>();
        if (playerData == null)
            playerData = GetComponentInParent<PlayerData>();

        if (playerData == null)
        {
            Debug.LogError("[PlayerHealth] No PlayerData found! Health system won't work.");
            return;
        }

        // Subscribe to health changes
        playerData.OnHealthChanged += HandleHealthChanged;
        playerData.OnDeath += HandleDeath;
        playerData.OnRevive += HandleRevive;

        // Initial UI update
        UpdateUI();
    }

    private void Update()
    {
        // Health regeneration (only on owner for responsiveness)
        if (playerData != null && healthRegenRate > 0 && playerData.IsAlive.Value)
        {
            if (Time.time >= lastDamageTime + regenDelay)
            {
                if (playerData.CurrentHealth.Value < playerData.MaxHealth)
                {
                    float regenAmount = healthRegenRate * Time.deltaTime;
                    playerData.Heal(regenAmount);
                }
            }
        }
    }

    public void TakeDamage(float amount)
    {
        if (playerData == null) return;

        lastDamageTime = Time.time;
        playerData.TakeDamage(amount);

        // Local feedback
        OnDamageTaken(amount);
    }

    private void OnDamageTaken(float amount)
    {
        // Play damage feedback (screen shake, sound, etc.)
        Debug.Log($"[PlayerHealth] Took {amount} damage!");

        // TODO: Add damage feedback visuals here
        // - Screen shake
        // - Damage indicator
        // - Hit sound
    }

    private void HandleHealthChanged(float currentHealth, float maxHealth)
    {
        UpdateUI();
    }

    private void HandleDeath()
    {
        Debug.Log("[PlayerHealth] Player died!");

        // Disable player controls
        var movement = GetComponent<PlayerMovement_NewPIS>();
        var camera = GetComponentInChildren<PlayerCam>();
        if (movement != null) movement.enabled = false;
        if (camera != null) camera.enabled = false;

        // TODO: Add death visuals
        // - Ragdoll
        // - Death screen
        // - Respawn timer
    }

    private void HandleRevive()
    {
        Debug.Log("[PlayerHealth] Player revived!");

        // Re-enable player controls
        var movement = GetComponent<PlayerMovement_NewPIS>();
        var camera = GetComponentInChildren<PlayerCam>();
        if (movement != null) movement.enabled = true;
        if (camera != null) camera.enabled = true;

        // TODO: Add revive visuals
    }

    private void UpdateUI()
    {
        if (playerData == null) return;

        if (healthDisplay != null)
        {
            healthDisplay.text = $"HP: {playerData.CurrentHealth.Value:F0}/{playerData.MaxHealth:F0}";
        }

        if (healthBar != null)
        {
            healthBar.SetHealth(playerData.CurrentHealth.Value, playerData.MaxHealth);
        }
    }

    private void OnDestroy()
    {
        if (playerData != null)
        {
            playerData.OnHealthChanged -= HandleHealthChanged;
            playerData.OnDeath -= HandleDeath;
            playerData.OnRevive -= HandleRevive;
        }
    }
}
