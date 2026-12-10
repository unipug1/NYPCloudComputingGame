using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// Harness: before SUMO opens, a short "how to make a free GitHub account" card (SUMO signs in with GitHub).
//   - "Open GitHub sign-up" opens github.com/signup in a new tab
//   - "I'm ready" / "I already have one - skip" both go on to SUMO
// Both go-on buttons stay locked for a few seconds (countdown) so visitors read the card first.
// Shown by HarnessMinigame.OpenWebsite.
public class GitHubGuide : MonoBehaviour
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void SumoEmbed_OpenTab(string url);
#endif
    public const string SignupUrl = "https://github.com/signup";
    public static float LockSeconds = 3f;

    static readonly Color Navy = new Color32(20, 27, 46, 255), Ink = new Color32(11, 15, 28, 255),
        Cream = new Color32(251, 246, 233, 255), Amber = new Color32(245, 192, 74, 255), Slate = new Color32(58, 70, 104, 255),
        Muted = new Color32(174, 184, 218, 255), Card = new Color32(28, 37, 62, 255);

    Action onDone;
    float unlockAt;
    Button readyBtn, skipBtn;
    TextMeshProUGUI readyLabel, skipLabel;

    public static void Show(Action onDone)
    {
        var go = new GameObject("GitHubGuide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 1990;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        OHPopup.EnsureEventSystem();
        var g = go.AddComponent<GitHubGuide>();
        g.onDone = onDone;
        g.Build();
    }

    void Build()
    {
        var dim = OHPopup.Rect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        var border = OHPopup.Rect("Border", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1500, 900));
        border.gameObject.AddComponent<Image>().color = Amber;
        var panel = OHPopup.Rect("Panel", border, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10, -10));
        panel.gameObject.AddComponent<Image>().color = Navy;

        var title = OHPopup.Text("Title", panel, "STEP 1: GET A FREE GITHUB ACCOUNT", 46, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -110), new Vector2(-40, -30));
        title.fontStyle = FontStyles.Bold;

        var why = OHPopup.Text("Why", panel,
            "SUMO puts your website on the internet with <b>GitHub Pages</b>, so it signs you in with GitHub.\nNo account yet? It takes about a minute:",
            30, Muted, TextAlignmentOptions.Center);
        OHPopup.Place(why.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(60, -220), new Vector2(-60, -115));

        var box = OHPopup.Rect("Steps Box", panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -430), new Vector2(1300, 390));
        box.gameObject.AddComponent<Image>().color = Card;
        var steps = OHPopup.Text("Steps", box,
            "<color=#F5C04A>1.</color>  Press <b>Open GitHub sign-up</b> (it opens in a new tab).\n" +
            "<color=#F5C04A>2.</color>  Type your <b>email</b>, make a <b>password</b> and pick a <b>username</b>.\n" +
            "<color=#F5C04A>3.</color>  Solve the quick puzzle, then type the <b>code GitHub emails you</b>.\n" +
            "<color=#F5C04A>4.</color>  Done! Come back to this tab and press <b>I'm ready</b>.",
            32, Cream, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(steps.rectTransform, Vector2.zero, Vector2.one, new Vector2(50, 20), new Vector2(-50, -20));
        steps.lineSpacing = 22;

        // Open GitHub sign-up (always usable)
        var open = MakeButton(panel, "Open GitHub sign-up  >", new Vector2(0, -700), new Vector2(560, 96), Amber, Ink, OpenSignup, out _);

        // go on: locked for a few seconds
        readyBtn = MakeButton(panel, "I'm ready", new Vector2(330, -820), new Vector2(460, 86), Slate, Cream, Done, out readyLabel);
        skipBtn = MakeButton(panel, "I already have one - skip", new Vector2(-330, -820), new Vector2(560, 86), Slate, Cream, Done, out skipLabel);
        unlockAt = Time.unscaledTime + LockSeconds;
        SetLocked(true);
    }

    Button MakeButton(RectTransform parent, string text, Vector2 pos, Vector2 size, Color bg, Color fg, Action onClick, out TextMeshProUGUI label)
    {
        var rt = OHPopup.Rect(text, parent, new Vector2(0.5f, 1), new Vector2(0.5f, 1), pos, size);
        var img = rt.gameObject.AddComponent<Image>(); img.color = bg;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => onClick());
        label = OHPopup.Text("Label", rt, text, 34, fg, TextAlignmentOptions.Center);
        OHPopup.Place(label.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        label.fontStyle = FontStyles.Bold;
        return b;
    }

    void Update()
    {
        if (readyBtn == null || readyBtn.interactable) return;
        float left = unlockAt - Time.unscaledTime;
        if (left <= 0f) { SetLocked(false); return; }
        int s = Mathf.CeilToInt(left);
        readyLabel.text = "I'm ready (" + s + ")";
        skipLabel.text = "I already have one - skip (" + s + ")";
    }

    void SetLocked(bool locked)
    {
        readyBtn.interactable = !locked; skipBtn.interactable = !locked;
        var c = locked ? new Color(1, 1, 1, 0.45f) : Color.white;
        readyLabel.color = locked ? (Color)Muted : (Color)Cream; skipLabel.color = readyLabel.color;
        readyBtn.targetGraphic.color = locked ? (Color)Slate * c : (Color)Amber;
        skipBtn.targetGraphic.color = locked ? (Color)Slate * c : (Color)Slate;
        if (!locked) { readyLabel.text = "I'm ready  >"; readyLabel.color = Ink; skipLabel.text = "I already have one - skip"; }
    }

    void OpenSignup()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SumoEmbed_OpenTab(SignupUrl);
#else
        Application.OpenURL(SignupUrl);
#endif
    }

    void Done()
    {
        if (Time.unscaledTime < unlockAt) return;
        var cb = onDone;
        Destroy(gameObject);
        cb?.Invoke();
    }
}
