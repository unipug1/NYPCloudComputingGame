using TMPro;
using UnityEngine;
using UnityEngine.UI;

// On the map: shows the goal + all the keybinds the first time the game starts (after the home screen),
// keeps a small controls strip on screen, and H opens the help again.
// Added by Tools > Gameplay > Build Map Gameplay (newmap).
public class ControlsTutorial : MonoBehaviour
{
    static bool shownThisSession;
    public bool showOnFirstStart = true;
    GameObject strip;

    void OnEnable() { FrontEndUI.OnGameStarted += OnGameStarted; }
    void OnDisable() { FrontEndUI.OnGameStarted -= OnGameStarted; }

    void Start()
    {
        BuildStrip();
        // no home screen in this scene (or already past it): show straight away
        var fe = FindFirstObjectByType<FrontEndUI>();
        if (fe == null || fe.frontEndRoot == null || !fe.frontEndRoot.activeInHierarchy) OnGameStarted();
    }

    void OnGameStarted()
    {
        if (strip != null) strip.SetActive(true);
        if (!showOnFirstStart || shownThisSession) return;
        shownThisSession = true;
        Show();
    }

    public void Show()
    {
        if (OHPopup.IsOpen) return;
        OHPopup.Show(OHContent.GoalTitle, OHContent.Controls, null, 2f, 0f, "Let's go!");
    }

    void Update()
    {
        if (strip != null)
        {
            var fe = FrontEndUI.Instance;
            strip.SetActive(fe == null || fe.frontEndRoot == null || !fe.frontEndRoot.activeInHierarchy);
        }
        if (OHPopup.IsOpen) return;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool h = kb != null && kb.hKey.wasPressedThisFrame;
#else
        bool h = Input.GetKeyDown(KeyCode.H);
#endif
        if (h && !TypingGuard.IsTyping) Show();
    }

    // small always-on reminder (bottom left) - playtesters never found the M map
    void BuildStrip()
    {
        var go = new GameObject("Controls Strip", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;

        var bg = OHPopup.Rect("Bar", go.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(410, 34), new Vector2(780, 48));
        var img = bg.gameObject.AddComponent<Image>(); img.color = new Color32(11, 15, 28, 200);
        var btn = bg.gameObject.AddComponent<Button>(); btn.targetGraphic = img; btn.onClick.AddListener(Show);
        var t = OHPopup.Text("Text", bg, OHContent.ControlsStrip, 24, new Color32(251, 246, 233, 255), TextAlignmentOptions.Center);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        strip = go;
        strip.SetActive(false);
    }
}
