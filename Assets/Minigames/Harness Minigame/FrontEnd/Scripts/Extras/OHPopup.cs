using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A simple pop-up card built from code (works in any scene, no prefab needed).
// Used for: controls help, "Did you know?", company billboards, Winner Room messages.
//   OHPopup.Show("TITLE", "body text", logoSprite, lockSeconds, autoCloseSeconds, "OK", onClosed, accentColour);
// lockSeconds: the button stays locked (with a countdown) this long.
// autoCloseSeconds: closes by itself after this long (0 = stays until closed).
// Close with the button, Space or Enter (not E, so it doesn't also talk to an NPC).
public class OHPopup : MonoBehaviour
{
    public static OHPopup Current { get; private set; }
    public static bool IsOpen => Current != null;
    public static TMP_FontAsset Font;          // optional, set by OHTheme in the scene

    static readonly Color Navy = new Color32(20, 27, 46, 255);
    static readonly Color Ink = new Color32(11, 15, 28, 255);
    static readonly Color Cream = new Color32(251, 246, 233, 255);
    static readonly Color Amber = new Color32(245, 192, 74, 255);
    static readonly Color Muted = new Color32(174, 184, 218, 255);

    Action onClose;
    float lockFor, autoClose, shownAt;
    Button button;
    Image buttonImage;
    TextMeshProUGUI buttonLabel, timerText;
    string buttonText;
    bool closed;
    PlayerMovement blockedPlayer;

    // typewriter
    public static float TypeSecondsPerChar = 0.022f;
    TextMeshProUGUI bodyText;
    int shown, total;
    float nextAt;
    bool typing;
    string voice;

    public static OHPopup Show(string title, string body, Sprite image = null, float lockSeconds = 0f, float autoCloseSeconds = 0f,
        string buttonText = "OK", Action onClose = null, Color? accent = null)
        => Create(title, body, null, image, lockSeconds, autoCloseSeconds, buttonText, onClose, accent);

    // A bigger card with a scrollable read underneath the intro (company billboards).
    // Scroll with the mouse wheel, the scrollbar, W/S, the arrow keys or Page Up/Down. Never closes by itself.
    public static OHPopup ShowScroll(string title, string intro, string details, Sprite image = null, float lockSeconds = 0f,
        string buttonText = "Close", Action onClose = null, Color? accent = null)
        => Create(title, intro, details ?? "", image, lockSeconds, 0f, buttonText, onClose, accent);

    // A yes/no card: the main (right) button is the default (Space / Enter), the left one is the other choice.
    public static OHPopup Ask(string title, string body, string yesText, string noText, Action onYes, Action onNo, Color? accent = null)
    {
        var p = Create(title, body, null, null, 0f, 0f, yesText, onYes, accent);
        p.AddSecondButton(noText, onNo);
        return p;
    }

    void AddSecondButton(string text, Action onNo)
    {
        var main = (RectTransform)button.transform;
        main.anchoredPosition = new Vector2(220, 70);
        main.sizeDelta = new Vector2(400, 84);
        var rt = Rect("Button2", main.parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-220, 70), new Vector2(400, 84));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = new Color32(58, 70, 104, 255);
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(() =>
        {
            if (typing) { FinishTyping(); return; }
            Close(false);
            onNo?.Invoke();
        });
        var l = Text("Label", rt, text, 32, Cream, TextAlignmentOptions.Center);
        Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;
    }

    static OHPopup Create(string title, string body, string details, Sprite image, float lockSeconds, float autoCloseSeconds,
        string buttonText, Action onClose, Color? accent)
    {
        if (Current != null) Current.Close(false);

        var go = new GameObject("[Popup] " + title, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        EnsureEventSystem();

        var p = go.AddComponent<OHPopup>();
        if (details != null) p.BuildScroll(title, body, details, image, accent ?? Amber, buttonText);
        else p.Build(title, body, image, accent ?? Amber, buttonText);
        p.lockFor = 0f; // No 3-2-1 countdown lock on read/help popups
        p.autoClose = autoCloseSeconds > 0 ? autoCloseSeconds : 0;
        p.onClose = onClose;
        p.shownAt = Time.unscaledTime;
        p.voice = title;
        Current = p;
        // No typewriter effect on non-dialogue info/help/billboard cards (instant readable text)

        var pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null && !pm.IsMovementBlocked) { pm.SetMovementBlocked(true); p.blockedPlayer = pm; }
        p.Refresh();
        return p;
    }

    void Build(string title, string body, Sprite image, Color accent, string btnText)
    {
        buttonText = btnText;
        var dim = Rect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f);

        float w = image != null ? 1180 : 1040;
        var border = Rect("Border", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(w + 12, 652));
        border.gameObject.AddComponent<Image>().color = accent;
        var panel = Rect("Panel", border, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -12));
        panel.gameObject.AddComponent<Image>().color = Navy;

        var t = Text("Title", panel, title, 46, accent, TextAlignmentOptions.Center);
        Place(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -28), new Vector2(-40, -110));
        t.fontStyle = FontStyles.Bold;

        float left = 56;
        if (image != null)
        {
            var frame = Rect("ImageFrame", panel, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(56 + 130, 20), new Vector2(260, 260));
            frame.gameObject.AddComponent<Image>().color = Cream;
            var img = Rect("Image", frame, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-24, -24)).gameObject.AddComponent<Image>();
            img.sprite = image; img.preserveAspect = true;
            left = 56 + 260 + 40;
        }

        var b = Text("Body", panel, body, 34, Cream, TextAlignmentOptions.MidlineLeft);
        Place(b.rectTransform, new Vector2(0, 0), new Vector2(1, 1), new Vector2(left, 140), new Vector2(-56, -130));
        b.enableAutoSizing = true; b.fontSizeMin = 22; b.fontSizeMax = 34;
        b.lineSpacing = 8;
        bodyText = b;

        var btnRT = Rect("Button", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(380, 84));
        buttonImage = btnRT.gameObject.AddComponent<Image>();
        buttonImage.color = accent;
        button = btnRT.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(OnButton);
        buttonLabel = Text("Label", btnRT, btnText, 32, Ink, TextAlignmentOptions.Center);
        Place(buttonLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        buttonLabel.fontStyle = FontStyles.Bold;

        timerText = Text("Timer", panel, "", 24, Muted, TextAlignmentOptions.BottomRight);
        Place(timerText.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-300, 20), new Vector2(-24, 60));
    }

    // ---------------- scroll mode ----------------
    ScrollRect scroll;

    void BuildScroll(string title, string intro, string details, Sprite image, Color accent, string btnText)
    {
        buttonText = btnText;
        var dim = Rect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.65f);

        var border = Rect("Border", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1520, 950));
        border.gameObject.AddComponent<Image>().color = accent;
        var panel = Rect("Panel", border, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -12));
        panel.gameObject.AddComponent<Image>().color = Navy;

        // header: logo + name + one-line intro
        float left = 48;
        if (image != null)
        {
            var frame = Rect("ImageFrame", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48 + 80, -40 - 80), new Vector2(160, 160));
            frame.gameObject.AddComponent<Image>().color = Cream;
            var img = Rect("Image", frame, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, -20)).gameObject.AddComponent<Image>();
            img.sprite = image; img.preserveAspect = true;
            left = 48 + 160 + 32;
        }
        else
        {
            var bar = Rect("AccentBar", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48 + 6, -40 - 80), new Vector2(12, 150));
            bar.gameObject.AddComponent<Image>().color = accent;
            left = 48 + 12 + 28;
        }
        var t = Text("Title", panel, title, 50, accent, TextAlignmentOptions.BottomLeft);
        Place(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(left, -105), new Vector2(-48, -32));
        t.fontStyle = FontStyles.Bold;
        t.enableAutoSizing = true; t.fontSizeMin = 30; t.fontSizeMax = 50;
        var b = Text("Intro", panel, intro, 30, Cream, TextAlignmentOptions.TopLeft);
        Place(b.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(left, -205), new Vector2(-48, -112));
        b.fontStyle = FontStyles.Italic;
        b.enableAutoSizing = true; b.fontSizeMin = 20; b.fontSizeMax = 30;
        bodyText = b;

        // scroll area
        var area = Rect("ScrollArea", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Place(area, Vector2.zero, Vector2.one, new Vector2(40, 140), new Vector2(-40, -230));
        area.gameObject.AddComponent<Image>().color = Ink;
        scroll = area.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;
        scroll.inertia = true; scroll.decelerationRate = 0.12f;

        var viewport = Rect("Viewport", area, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Place(viewport, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(-34, 0));
        viewport.gameObject.AddComponent<RectMask2D>();
        var vpImg = viewport.gameObject.AddComponent<Image>(); vpImg.color = new Color(0, 0, 0, 0.01f);   // catches the mouse wheel
        scroll.viewport = viewport;

        var d = Text("Details", viewport, details, 30, Cream, TextAlignmentOptions.TopLeft);
        var drt = d.rectTransform;
        drt.anchorMin = new Vector2(0, 1); drt.anchorMax = new Vector2(1, 1); drt.pivot = new Vector2(0.5f, 1);
        drt.offsetMin = new Vector2(36, 0); drt.offsetMax = new Vector2(-24, 0);
        drt.anchoredPosition = new Vector2(drt.anchoredPosition.x, 0);
        d.lineSpacing = 6;
        d.margin = new Vector4(0, 28, 0, 28);
        d.richText = true;
        var fit = d.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        scroll.content = drt;

        // scrollbar
        var sbRT = Rect("Scrollbar", area, new Vector2(1, 0), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        sbRT.pivot = new Vector2(1, 0.5f);
        sbRT.offsetMin = new Vector2(-26, 10); sbRT.offsetMax = new Vector2(-8, -10);
        var sbBg = sbRT.gameObject.AddComponent<Image>(); sbBg.color = new Color32(40, 50, 80, 255);
        var slide = Rect("Sliding Area", sbRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var handle = Rect("Handle", slide, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var hImg = handle.gameObject.AddComponent<Image>(); hImg.color = accent;
        var sb = sbRT.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle; sb.targetGraphic = hImg;
        sb.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = sb;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        LayoutRebuilder.ForceRebuildLayoutImmediate(drt);
        scroll.verticalNormalizedPosition = 1f;

        // button + hint
        var btnRT = Rect("Button", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(380, 84));
        buttonImage = btnRT.gameObject.AddComponent<Image>();
        buttonImage.color = accent;
        button = btnRT.gameObject.AddComponent<Button>();
        button.targetGraphic = buttonImage;
        button.onClick.AddListener(OnButton);
        buttonLabel = Text("Label", btnRT, btnText, 32, Ink, TextAlignmentOptions.Center);
        Place(buttonLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        buttonLabel.fontStyle = FontStyles.Bold;

        timerText = Text("Hint", panel, "", 24, Muted, TextAlignmentOptions.MidlineRight);
        Place(timerText.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-520, 40), new Vector2(-48, 100));
    }

    void ScrollKeys()
    {
        if (scroll == null || scroll.content == null || scroll.viewport == null) return;
        float dir = 0, page = 0;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir -= 1;
            if (kb.pageUpKey.wasPressedThisFrame) page += 1;
            if (kb.pageDownKey.wasPressedThisFrame) page -= 1;
        }
#else
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) dir += 1;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) dir -= 1;
        if (Input.GetKeyDown(KeyCode.PageUp)) page += 1;
        if (Input.GetKeyDown(KeyCode.PageDown)) page -= 1;
#endif
        float extra = scroll.content.rect.height - scroll.viewport.rect.height;
        if (extra <= 1f || (dir == 0 && page == 0)) return;
        float px = dir * 900f * Time.unscaledDeltaTime + page * scroll.viewport.rect.height * 0.85f;
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + px / extra);
    }

    void StartTyping()
    {
        if (bodyText == null || TypeSecondsPerChar <= 0) return;
        bodyText.ForceMeshUpdate();
        total = bodyText.textInfo.characterCount;
        shown = 0;
        bodyText.maxVisibleCharacters = 0;
        nextAt = Time.unscaledTime + 0.15f;
        typing = total > 0;
    }

    void FinishTyping()
    {
        typing = false;
        if (bodyText != null) bodyText.maxVisibleCharacters = 99999;
    }

    void OnButton()
    {
        if (typing) { FinishTyping(); return; }
        Close(true);
    }

    void Update()
    {
        if (closed) return;
        if (typing)
        {
            if (SubmitPressed()) { FinishTyping(); return; }
            while (typing && Time.unscaledTime >= nextAt)
            {
                shown++;
                bodyText.maxVisibleCharacters = shown;
                char c = shown - 1 < bodyText.textInfo.characterInfo.Length ? bodyText.textInfo.characterInfo[shown - 1].character : ' ';
                TypeSound.Tick(c, shown, voice);
                nextAt += TypeSecondsPerChar + TypeSound.PauseAfter(c) * 0.6f;
                if (shown >= total) typing = false;
            }
        }
        ScrollKeys();
        float age = Time.unscaledTime - shownAt;
        if (autoClose > 0 && age >= autoClose) { Close(true); return; }
        Refresh();
        if (age >= lockFor && SubmitPressed()) Close(true);
    }

    void Refresh()
    {
        float age = Time.unscaledTime - shownAt;
        bool locked = age < lockFor;
        button.interactable = !locked;
        buttonImage.color = new Color(buttonImage.color.r, buttonImage.color.g, buttonImage.color.b, locked ? 0.45f : 1f);
        buttonLabel.text = locked ? buttonText + " (" + Mathf.CeilToInt(lockFor - age) + ")" : buttonText;
        if (scroll != null)
        {
            bool more = scroll.content != null && scroll.viewport != null
                && scroll.content.rect.height > scroll.viewport.rect.height + 1f && scroll.verticalNormalizedPosition > 0.01f;
            timerText.text = more ? "Scroll for more  (mouse wheel / W S)" : "";
        }
        else timerText.text = autoClose > 0 ? "closes in " + Mathf.CeilToInt(autoClose - age) + "s" : "";
    }

    public void Close(bool runCallback)
    {
        if (closed) return;
        closed = true;
        if (Current == this) Current = null;
        if (blockedPlayer != null) blockedPlayer.SetMovementBlocked(false);
        Destroy(gameObject);
        if (runCallback) onClose?.Invoke();
    }

    static bool SubmitPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        return kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    // ---------------- tiny UI helpers (also used by other open-house scripts) ----------------
    public static RectTransform Rect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    // offsets from the anchors: min = (left, bottom), max = (right, top) like RectTransform.offsetMin/Max
    public static void Place(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
    }

    public static TextMeshProUGUI Text(string name, Transform parent, string s, float size, Color c, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = s; t.fontSize = size; t.color = c; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false; t.richText = true;
        return t;
    }

    public static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
    }
}
