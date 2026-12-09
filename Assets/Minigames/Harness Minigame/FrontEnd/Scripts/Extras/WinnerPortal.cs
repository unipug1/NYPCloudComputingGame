using UnityEngine;

// The portal in the lobby (Interactable -> On Interact -> Go)
public class WinnerPortal : MonoBehaviour
{
    public Transform arrivalPoint;

    public void Go()
    {
        if (OHPopup.IsOpen) return;
        if (!WinnerRoom.Unlocked)
        {
            OHPopup.Show("WINNER ROOM - LOCKED",
                "Finish all 4 quests to restore the NYP Cloud and unlock the Winner Room.\n\nClick a quest on the left to jump to it.",
                null, 0f, 0f, "OK");
            return;
        }
        if (arrivalPoint != null) PlayerTeleport.To(arrivalPoint.position, WinnerRoom.AreaName);
    }
}
