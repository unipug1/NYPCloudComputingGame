using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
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

    // Harness finish line (SiteLink.cs): after SUMO publishes the site, the visitor pastes its link here.
    Action<string> onSiteVerified;      // set = the card shows the "paste your link" step
    Action onFinishWithoutSite;
    TMP_InputField linkField;
    TextMeshProUGUI linkStatus, checkLabel;
    bool checking;
    Rect lastSent = new Rect(-1, -1, -1, -1);

    public static void Open(string url, string title = "SUMO  -  build your website with AI",
        Action<string> onSiteVerified = null, Action onFinishWithoutSite = null)
    {
        if (Current != null) Current.Close();
        var go = new GameObject("SumoCard", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        DontDestroyOnLoad(go);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;   // above the HUD + pause button
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        var s = go.AddComponent<SumoEmbed>();
        s.url = url;
        s.onSiteVerified = onSiteVerified;
        s.onFinishWithoutSite = onFinishWithoutSite;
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

        bool finish = onSiteVerified != null;
        var head = OHPopup.Text("Head", box, finish ? "Your prompt is ready - let SUMO build your website!" : "Your harness is ready - let SUMO build the page!", 44, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -120), new Vector2(-40, -36));
        head.fontStyle = FontStyles.Bold;

        var steps = OHPopup.Text("Steps", box, finish
            ? "<color=#F5C04A>1.</color>  Press <b>Open SUMO</b> (new tab) and <b>sign in with GitHub</b>.\n" +
              "<color=#F5C04A>2.</color>  Your prompt is already copied: paste it into SUMO (<b>Ctrl+V</b>) and send it.\n" +
              "<color=#F5C04A>3.</color>  When the page looks good, press <b>Publish</b> to put it on GitHub Pages.\n" +
              "<color=#F5C04A>4.</color>  Copy your site's link, come back here, paste it below and press <b>CHECK</b>."
            : "<color=#F5C04A>1.</color>  Press <b>Open SUMO</b> - it opens in a new browser tab.\n" +
              "<color=#F5C04A>2.</color>  Your prompt is already copied. Paste it into SUMO (<b>Ctrl+V</b>, or long-press > Paste on a phone).\n" +
              "<color=#F5C04A>3.</color>  Watch the AI build your page in seconds.\n" +
              "<color=#F5C04A>4.</color>  Come back to this tab and press <b>Back to game</b> to keep exploring.",
            finish ? 29 : 32, Cream, TextAlignmentOptions.TopLeft);
        OHPopup.Place(steps.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-680, finish ? -370 : -470), new Vector2(680, -140));
        steps.lineSpacing = finish ? 10 : 18;

        var rt = OHPopup.Rect("Open SUMO", box, new Vector2(0.5f, finish ? 1 : 0), new Vector2(0.5f, finish ? 1 : 0), finish ? new Vector2(0, -430) : new Vector2(0, 150), finish ? new Vector2(420, 90) : new Vector2(460, 110));
        var img = rt.gameObject.AddComponent<Image>(); img.color = Amber;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(OpenTab);
        var l = OHPopup.Text("Label", rt, "Open SUMO  >", 40, Ink, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;

        if (finish) BuildLinkStep(box);
        else
        {
            var note = OHPopup.Text("Note", box, "SUMO is NYP Cloud's AI website builder.", 24, Muted, TextAlignmentOptions.Center);
            OHPopup.Place(note.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 40), new Vector2(-40, 80));
        }
        content = null;     // nothing to place a website over
    }

    // "Paste your link" row: text box + PASTE + CHECK, a status line, and a way out for visitors without GitHub
    void BuildLinkStep(RectTransform box)
    {
        var label = OHPopup.Text("LinkLabel", box, "Your website's link:", 30, Amber, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(label.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-680, -560), new Vector2(680, -510));
        label.fontStyle = FontStyles.Bold;

        // text box (built inactive so TMP_InputField sees its parts when it wakes up)
        var fieldRt = OHPopup.Rect("LinkInput", box, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-170, -610), new Vector2(1020, 80));
        fieldRt.gameObject.SetActive(false);
        var bg = fieldRt.gameObject.AddComponent<Image>(); bg.color = Cream;
        var area = OHPopup.Rect("Text Area", fieldRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        area.offsetMin = new Vector2(22, 6); area.offsetMax = new Vector2(-22, -6);
        area.gameObject.AddComponent<RectMask2D>();
        var ph = OHPopup.Text("Placeholder", area, "https://yourname.github.io/your-site/", 30, new Color32(140, 146, 168, 255), TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(ph.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        ph.fontStyle = FontStyles.Italic;
        var tx = OHPopup.Text("Text", area, "", 30, Ink, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(tx.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        tx.textWrappingMode = TextWrappingModes.NoWrap;
        linkField = fieldRt.gameObject.AddComponent<TMP_InputField>();
        linkField.textViewport = area; linkField.textComponent = tx; linkField.placeholder = ph; linkField.targetGraphic = bg;
        linkField.lineType = TMP_InputField.LineType.SingleLine;
        linkField.characterLimit = 200;
        linkField.contentType = TMP_InputField.ContentType.Standard;
        linkField.onSubmit.AddListener(_ => CheckLink());
        if (!string.IsNullOrEmpty(SiteLink.Saved)) linkField.text = SiteLink.Saved;
        fieldRt.gameObject.SetActive(true);

        SmallButton(box, "PASTE", new Vector2(445, -610), 170, Slate, Cream, () => SiteLink.RequestPaste(gameObject, nameof(OnPasted), linkField.text));
        var check = SmallButton(box, "CHECK", new Vector2(615, -610), 140, Amber, Ink, CheckLink);
        checkLabel = check.GetComponentInChildren<TextMeshProUGUI>();

        linkStatus = OHPopup.Text("LinkStatus", box, "Tip: the link appears in SUMO right after you publish. A new site can take a minute to go live.", 26, Muted, TextAlignmentOptions.TopLeft);
        OHPopup.Place(linkStatus.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-680, -760), new Vector2(680, -662));

        if (onFinishWithoutSite != null)
        {
            var skip = OHPopup.Rect("FinishWithoutSite", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(760, 56));
            var si = skip.gameObject.AddComponent<Image>(); si.color = new Color(0, 0, 0, 0);
            var sb = skip.gameObject.AddComponent<Button>(); sb.targetGraphic = si;
            sb.onClick.AddListener(() => { var a = onFinishWithoutSite; Close(); a?.Invoke(); });
            var st = OHPopup.Text("Label", skip, "<u>No GitHub account? Finish without publishing</u>", 24, Muted, TextAlignmentOptions.Center);
            OHPopup.Place(st.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }
    }

    // SendMessage target for SiteLink.RequestPaste
    void OnPasted(string text)
    {
        if (linkField == null || string.IsNullOrWhiteSpace(text)) return;
        linkField.text = SiteLink.Normalise(text);
        CheckLink();
    }

    void CheckLink()
    {
        if (checking || linkField == null) return;
        checking = true;
        if (checkLabel) checkLabel.text = "...";
        if (linkStatus) linkStatus.text = "<color=#F5C04A>Checking your website...</color>";
        StartCoroutine(SiteLink.Check(linkField.text, (ok, message, url) =>
        {
            checking = false;
            if (checkLabel) checkLabel.text = "CHECK";
            if (!string.IsNullOrEmpty(url)) linkField.text = url;
            if (!ok) { if (linkStatus) linkStatus.text = "<color=#FF8A80>" + message + "</color>"; return; }
            SiteLink.Save(url);
            if (linkStatus) linkStatus.text = "<color=#7DDC9F><b>" + message + "</b></color>";
            var done = onSiteVerified;
            onSiteVerified = null;
            StartCoroutine(FinishSoon(done, url));
        }));
    }

    System.Collections.IEnumerator FinishSoon(Action<string> done, string url)
    {
        yield return new WaitForSecondsRealtime(1.2f);
        Close();
        done?.Invoke(url);
    }

    static RectTransform SmallButton(RectTransform parent, string label, Vector2 pos, float width, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
    {
        var rt = OHPopup.Rect(label, parent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, new Vector2(width, 80));
        var img = rt.gameObject.AddComponent<Image>(); img.color = bg;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(onClick);
        var l = OHPopup.Text("Label", rt, label, 30, fg, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;
        return rt;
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
