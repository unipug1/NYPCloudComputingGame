using TMPro;
using UnityEngine;
using UnityEngine.UI;

// On the map: shows the goal + keybinds the first time the game starts (after the home screen),
// and keeps a sleek compact pixel [H] HELP keycap button in the bottom-left (instead of a wide text bar).
public class ControlsTutorial : MonoBehaviour
{
    static bool shownThisSession;
    public bool showOnFirstStart = true;

    GameObject strip;
    RectTransform btnRect;
    RectTransform labelRect;
    GameObject keyCapObj;
    Vector2 restPos;
    bool lastMobileMode;

    void OnEnable() { FrontEndUI.OnGameStarted += OnGameStarted; }
    void OnDisable() { FrontEndUI.OnGameStarted -= OnGameStarted; }

    void Start()
    {
        BuildCompactHelpButton();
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
        OHPopup.Show(OHContent.GoalTitle, OHContent.Controls, null, 0f, 0f, "Let's go!");
    }

    void Update()
    {
        bool homeOpen = FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy;
        bool dialogueOpen = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        bool mapOpen = PauseMenu.MapOpen;
        bool show = !homeOpen && !dialogueOpen && !mapOpen && !OHPopup.IsOpen;

        if (strip != null)
        {
            bool mobile = MobileControls.IsMobileActive;
            if (btnRect != null && mobile != lastMobileMode)
            {
                lastMobileMode = mobile;
                ApplyResponsiveHelpLayout(mobile);
            }
            strip.SetActive(!homeOpen);
            if (btnRect != null)
            {
                Vector2 hiddenOffset = mobile ? new Vector2(0f, -120f) : new Vector2(-220f, 0f);
                Vector2 target = show ? restPos : (restPos + hiddenOffset);
                float k = 1f - Mathf.Exp(-10f * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
                btnRect.anchoredPosition = Vector2.Lerp(btnRect.anchoredPosition, target, k);
            }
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

    // Compact pixel [H] HELP button in bottom-left (replaces the wide text bar; M is on the Minimap!)
    void BuildCompactHelpButton()
    {
        var go = new GameObject("Help Keycap", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30;
        var s = go.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;

        restPos = new Vector2(96f, 44f);
        btnRect = OHPopup.Rect("HelpBtn", go.transform, Vector2.zero, Vector2.zero, restPos + new Vector2(-220f, 0f), new Vector2(148f, 48f));
        var img = btnRect.gameObject.AddComponent<Image>();
        var btnSpr = Resources.Load<Sprite>("PixelHUD/hud_btn_slate");
        if (btnSpr != null) { img.sprite = btnSpr; img.type = Image.Type.Sliced; img.color = Color.white; }
        else img.color = new Color32(44, 53, 96, 255);

        var btn = btnRect.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(Show);

        // Keycap badge [H] on left side
        var keySpr = Resources.Load<Sprite>("PixelHUD/hud_keycap");
        var kc = OHPopup.Rect("KeyH", btnRect, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26f, 0f), new Vector2(34f, 34f));
        var kimg = kc.gameObject.AddComponent<Image>();
        if (keySpr != null) { kimg.sprite = keySpr; kimg.type = Image.Type.Sliced; kimg.color = Color.white; }
        else kimg.color = new Color32(11, 15, 28, 255);
        var kt = OHPopup.Text("H", kc, "H", 22, new Color32(245, 192, 74, 255), TextAlignmentOptions.Center);
        OHPopup.Place(kt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        kt.fontStyle = FontStyles.Bold;

        var lbl = OHPopup.Text("Label", btnRect, "HELP", 24, new Color32(251, 246, 233, 255), TextAlignmentOptions.Center);
        OHPopup.Place(lbl.rectTransform, Vector2.zero, Vector2.one, new Vector2(44f, 0f), new Vector2(-8f, 0f));
        lbl.fontStyle = FontStyles.Bold;

        keyCapObj = kc.gameObject;
        labelRect = lbl.rectTransform;
        lastMobileMode = MobileControls.IsMobileActive;
        ApplyResponsiveHelpLayout(lastMobileMode);

        strip = go;
        strip.SetActive(false);
    }

    void ApplyResponsiveHelpLayout(bool mobile)
    {
        if (btnRect == null) return;
        if (keyCapObj != null) keyCapObj.SetActive(!mobile);

        if (mobile)
        {
            float safeBottom = Screen.height > 0 ? (Screen.safeArea.yMin / Screen.height) * 1080f : 0f;
            btnRect.anchorMin = new Vector2(0.5f, 0f);
            btnRect.anchorMax = new Vector2(0.5f, 0f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            restPos = new Vector2(0f, 52f + safeBottom);
            btnRect.sizeDelta = new Vector2(144f, 56f);
            if (labelRect != null) OHPopup.Place(labelRect, Vector2.zero, Vector2.one, new Vector2(8f, 0f), new Vector2(-8f, 0f));
        }
        else
        {
            btnRect.anchorMin = Vector2.zero;
            btnRect.anchorMax = Vector2.zero;
            btnRect.pivot = new Vector2(0.5f, 0.5f);
            restPos = new Vector2(96f, 44f);
            btnRect.sizeDelta = new Vector2(148f, 48f);
            if (labelRect != null) OHPopup.Place(labelRect, Vector2.zero, Vector2.one, new Vector2(44f, 0f), new Vector2(-8f, 0f));
        }
    }
}
