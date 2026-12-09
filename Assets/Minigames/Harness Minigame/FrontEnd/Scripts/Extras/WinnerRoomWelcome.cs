using UnityEngine;

// Inside the Winner Room: a congratulations card the first time you walk in
public class WinnerRoomWelcome : MonoBehaviour
{
    public Bounds area;
    static bool shown;

    void Update()
    {
        if (!WinnerRoom.Unlocked) { shown = false; return; }            // new visitor: show it again next time
        if (shown || OHPopup.IsOpen) return;
        var p = GameObject.FindWithTag("Player");
        if (p == null) return;
        var pos = p.transform.position; pos.z = area.center.z;
        if (!area.Contains(pos)) return;
        shown = true;
        OHPopup.Show("YOU RESTORED THE NYP CLOUD!",
            "Amazing work - every cloud service is back online!\n\n" +
            "Welcome to the <b>Hall of Fame</b>. The trophies are yours, and each doorway leads to a School of IT course.\n\n" +
            (EndGameFlow.HallLocked ? "You have a few minutes to look around before the game resets for the next visitor." : "Have a look around!"),
            null, 2f, 0f, "Explore", null, new Color32(255, 204, 64, 255));
    }
}
