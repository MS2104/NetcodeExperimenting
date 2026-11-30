using System.IO;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if NEW_INPUT_SYSTEM_INSTALLED
using UnityEngine.InputSystem.UI;
#endif

public class NetworkLobbyUI : MonoBehaviour
{
    [SerializeField] private Button m_StartHostButton;
    [SerializeField] private Button m_StartClientButton;
    [SerializeField] private Button m_JoinServerButton;
    [SerializeField] private CanvasGroup m_CanvasGroup;

    [Header("Connection")]
    [SerializeField] private string m_LocalAddress = "127.0.0.1";
    [Tooltip("Leave empty. The dedicated server address is read from StreamingAssets/" + ServerConfigFileName +
             " (not in git, copy " + ServerConfigExampleFileName + " to create it). A value here is only used when that file is missing.")]
    [SerializeField] private string m_RemoteServerAddress = "";
    [SerializeField] private ushort m_Port = 7777;

    [Header("Nickname Input")]
    [SerializeField] private TMP_InputField m_NicknameInput;

    [Header("Gameplay Scene")]
    [SerializeField] private string gameplaySceneName = "NGO_setup";

    private const string ServerConfigFileName = "server-config.json";
    private const string ServerConfigExampleFileName = "server-config.example.json";

    [System.Serializable]
    private class ServerConfig
    {
        public string remoteServerAddress;
    }

    void Awake()
    {
        if (!FindAnyObjectByType<EventSystem>())
        {
            var inputType = typeof(StandaloneInputModule);
#if ENABLE_INPUT_SYSTEM && NEW_INPUT_SYSTEM_INSTALLED
            inputType = typeof(InputSystemUIInputModule);
#endif
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), inputType);
            eventSystem.transform.SetParent(transform);
        }
    }

    void Start()
    {
        m_StartHostButton.onClick.AddListener(() => OnConnectionButtonClicked(true, m_LocalAddress));
        m_StartClientButton.onClick.AddListener(() => OnConnectionButtonClicked(false, m_LocalAddress));

        LoadServerConfig();
        if (m_JoinServerButton != null)
            m_JoinServerButton.onClick.AddListener(() => OnConnectionButtonClicked(false, m_RemoteServerAddress));

        SubscribeToNetworkEvents();
        SelectDefaultButton();
        ReactivateButtons();
    }

    // The server address is kept out of the repo: it lives in a local, gitignored StreamingAssets file.
    void LoadServerConfig()
    {
        string path = Path.Combine(Application.streamingAssetsPath, ServerConfigFileName);
        try
        {
            if (File.Exists(path))
            {
                var config = JsonUtility.FromJson<ServerConfig>(File.ReadAllText(path));
                if (config != null && !string.IsNullOrWhiteSpace(config.remoteServerAddress))
                    m_RemoteServerAddress = config.remoteServerAddress.Trim();
            }
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[NetworkLobbyUI] Could not read {path}: {e.Message}");
        }

        if (!HasRemoteServer())
            Debug.LogWarning($"[NetworkLobbyUI] No dedicated server address set. Copy StreamingAssets/{ServerConfigExampleFileName} " +
                             $"to {ServerConfigFileName} and fill in the address to enable Join Server.");
    }

    bool HasRemoteServer() => !string.IsNullOrWhiteSpace(m_RemoteServerAddress);

    // Controllers need a selected button to start navigating from
    void SelectDefaultButton()
    {
        if (EventSystem.current != null && m_StartHostButton != null)
            EventSystem.current.SetSelectedGameObject(m_StartHostButton.gameObject);
    }

    void OnConnectionButtonClicked(bool isHost, string address)
    {
        var transport = NetworkManager.Singleton != null
            ? NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport
            : null;
        if (transport != null)
        {
            // Host listens on the local address; clients connect to whichever address the button chose.
            transport.SetConnectionData(address, m_Port, isHost ? address : null);
            Debug.Log($"[NetworkLobbyUI] Connection address set to {address}:{m_Port}");
        }

        // Ensure PlayerSessionManager exists
        if (PlayerSessionManager.Instance == null)
        {
            var psm = new GameObject("PlayerSessionManager").AddComponent<PlayerSessionManager>();
            Debug.Log("[NetworkLobbyUI] Created PlayerSessionManager instance");
        }

        // Get nickname from input field and save to PlayerSessionManager
        if (m_NicknameInput != null && !string.IsNullOrWhiteSpace(m_NicknameInput.text))
        {
            string nickname = m_NicknameInput.text.Trim();
            PlayerSessionManager.Instance.SetPlayerNickname(nickname);
        }
        else
        {
            PlayerSessionManager.Instance.SetPlayerNickname("Player");
        }

        // Start host or client
        if (isHost)
        {
            StartHost();
        }
        else
        {
            StartClient();
        }
    }

    void SubscribeToNetworkEvents()
    {
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("[NetworkLobbyUI] NetworkManager.Singleton is null!");
            return;
        }

        NetworkManager.Singleton.OnClientDisconnectCallback += OnClientDisconnectCallback;
        NetworkManager.Singleton.OnTransportFailure += OnTransportFailure;
        NetworkManager.Singleton.OnServerStarted += OnServerStarted;
        NetworkManager.Singleton.OnClientConnectedCallback += OnClientConnectedSuccessfully;

        Debug.Log("[NetworkLobbyUI] Subscribed to network events.");
    }

    void OnServerStarted()
    {
        Debug.Log("[NetworkLobbyUI] Server started successfully.");
        DisableUI();
        LoadGameplayScene();
    }

    // Host loads the scene through NGO so clients are synchronized to it automatically.

    void OnClientConnectedSuccessfully(ulong clientId)
    {
        if (clientId != NetworkManager.Singleton.LocalClientId)
        {
            Debug.Log($"[NetworkLobbyUI] Remote client connected: {clientId}");
            return;
        }

        Debug.Log("[NetworkLobbyUI] Client connected successfully.");
        DisableUI();
    }

    void LoadGameplayScene()
    {
        if (!NetworkManager.Singleton.IsServer) return;

        Debug.Log($"[NetworkLobbyUI] Loading gameplay scene: {gameplaySceneName}");
        var status = NetworkManager.Singleton.SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
        if (status != SceneEventProgressStatus.Started)
        {
            Debug.LogError($"[NetworkLobbyUI] Failed to load '{gameplaySceneName}': {status}. Is it in Build Settings?");
        }
    }

    void OnClientDisconnectCallback(ulong clientId)
    {
        Debug.LogWarning($"[NetworkLobbyUI] Client disconnected or failed to connect: {clientId}");
        EnableUI();
    }

    void OnTransportFailure()
    {
        Debug.LogError("[NetworkLobbyUI] Transport failure detected!");
        ReactivateButtons();
    }

    void StartClient()
    {
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("[NetworkLobbyUI] NetworkManager.Singleton is null!");
            return;
        }

        string nickname = PlayerSessionManager.Instance.GetPlayerNickname();
        Debug.Log($"[NetworkLobbyUI] Starting client with nickname: {nickname}");

        bool success = NetworkManager.Singleton.StartClient();
        if (!success)
        {
            Debug.LogError("[NetworkLobbyUI] Failed to start client!");
            ReactivateButtons();
        }
        else
        {
            Debug.Log("[NetworkLobbyUI] Client startup call succeeded.");
            DeactivateButtons();
        }
    }

    void StartHost()
    {
        if (NetworkManager.Singleton == null)
        {
            Debug.LogError("[NetworkLobbyUI] NetworkManager.Singleton is null!");
            return;
        }

        string nickname = PlayerSessionManager.Instance.GetPlayerNickname();
        Debug.Log($"[NetworkLobbyUI] Starting host with nickname: {nickname}");

        bool success = NetworkManager.Singleton.StartHost();
        if (!success)
        {
            Debug.LogError("[NetworkLobbyUI] Failed to start host!");
            ReactivateButtons();
        }
        else
        {
            Debug.Log("[NetworkLobbyUI] Host started successfully.");
            DeactivateButtons();
        }
    }

    void DeactivateButtons()
    {
        m_StartHostButton.interactable = false;
        m_StartClientButton.interactable = false;
        if (m_JoinServerButton != null) m_JoinServerButton.interactable = false;
    }

    void ReactivateButtons()
    {
        m_StartHostButton.interactable = true;
        m_StartClientButton.interactable = true;
        if (m_JoinServerButton != null) m_JoinServerButton.interactable = HasRemoteServer();
    }

    void DisableUI()
    {
        gameObject.SetActive(false);
        Debug.Log("[NetworkLobbyUI] Connection UI disabled.");
    }

    void EnableUI()
    {
        gameObject.SetActive(true);
        ReactivateButtons();
        SelectDefaultButton();
        Debug.Log("[NetworkLobbyUI] Connection UI enabled.");
    }

    void OnDestroy()
    {
        if (NetworkManager.Singleton != null)
        {
            NetworkManager.Singleton.OnClientDisconnectCallback -= OnClientDisconnectCallback;
            NetworkManager.Singleton.OnTransportFailure -= OnTransportFailure;
            NetworkManager.Singleton.OnServerStarted -= OnServerStarted;
            NetworkManager.Singleton.OnClientConnectedCallback -= OnClientConnectedSuccessfully;
        }
    }
}
