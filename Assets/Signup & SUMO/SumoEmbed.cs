using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// SUMO inside the game's own UI: a game panel (title, "Open in new tab", "Back to game") whose content area
// shows the SUMO website. In the web build the site is placed exactly over that area (SumoEmbed.jslib);
// a browser can't draw a website INTO the game's pixels, so this is as built-in as WebGL allows.
// In the editor the panel shows a note and the site opens in your browser.
// If sumo.nypcloud.com doesn't allow being shown inside other sites, the area stays blank:
// "Open in new tab" still works (and the prompt is already on the clipboard).
public class SumoEmbed : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void SumoEmbed_Show(string url, float x, float y, float w, float h);
    [DllImport("__Internal")] static extern void SumoEmbed_Hide();
    [DllImport("__Internal")] static extern void SumoEmbed_OpenTab(string url);
#endif

    static readonly Color Navy = new Color32(20, 27, 46, 255), Ink = new Color32(11, 15, 28, 255),
        Cream = new Color32(251, 246, 233, 255), Amber = new Color32(245, 192, 74, 255), Slate = new Color32(58, 70, 104, 255),
        Muted = new Color32(174, 184, 218, 255);

    public static SumoEmbed Current { get; private set; }
    public static bool IsOpen => Current != null;

    string url;
    RectTransform content;
    Rect lastSent = new Rect(-1, -1, -1, -1);

    public static void Open(string url, string title = "SUMO  -  build your website with AI")
    {
        if (Current != null) Current.Close();
        var go = new GameObject("[SUMO]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;   // above the HUD + pause button
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var s = go.AddComponent<SumoEmbed>();
        s.url = url;
        s.Build(title);
        Current = s;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (SumoSettings.Embeddable) WebGLInput.captureAllKeyboardInput = false;     // typing goes to SUMO
#else
        if (SumoSettings.Embeddable) Application.OpenURL(url);
#endif
    }

    void Build(string title)
    {
        var dim = OHPopup.Rect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);

        var border = OHPopup.Rect("Border", transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-60, -60));
        border.gameObject.AddComponent<Image>().color = Amber;
        var panel = OHPopup.Rect("Panel", border, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10));
        panel.gameObject.AddComponent<Image>().color = Navy;

        var t = OHPopup.Text("Title", panel, title, 36, Amber, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(t.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -84), new Vector2(-560, -12));
        t.fontStyle = FontStyles.Bold;

        Button(panel, "Back to game", new Vector2(-134, -48), 240, Amber, Ink, Close);
        if (!SumoSettings.Embeddable) { BuildCard(panel); return; }
        Button(panel, "Open in new tab", new Vector2(-400, -48), 270, Slate, Cream, OpenTab);

        var hint = OHPopup.Text("Hint", panel, "Your prompt is already copied - if SUMO doesn't fill it in, just paste it (Ctrl+V).  Page blank? Use \"Open in new tab\".",
            22, Muted, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(hint.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -124), new Vector2(-28, -88));

        content = OHPopup.Rect("Website", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        content.offsetMin = new Vector2(18, 18); content.offsetMax = new Vector2(-18, -132);
        content.gameObject.AddComponent<Image>().color = Color.white;
        var note = OHPopup.Text("Note", content,
#if UNITY_WEBGL && !UNITY_EDITOR
            "Loading SUMO...",
#else
            "SUMO shows here in the web build.\n(In the editor it opened in your browser.)",
#endif
            30, Slate, TextAlignmentOptions.Center);
        OHPopup.Place(note.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    // SUMO can't be shown inside the game (it blocks framing): a game card that explains the steps + "Open SUMO"
    void BuildCard(RectTransform panel)
    {
        var box = OHPopup.Rect("Card", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        box.offsetMin = new Vector2(18, 18); box.offsetMax = new Vector2(-18, -100);
        box.gameObject.AddComponent<Image>().color = new Color32(28, 37, 62, 255);

        var head = OHPopup.Text("Head", box, "Your harness is ready - let SUMO build the page!", 46, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -150), new Vector2(-40, -50));
        head.fontStyle = FontStyles.Bold;

        var steps = OHPopup.Text("Steps", box,
            "<color=#F5C04A>1.</color>  Press <b>Open SUMO</b> - it opens in a new browser tab.\n" +
            "<color=#F5C04A>2.</color>  Your prompt is already copied. Paste it into SUMO (<b>Ctrl+V</b>, or long-press > Paste on a phone).\n" +
            "<color=#F5C04A>3.</color>  Watch the AI build your page in seconds.\n" +
            "<color=#F5C04A>4.</color>  Come back to this tab and press <b>Back to game</b> to keep exploring.",
            32, Cream, TextAlignmentOptions.TopLeft);
        OHPopup.Place(steps.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-640, -470), new Vector2(640, -190));
        steps.lineSpacing = 18;

        var rt = OHPopup.Rect("Open SUMO", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(460, 110));
        var img = rt.gameObject.AddComponent<Image>(); img.color = Amber;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(OpenTab);
        var l = OHPopup.Text("Label", rt, "Open SUMO  >", 44, Ink, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;

        var note = OHPopup.Text("Note", box, "SUMO is NYP Cloud's AI website builder.", 24, Muted, TextAlignmentOptions.Center);
        OHPopup.Place(note.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 40), new Vector2(-40, 80));
        content = null;     // nothing to place a website over
    }

    static void Button(RectTransform parent, string label, Vector2 pos, float width, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
    {
        var rt = OHPopup.Rect(label, parent, new Vector2(1, 1), new Vector2(1, 1), pos, new Vector2(width, 64));
        var img = rt.gameObject.AddComponent<Image>(); img.color = bg;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(onClick);
        var l = OHPopup.Text("Label", rt, label, 26, fg, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;
    }

    void LateUpdate()
    {
        if (content == null) return;
        // where the content area is on screen, as fractions of the canvas (top-left origin), sent when it changes
        var c = new Vector3[4];
        content.GetWorldCorners(c);           // overlay canvas: world corners = screen pixels
        float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
        var r = new Rect(c[0].x / sw, 1f - c[1].y / sh, (c[2].x - c[0].x) / sw, (c[1].y - c[0].y) / sh);
        if (Mathf.Abs(r.x - lastSent.x) < 0.0005f && Mathf.Abs(r.y - lastSent.y) < 0.0005f &&
            Mathf.Abs(r.width - lastSent.width) < 0.0005f && Mathf.Abs(r.height - lastSent.height) < 0.0005f) return;
        lastSent = r;
#if UNITY_WEBGL && !UNITY_EDITOR
        SumoEmbed_Show(url, r.x, r.y, r.width, r.height);
#endif
    }

    void OpenTab()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SumoEmbed_OpenTab(url);
#else
        Application.OpenURL(url);
#endif
    }

    public void Close()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SumoEmbed_Hide();
        WebGLInput.captureAllKeyboardInput = true;
#endif
        if (Current == this) Current = null;
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (Current != this) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        SumoEmbed_Hide();
        WebGLInput.captureAllKeyboardInput = true;
#endif
        Current = null;
    }
}
