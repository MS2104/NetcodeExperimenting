using UnityEngine;

public class PlayerSessionManager : MonoBehaviour
{
    public static PlayerSessionManager Instance { get; private set; }

    [SerializeField] public string m_PlayerNickname = "Player";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Debug.Log("[PlayerSessionManager] Initialized and set to DontDestroyOnLoad");
    }

    public void SetPlayerNickname(string nickname)
    {
        if (!string.IsNullOrWhiteSpace(nickname))
        {
            m_PlayerNickname = nickname.Trim();
            Debug.Log($"[PlayerSessionManager] Nickname set to: {m_PlayerNickname}");
        }
    }

    public string GetPlayerNickname()
    {
        return m_PlayerNickname;
    }

    public void ResetSession()
    {
        m_PlayerNickname = "Player";
        Debug.Log("[PlayerSessionManager] Session reset");
    }
}
