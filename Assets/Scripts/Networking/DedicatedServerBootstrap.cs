using System.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>
/// Starts the server automatically in headless (batch mode) player builds, where there is
/// no one to click a menu button. Creates itself at startup, so no scene setup is required.
/// Loading the gameplay scene is handled by NetworkLobbyUI's OnServerStarted.
/// </summary>
public class DedicatedServerBootstrap : MonoBehaviour
{
    // Must match the port on NetworkLobbyUI in the MainMenu scene.
    private const ushort Port = 7777;
    private const string ListenAddress = "0.0.0.0";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Application.isEditor || !Application.isBatchMode) return;

        new GameObject("DedicatedServerBootstrap").AddComponent<DedicatedServerBootstrap>();
    }

    private IEnumerator Start()
    {
        // Wait a frame so NetworkLobbyUI.Start has subscribed to OnServerStarted
        yield return null;

        var manager = NetworkManager.Singleton;
        var transport = manager != null ? manager.NetworkConfig.NetworkTransport as UnityTransport : null;
        if (transport == null)
        {
            Debug.LogError("[DedicatedServer] No NetworkManager with a UnityTransport in the startup scene.");
            Application.Quit(1);
            yield break;
        }

        transport.SetConnectionData("127.0.0.1", Port, ListenAddress);

        if (!manager.StartServer())
        {
            Debug.LogError($"[DedicatedServer] Failed to start on {ListenAddress}:{Port}");
            Application.Quit(1);
            yield break;
        }

        Debug.Log($"[DedicatedServer] Listening on UDP {ListenAddress}:{Port}");
        Destroy(gameObject);
    }
}
