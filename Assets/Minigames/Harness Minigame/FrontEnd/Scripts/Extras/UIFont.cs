using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// One font for ALL game text: Pixelify Sans SemiBold (a clean, readable pixel font).
// Every TextMeshPro text - scene UI, pop-ups made in code, minigames, NPC name tags - is switched to it
// when a scene loads and twice a second after that (for texts made later).
// The font file is Assets/Resources/OHFont SDF.asset (copied from File Transfer Minigame/Fonts by UIFontSetup.cs).
// To use a different font: replace that asset (keep the name), or set Enabled = false to keep each text's own font.
public class UIFont : MonoBehaviour
{
    public const string ResourceName = "OHFont SDF";
    public static bool Enabled = true;
    public static TMP_FontAsset Font { get; private set; }
    float next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        if (!Enabled) return;
        Font = Resources.Load<TMP_FontAsset>(ResourceName);
        if (Font == null) { Debug.LogWarning("[UIFont] Assets/Resources/" + ResourceName + " not found - texts keep their own fonts."); return; }
        OHPopup.Font = Font;
        var go = new GameObject("[UIFont]");
        DontDestroyOnLoad(go);
        go.AddComponent<UIFont>();
        SceneManager.sceneLoaded += (s, m) => ApplyAll();
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.5f;
        ApplyAll();
    }

    public static void ApplyAll()
    {
        if (!Enabled || Font == null) return;
        foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.font != Font) t.font = Font;
    }
}
