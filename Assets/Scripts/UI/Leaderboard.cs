using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Shows one LBentry per player in GameManager.Players. Runs on every client:
/// rows are created when a player joins, kept up to date while they play,
/// and destroyed when they leave. Rows are sorted by kills, then fewest deaths.
/// </summary>
public class Leaderboard : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private LBentry entryPrefab;
    [Tooltip("Parent for the rows, e.g. an object with a Vertical Layout Group. Defaults to this object.")]
    [SerializeField] private Transform entryContainer;

    [Header("Refresh")]
    [Tooltip("How often kills/deaths are re-read and rows re-sorted, in seconds.")]
    [SerializeField] private float statsRefreshInterval = 0.25f;

    private readonly Dictionary<ulong, LBentry> entries = new Dictionary<ulong, LBentry>();
    private readonly List<LBentry> sortBuffer = new List<LBentry>();
    private readonly Dictionary<ulong, PlayerData> playerDataByClient = new Dictionary<ulong, PlayerData>();

    private GameManager subscribedGameManager;
    private bool rosterDirty;
    private float nextStatsRefresh;

    private void Awake()
    {
        if (entryContainer == null) entryContainer = transform;
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void Update()
    {
        // GameManager is a scene NetworkObject, so it only exists once the network session is up.
        var gameManager = GameManager.Instance;
        if (gameManager != subscribedGameManager)
        {
            Unsubscribe();
            if (gameManager != null)
            {
                subscribedGameManager = gameManager;
                subscribedGameManager.Players.OnListChanged += OnPlayersChanged;
            }
            rosterDirty = true;
        }

        if (rosterDirty)
        {
            rosterDirty = false;
            SyncEntriesWithRoster();
            RefreshStats();
        }
        else if (Time.unscaledTime >= nextStatsRefresh)
        {
            RefreshStats();
        }
    }

    private void Unsubscribe()
    {
        if (subscribedGameManager != null && subscribedGameManager.Players != null)
            subscribedGameManager.Players.OnListChanged -= OnPlayersChanged;

        subscribedGameManager = null;
    }

    private void OnPlayersChanged(NetworkListEvent<PlayerEntry> change)
    {
        // Several changes can arrive in one frame; rebuild once in Update.
        rosterDirty = true;
    }

    /// <summary>Create rows for new players, rename existing ones, destroy rows for players who left.</summary>
    private void SyncEntriesWithRoster()
    {
        var stillPresent = new HashSet<ulong>();

        if (subscribedGameManager != null)
        {
            foreach (PlayerEntry player in subscribedGameManager.Players)
            {
                stillPresent.Add(player.ClientId);

                if (!entries.TryGetValue(player.ClientId, out LBentry entry))
                {
                    if (entryPrefab == null)
                    {
                        Debug.LogError("[Leaderboard] Entry prefab is not assigned!");
                        return;
                    }

                    entry = Instantiate(entryPrefab, entryContainer);
                    entry.Init(player.ClientId);
                    entries.Add(player.ClientId, entry);
                }

                entry.SetName(player.Nickname.ToString());
            }
        }

        var toRemove = new List<ulong>();
        foreach (var pair in entries)
        {
            if (!stillPresent.Contains(pair.Key)) toRemove.Add(pair.Key);
        }

        foreach (ulong clientId in toRemove)
        {
            if (entries[clientId] != null) Destroy(entries[clientId].gameObject);
            entries.Remove(clientId);
        }
    }

    /// <summary>Re-read kills/deaths from each player's PlayerData and re-order the rows.</summary>
    private void RefreshStats()
    {
        nextStatsRefresh = Time.unscaledTime + statsRefreshInterval;
        if (entries.Count == 0 || subscribedGameManager == null) return;

        playerDataByClient.Clear();
        foreach (PlayerData data in subscribedGameManager.GetPlayerDatas())
        {
            playerDataByClient[data.OwnerClientId] = data;
        }

        sortBuffer.Clear();
        foreach (LBentry entry in entries.Values)
        {
            if (playerDataByClient.TryGetValue(entry.ClientId, out PlayerData data))
                entry.SetStats(data.Kills.Value, data.Deaths.Value);

            sortBuffer.Add(entry);
        }

        sortBuffer.Sort((a, b) =>
        {
            int aKills = GetKills(a), bKills = GetKills(b);
            if (aKills != bKills) return bKills.CompareTo(aKills);
            return GetDeaths(a).CompareTo(GetDeaths(b));
        });

        for (int i = 0; i < sortBuffer.Count; i++)
        {
            sortBuffer[i].transform.SetSiblingIndex(i);
        }
    }

    private int GetKills(LBentry entry) =>
        playerDataByClient.TryGetValue(entry.ClientId, out PlayerData data) ? data.Kills.Value : 0;

    private int GetDeaths(LBentry entry) =>
        playerDataByClient.TryGetValue(entry.ClientId, out PlayerData data) ? data.Deaths.Value : 0;
}
