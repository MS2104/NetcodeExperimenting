using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// One entry in the synced player roster.
/// </summary>
public struct PlayerEntry : INetworkSerializable, System.IEquatable<PlayerEntry>
{
    public ulong ClientId;
    public ulong PlayerObjectId; // NetworkObjectId of the player's object, so clients can look it up
    public FixedString64Bytes Nickname;

    public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
    {
        serializer.SerializeValue(ref ClientId);
        serializer.SerializeValue(ref PlayerObjectId);
        serializer.SerializeValue(ref Nickname);
    }

    public bool Equals(PlayerEntry other) =>
        ClientId == other.ClientId && PlayerObjectId == other.PlayerObjectId && Nickname.Equals(other.Nickname);
}

/// <summary>
/// Manages core game functionality: player spawning and respawning.
/// Tracks player health and K/D stats through PlayerData.
/// </summary>
public class GameManager : NetworkBehaviour
{
    [Header("Spawn Points")]
    [SerializeField] private Transform[] spawnPoints;

    [Header("Respawn Settings")]
    [SerializeField] private float respawnDelay = 5f;

    [Header("Player Prefab")]
    [SerializeField] private GameObject playerPrefab;

    private int nextSpawnPointIndex = 0;

    public static GameManager Instance { get; private set; }

    /// <summary>
    /// Everyone currently in the session. Written by the server only, readable on every client.
    /// Subscribe to Players.OnListChanged to refresh UI (lobby, leaderboard).
    /// </summary>
    public NetworkList<PlayerEntry> Players = new NetworkList<PlayerEntry>();

    public override void OnNetworkSpawn()
    {
        Instance = this;

        if (!IsServer) return;

        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogError("[GameManager] No spawn points assigned!");
        }

        // Clients already connected (host, or anyone who finished loading with the scene)
        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            OnClientConnected(clientId);
        }

        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnected;
        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnected;
    }

    private void OnClientDisconnected(ulong clientId)
    {
        UnregisterPlayer(clientId);
    }

    // ============ ROSTER ============

    /// <summary>
    /// Add or update a player's roster entry. Server only. Called by PlayerData when it spawns
    /// and again when the owner's nickname arrives.
    /// </summary>
    public void RegisterPlayer(ulong clientId, ulong playerObjectId, string nickname)
    {
        if (!IsServer) return;

        var entry = new PlayerEntry
        {
            ClientId = clientId,
            PlayerObjectId = playerObjectId,
            Nickname = new FixedString64Bytes(nickname)
        };

        int index = IndexOfPlayer(clientId);
        if (index >= 0)
        {
            Players[index] = entry;
        }
        else
        {
            Players.Add(entry);
            Debug.Log($"[GameManager] {nickname} (client {clientId}) joined the roster. Players: {Players.Count}");
        }
    }

    /// <summary>
    /// Remove a player's roster entry. Server only.
    /// </summary>
    public void UnregisterPlayer(ulong clientId)
    {
        if (!IsServer) return;

        int index = IndexOfPlayer(clientId);
        if (index < 0) return;

        Debug.Log($"[GameManager] {Players[index].Nickname} (client {clientId}) left the roster.");
        Players.RemoveAt(index);
    }

    private int IndexOfPlayer(ulong clientId)
    {
        for (int i = 0; i < Players.Count; i++)
        {
            if (Players[i].ClientId == clientId) return i;
        }
        return -1;
    }

    /// <summary>
    /// The PlayerData of every player in the roster whose object is spawned locally. Works on server and clients.
    /// </summary>
    public List<PlayerData> GetPlayerDatas()
    {
        var result = new List<PlayerData>(Players.Count);
        var spawned = NetworkManager.Singleton.SpawnManager.SpawnedObjects;

        foreach (PlayerEntry entry in Players)
        {
            if (spawned.TryGetValue(entry.PlayerObjectId, out NetworkObject obj) && obj.TryGetComponent(out PlayerData data))
            {
                result.Add(data);
            }
        }
        return result;
    }

    private void OnClientConnected(ulong clientId)
    {
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(clientId, out var client) && client.PlayerObject != null)
            return;

        Debug.Log($"[GameManager] Spawning player for client {clientId}");
        SpawnPlayer(clientId);
    }

    /// <summary>
    /// Spawn a player at the next available spawn point.
    /// Called when a player joins the game.
    /// </summary>
    private void SpawnPlayer(ulong clientId)
    {
        if (!IsServer) return;

        if (playerPrefab == null)
        {
            Debug.LogError("[GameManager] Player prefab is not assigned!");
            return;
        }

        Vector3 spawnPosition = GetNextSpawnPosition();
        Quaternion spawnRotation = Quaternion.identity;

        GameObject spawnedPlayerGO = Instantiate(playerPrefab, spawnPosition, spawnRotation);
        NetworkObject spawnedPlayer = spawnedPlayerGO.GetComponent<NetworkObject>();

        if (spawnedPlayer == null)
        {
            Debug.LogError("[GameManager] Player prefab has no NetworkObject component!");
            Destroy(spawnedPlayerGO);
            return;
        }

        spawnedPlayer.SpawnAsPlayerObject(clientId);

        Debug.Log($"[GameManager] Spawned player for client {clientId} at {spawnPosition}");
    }

    /// <summary>
    /// Respawn a dead player after the respawn delay.
    /// </summary>
    public void RespawnPlayer(PlayerData playerData)
    {
        if (!IsServer) return;

        StartCoroutine(RespawnCoroutine(playerData));
    }

    private System.Collections.IEnumerator RespawnCoroutine(PlayerData playerData)
    {
        // Show respawn timer UI
        ShowRespawnTimerRpc(playerData.gameObject.name, respawnDelay);

        // Wait for respawn delay
        yield return new WaitForSeconds(respawnDelay);

        // Respawn the player
        Vector3 spawnPosition = GetNextSpawnPosition();
        playerData.transform.position = spawnPosition;
        playerData.Revive();

        Debug.Log($"[GameManager] Respawned {playerData.gameObject.name}");
    }

    private Vector3 GetNextSpawnPosition()
    {
        if (spawnPoints == null || spawnPoints.Length == 0)
        {
            Debug.LogWarning("[GameManager] No spawn points available!");
            return Vector3.zero;
        }

        Vector3 spawnPos = spawnPoints[nextSpawnPointIndex].position;
        nextSpawnPointIndex = (nextSpawnPointIndex + 1) % spawnPoints.Length;

        return spawnPos;
    }

    [Rpc(SendTo.Everyone)]
    private void ShowRespawnTimerRpc(string playerName, float delay)
    {
        // TODO: Show respawn timer UI
        // This RPC notifies all clients to show respawn timer for this player
        Debug.Log($"[GameManager] {playerName} respawning in {delay}s");
    }

    /// <summary>
    /// Get player K/D ratio from their PlayerData.
    /// </summary>
    public float GetPlayerKDRatio(PlayerData playerData)
    {
        int kills = playerData.Kills.Value;
        int deaths = playerData.Deaths.Value;

        if (deaths == 0)
            return kills > 0 ? kills : 0;

        return (float)kills / deaths;
    }

    /// <summary>
    /// Get all players sorted by score (for leaderboard).
    /// </summary>
    public PlayerData[] GetPlayersSortedByScore()
    {
        PlayerData[] allPlayers = GetPlayerDatas().ToArray();

        // Sort by score (descending)
        System.Array.Sort(allPlayers, (a, b) => b.Score.Value.CompareTo(a.Score.Value));

        return allPlayers;
    }

    /// <summary>
    /// Reset all player stats (use at round start/end).
    /// </summary>
    public void ResetAllPlayerStats()
    {
        if (!IsServer) return;

        foreach (PlayerData player in GetPlayerDatas())
        {
            player.ResetStats();
        }

        Debug.Log("[GameManager] All player stats reset");
    }

    public override void OnNetworkDespawn()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnected;
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnected;
        }

        if (Instance == this) Instance = null;
    }

    // Visualization for spawn points in editor
    private void OnDrawGizmos()
    {
        if (spawnPoints == null) return;

        for (int i = 0; i < spawnPoints.Length; i++)
        {
            if (spawnPoints[i] == null) continue;

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(spawnPoints[i].position, 0.5f);
            Gizmos.DrawLine(spawnPoints[i].position, spawnPoints[i].position + Vector3.up);
        }
    }
}
