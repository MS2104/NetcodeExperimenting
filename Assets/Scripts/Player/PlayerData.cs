using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Centralized player state container. All player variables are synced through NetworkVariables.
/// This is the single source of truth for all player data in multiplayer.
/// </summary>
public class PlayerData : NetworkBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;

    [Header("Score")]
    [SerializeField] private int startingScore = 0;

    // ============ HEALTH ============
    public NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(100f);
    public NetworkVariable<bool> IsAlive = new NetworkVariable<bool>(true);

    // ============ STATS ============
    public NetworkVariable<int> Score = new NetworkVariable<int>(0);
    public NetworkVariable<int> Kills = new NetworkVariable<int>(0);
    public NetworkVariable<int> Deaths = new NetworkVariable<int>(0);
    public NetworkVariable<int> Headshots = new NetworkVariable<int>(0);

    // ============ COSMETICS ============
    public NetworkVariable<FixedString64Bytes> PlayerNickname = new NetworkVariable<FixedString64Bytes>("Player");

    // ============ GETTERS ============
    public float MaxHealth => maxHealth;
    public int StartingScore => startingScore;

    // ============ EVENTS ============
    public delegate void HealthChangeDelegate(float currentHealth, float maxHealth);
    public event HealthChangeDelegate OnHealthChanged;
    public event System.Action OnDeath;
    public event System.Action OnRevive;

    public delegate void ScoreChangeDelegate(int newScore);
    public event ScoreChangeDelegate OnScoreChanged;

    public delegate void KillDelegate(int kills);
    public event KillDelegate OnKillCountChanged;

    private void OnEnable()
    {
        // Subscribe to network variable changes
        CurrentHealth.OnValueChanged += HandleHealthChanged;
        IsAlive.OnValueChanged += HandleAliveStatusChanged;
        Score.OnValueChanged += HandleScoreChanged;
        Kills.OnValueChanged += HandleKillsChanged;
    }

    private void OnDisable()
    {
        // Unsubscribe to prevent memory leaks
        CurrentHealth.OnValueChanged -= HandleHealthChanged;
        IsAlive.OnValueChanged -= HandleAliveStatusChanged;
        Score.OnValueChanged -= HandleScoreChanged;
        Kills.OnValueChanged -= HandleKillsChanged;
    }

    public override void OnNetworkSpawn()
    {
        // Initialize health on spawn
        if (IsServer)
        {
            CurrentHealth.Value = maxHealth;
            IsAlive.Value = true;
            Score.Value = startingScore;
            Kills.Value = 0;
            Deaths.Value = 0;
            Headshots.Value = 0;

            // Add to the roster straight away with the default name; SetNickname updates it later
            if (GameManager.Instance != null)
                GameManager.Instance.RegisterPlayer(OwnerClientId, NetworkObjectId, PlayerNickname.Value.ToString());
        }

        if (IsOwner && PlayerSessionManager.Instance != null)
        {
            SubmitNicknameRpc(PlayerSessionManager.Instance.GetPlayerNickname());
        }

        Debug.Log($"[PlayerData] {gameObject.name} spawned with {CurrentHealth.Value} health");
    }

    [Rpc(SendTo.Server)]
    private void SubmitNicknameRpc(string nickname, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId) return;

        nickname = string.IsNullOrWhiteSpace(nickname) ? "Player" : nickname.Trim();
        if (nickname.Length > 24) nickname = nickname.Substring(0, 24);

        SetNickname(nickname);
    }

    // ============ HEALTH METHODS ============
    public void TakeDamage(float amount)
    {
        if (!IsServer || !IsAlive.Value) return;

        CurrentHealth.Value = Mathf.Max(0, CurrentHealth.Value - amount);

        if (CurrentHealth.Value <= 0)
        {
            Die();
        }
    }

    public void Heal(float amount)
    {
        if (!IsServer) return;

        CurrentHealth.Value = Mathf.Min(CurrentHealth.Value + amount, maxHealth);
    }

    public void Die()
    {
        if (!IsServer) return;

        IsAlive.Value = false;
        Deaths.Value++;
        Debug.Log($"[PlayerData] {gameObject.name} died! Deaths: {Deaths.Value}");
    }

    public void Revive()
    {
        if (!IsServer) return;

        CurrentHealth.Value = maxHealth;
        IsAlive.Value = true;
        Debug.Log($"[PlayerData] {gameObject.name} revived!");
    }

    // ============ STAT METHODS ============
    public void AddScore(int amount)
    {
        if (!IsServer) return;

        Score.Value += amount;
    }

    public void AddKill(bool isHeadshot = false)
    {
        if (!IsServer) return;

        Kills.Value++;
        if (isHeadshot)
        {
            Headshots.Value++;
            AddScore(100); // Headshot bonus
        }
        else
        {
            AddScore(50); // Kill bonus
        }
    }

    public void ResetStats()
    {
        if (!IsServer) return;

        Score.Value = startingScore;
        Kills.Value = 0;
        Deaths.Value = 0;
        Headshots.Value = 0;
    }

    // ============ UTILITY METHODS ============
    public void SetNickname(string nickname)
    {
        if (!IsServer) return;

        PlayerNickname.Value = nickname;

        if (GameManager.Instance != null)
            GameManager.Instance.RegisterPlayer(OwnerClientId, NetworkObjectId, nickname);
        Debug.Log($"[PlayerData] {gameObject.name} nickname set to: {nickname}");
    }

    // ============ EVENT HANDLERS ============
    private void HandleHealthChanged(float previousValue, float newValue)
    {
        OnHealthChanged?.Invoke(newValue, maxHealth);
    }

    private void HandleAliveStatusChanged(bool previousValue, bool newValue)
    {
        if (!newValue) // Died
        {
            OnDeath?.Invoke();
        }
        else // Revived
        {
            OnRevive?.Invoke();
        }
    }

    private void HandleScoreChanged(int previousValue, int newValue)
    {
        OnScoreChanged?.Invoke(newValue);
    }

    private void HandleKillsChanged(int previousValue, int newValue)
    {
        OnKillCountChanged?.Invoke(newValue);
    }
}
