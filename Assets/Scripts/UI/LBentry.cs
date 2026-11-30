using TMPro;
using UnityEngine;

/// <summary>
/// One row on the leaderboard. Purely local UI: the Leaderboard creates, fills and destroys these
/// on every client from the synced GameManager.Players roster, so it doesn't need to be networked.
/// </summary>
public class LBentry : MonoBehaviour
{
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text killCountText;
    [SerializeField] private TMP_Text deathCountText;

    public ulong ClientId { get; private set; }

    public void Init(ulong clientId)
    {
        ClientId = clientId;
    }

    public void SetName(string nickname)
    {
        if (nameText != null) nameText.text = nickname;
    }

    public void SetStats(int kills, int deaths)
    {
        if (killCountText != null) killCountText.text = kills.ToString();
        if (deathCountText != null) deathCountText.text = deaths.ToString();
    }
}
