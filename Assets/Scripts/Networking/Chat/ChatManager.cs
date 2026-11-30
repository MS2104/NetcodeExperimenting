using Unity.Netcode;
using UnityEngine;
using TMPro;

public class ChatManager : NetworkBehaviour
{
    public static ChatManager Singleton;
    PlayerSessionManager playerSessionManager;

    [SerializeField] ChatMessage chatMessagePrefab;
    [SerializeField] CanvasGroup chatContent;
    [SerializeField] TMP_InputField chatInputField;

    public string playerName = null; // This will be set from the PlayerSessionManager

    private void Awake()
    {
        playerName = PlayerSessionManager.Instance != null ? PlayerSessionManager.Instance.m_PlayerNickname : "Player";
    }

    private void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.enterKey.wasPressedThisFrame && !string.IsNullOrEmpty(chatInputField.text))
        {
            SendMessageToServer(chatInputField.text, playerName);
            chatInputField.text = "";
        }

    }

    public void SendMessageToServer(string _message, string _fromWho = null)
    {
        if (string.IsNullOrWhiteSpace(_message)) return;

        string S = _fromWho == null ? _message : _fromWho + ": " + _message;
    }
}
