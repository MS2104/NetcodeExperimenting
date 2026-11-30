using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Put this on the Exit button. Leaves the lobby and returns to the main menu.
/// </summary>
[RequireComponent(typeof(Button))]

public class LeaveGameButton : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClicked);
    }

    private void OnClicked()
    {
        if (NetworkSessionController.Instance == null)
        {
            Debug.LogError("[LeaveGameButton] NetworkSessionController is missing!");
            return;
        }

        NetworkSessionController.Instance.LeaveSession();
    }
}
