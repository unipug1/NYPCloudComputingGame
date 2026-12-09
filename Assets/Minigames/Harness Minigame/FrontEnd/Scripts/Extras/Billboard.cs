using UnityEngine;

// A company billboard on the map: press E to read it.
// Opens a big card: name + logo + one-line intro at the top, then an in-depth read you can scroll
// (mouse wheel, scrollbar, W/S or arrow keys). Close unlocks after lockSeconds; it never closes by itself.
// Text lives in OHContent.Companies. Drop the company's logo into 'logo'. Placed by Tools > Gameplay > Build Map Gameplay.
public class Billboard : MonoBehaviour
{
    public string companyName = "Company";
    [TextArea(2, 4)] public string description = "What the company does, in 1-2 lines.";
    [TextArea(8, 30)] public string details = "";
    public Sprite logo;
    public Color color = new Color32(245, 192, 74, 255);
    [Range(0, 20)] public float lockSeconds = 3f;

    public void Open()
    {
        if (OHPopup.IsOpen) return;
        if (string.IsNullOrEmpty(details)) OHPopup.Show(companyName, description, logo, lockSeconds, 0f, "Close", null, color);
        else OHPopup.ShowScroll(companyName, description, details, logo, lockSeconds, "Close", null, color);
    }
}
