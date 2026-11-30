using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persistent object that handles leaving a lobby and reacting to being disconnected.
/// Creates itself at startup, so no scene setup is required.
/// </summary>
public class NetworkSessionController : MonoBehaviour
{
    public const string MainMenuSceneName = "MainMenu";
    private const string HostClosedReason = "The host closed the lobby.";
    private const string ConnectionLostReason = "Connection to the host was lost.";
    private const float MessageSeconds = 8f;

    public static NetworkSessionController Instance { get; private set; }

    private NetworkManager subscribedManager;
    private bool leaving;
    private string message;
    private float messageHideTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        var go = new GameObject("NetworkSessionController");
        go.AddComponent<NetworkSessionController>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // The NetworkManager is destroyed and recreated when returning to the menu, so re-subscribe as needed.
    private void Update()
    {
        var current = NetworkManager.Singleton;
        if (current == subscribedManager) return;

        if (subscribedManager != null)
            subscribedManager.OnClientDisconnectCallback -= OnClientDisconnect;

        subscribedManager = current;

        if (subscribedManager != null)
            subscribedManager.OnClientDisconnectCallback += OnClientDisconnect;
    }

    /// <summary>
    /// Leave the lobby and return to the main menu. If this is the host, every client
    /// is disconnected with the given reason first.
    /// </summary>
    public void LeaveSession()
    {
        if (leaving) return;
        StartCoroutine(LeaveRoutine(HostClosedReason));
    }

    private IEnumerator LeaveRoutine(string reasonForOthers)
    {
        leaving = true;
        var manager = NetworkManager.Singleton;

        if (manager != null && manager.IsServer)
        {
            var clientIds = new List<ulong>(manager.ConnectedClientsIds);
            foreach (ulong clientId in clientIds)
            {
                if (clientId == manager.LocalClientId) continue;
                manager.DisconnectClient(clientId, reasonForOthers);
            }

            // Give the disconnect messages a moment to be sent before the transport shuts down
            yield return new WaitForSecondsRealtime(0.3f);
        }

        yield return ReturnToMenu(manager);
        leaving = false;
    }

    private void OnClientDisconnect(ulong clientId)
    {
        var manager = NetworkManager.Singleton;
        if (manager == null || leaving || manager.IsServer) return;
        if (clientId != manager.LocalClientId) return;

        string reason = string.IsNullOrEmpty(manager.DisconnectReason) ? ConnectionLostReason : manager.DisconnectReason;
        ShowMessage($"Disconnected: {reason}");

        // A failed connection attempt from the menu stays on the menu
        if (SceneManager.GetActiveScene().name == MainMenuSceneName) return;

        leaving = true;
        StartCoroutine(ReturnToMenuAfterDisconnect(manager));
    }

    private IEnumerator ReturnToMenuAfterDisconnect(NetworkManager manager)
    {
        yield return ReturnToMenu(manager);
        leaving = false;
    }

    private IEnumerator ReturnToMenu(NetworkManager manager)
    {
        if (manager != null)
        {
            manager.Shutdown();
            while (manager != null && manager.ShutdownInProgress)
                yield return null;

            // MainMenu contains its own NetworkManager; remove the persisted one so it isn't duplicated
            if (manager != null)
                Destroy(manager.gameObject);
        }

        yield return null;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SceneManager.LoadScene(MainMenuSceneName);
    }

    private void ShowMessage(string text)
    {
        message = text;
        messageHideTime = Time.realtimeSinceStartup + MessageSeconds;
        Debug.LogWarning($"[NetworkSessionController] {text}");
    }

    private void OnGUI()
    {
        if (string.IsNullOrEmpty(message)) return;

        if (Time.realtimeSinceStartup > messageHideTime)
        {
            message = null;
            return;
        }

        const float width = 420f;
        const float height = 120f;
        var rect = new Rect((Screen.width - width) * 0.5f, 40f, width, height);

        GUILayout.BeginArea(rect, GUI.skin.box);
        GUILayout.FlexibleSpace();
        GUILayout.Label(message, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, fontSize = 16 });
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("OK")) message = null;
        GUILayout.EndArea();
    }
}
