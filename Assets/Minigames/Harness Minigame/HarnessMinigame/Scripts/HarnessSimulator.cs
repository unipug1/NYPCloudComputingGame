using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Harness: the SIMULATED publish (stays inside the game, no GitHub account needed).
// Looks and works like the real thing (SUMO + GitHub Pages) in 3 steps:
//   1. AI website builder: their prompt (from Your Turn) + a site name (pre-filled example) -> Generate
//   2. Preview: a phone mock-up of the page, built from their choices (topic, colour, vibe, must-haves) -> Publish
//   3. Publishing to GitHub Pages: step-by-step log, then "your site is live" with a pretend link -> Finish
// Nothing is really published. Shown by HarnessMinigame.OpenWebsite when the visitor picks "Simulated".
public class HarnessSimulator : MonoBehaviour
{
    public struct Choices
    {
        public int topic, colour, vibe;        // same indexes as HarnessMinigame's cards (-1 = not picked)
        public List<int> must;                 // 0 big button, 1 photos, 2 contact, 3 schedule
        public string prompt;                  // the plain prompt they built
    }

    static readonly Color Navy = new Color32(20, 27, 46, 255), Card = new Color32(28, 37, 62, 255), Ink = new Color32(11, 15, 28, 255),
        Cream = new Color32(251, 246, 233, 255), Amber = new Color32(245, 192, 74, 255), Muted = new Color32(174, 184, 218, 255),
        Green = new Color32(46, 170, 100, 255), Slate = new Color32(58, 70, 104, 255);

    // the site's main colour for each colour card (blue, purple, red, green)
    static readonly Color[] Theme = { new Color32(40, 104, 200, 255), new Color32(128, 78, 200, 255), new Color32(206, 62, 62, 255), new Color32(36, 150, 88, 255) };
    // example names + taglines for each topic card (the visitor can change the name)
    static readonly string[] ExampleName = { "NYP Cloud Club", "Pixel Art Corner", "Boba Bytes", "SIT Open House" };
    static readonly string[][] Tagline =
    {
        new[] { "Build real cloud projects with us.", "Cloud demos, games and good vibes!", "BUILD. BREAK. REBUILD. JOIN US." },
        new[] { "Simple pixel art, one square at a time.", "Tiny pixels, big fun!", "PIXELS THAT POP." },
        new[] { "Fresh bubble tea, made to order.", "Sip, smile, repeat!", "THE BOLDEST BOBA IN TOWN." },
        new[] { "See what NYP's School of IT is about.", "Games, demos and prizes all day!", "THE BIGGEST IT DAY OF THE YEAR." },
    };
    static readonly string[] Slug = { "cloud-club", "pixel-art", "boba-bytes", "open-house" };

    Choices ch;
    Action onDone;
    // page design, picked at random in Show (same design on the preview and the "live" step)
    const int Layouts = 5;            // 0 classic, 1 nav + hero, 2 logo header, 3 minimal, 4 two-tone menu
    static int lastLayout = -1;
    int layout, photoStyle;
    bool outlineButton, leftAligned;
    RectTransform panel, body;
    TMP_InputField nameField;
    string siteName;

    public static void Show(Choices choices, Action onDone)
    {
        var go = new GameObject("HarnessSimulator", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 1990;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        OHPopup.EnsureEventSystem();
        var s = go.AddComponent<HarnessSimulator>();
        s.ch = choices; s.onDone = onDone;
        // a different page design every time (never the same layout twice in a row)
        int l; do { l = UnityEngine.Random.Range(0, Layouts); } while (l == lastLayout && Layouts > 1);
        lastLayout = l; s.layout = l;
        s.photoStyle = UnityEngine.Random.Range(0, 3);
        s.outlineButton = UnityEngine.Random.value < 0.4f;
        s.leftAligned = UnityEngine.Random.value < 0.5f;
        if (s.ch.must == null) s.ch.must = new List<int>();
        s.Frame();
        s.StepBuilder();
    }

    int Topic => Mathf.Clamp(ch.topic, 0, 3);
    int Vibe => Mathf.Clamp(ch.vibe, 0, 2);
    Color ThemeColor => Theme[Mathf.Clamp(ch.colour, 0, 3)];

    // ------------------------------------------------------------------ frame
    void Frame()
    {
        var dim = OHPopup.Rect("Dim", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        dim.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
        var border = OHPopup.Rect("Border", transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1620, 940));
        border.gameObject.AddComponent<Image>().color = Amber;
        panel = OHPopup.Rect("Panel", border, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        panel.offsetMin = new Vector2(6, 6); panel.offsetMax = new Vector2(-6, -6);
        panel.gameObject.AddComponent<Image>().color = Navy;

        // fake browser bar so it feels like a website
        var bar = OHPopup.Rect("Browser Bar", panel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -36), new Vector2(0, 72));
        bar.offsetMin = new Vector2(0, bar.offsetMin.y); bar.offsetMax = new Vector2(0, bar.offsetMax.y);
        bar.gameObject.AddComponent<Image>().color = Card;
        for (int i = 0; i < 3; i++)
        {
            var dot = OHPopup.Rect("Dot", bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34 + i * 30, 0), new Vector2(18, 18));
            dot.gameObject.AddComponent<Image>().color = i == 0 ? new Color32(226, 87, 76, 255) : i == 1 ? Amber : Green;
        }
        var url = OHPopup.Rect("URL", bar, new Vector2(0, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(0, 44));
        url.offsetMin = new Vector2(140, -22); url.offsetMax = new Vector2(-260, 22);
        url.gameObject.AddComponent<Image>().color = Navy;
        var ut = OHPopup.Text("Address", url, "sumo.nypcloud.com  (simulated)", 26, Muted, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(ut.rectTransform, Vector2.zero, Vector2.one, new Vector2(18, 0), new Vector2(-10, 0));
        var tag = OHPopup.Text("Sim Tag", bar, "SIMULATION", 26, Amber, TextAlignmentOptions.MidlineRight);
        OHPopup.Place(tag.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-240, 0), new Vector2(-24, 0));
        tag.fontStyle = FontStyles.Bold;

        body = OHPopup.Rect("Body", panel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        body.offsetMin = new Vector2(40, 30); body.offsetMax = new Vector2(-40, -90);
    }

    void Clear() { for (int i = body.childCount - 1; i >= 0; i--) Destroy(body.GetChild(i).gameObject); }

    TextMeshProUGUI Label(string text, float size, Color c, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, TextAlignmentOptions al = TextAlignmentOptions.TopLeft)
    {
        var t = OHPopup.Text("Text", body, text, size, c, al);
        OHPopup.Place(t.rectTransform, aMin, aMax, offMin, offMax);
        return t;
    }

    Button Btn(RectTransform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fg, Action click)
    {
        var rt = OHPopup.Rect(text, parent, anchor, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>(); img.color = bg;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(() => click());
        var l = OHPopup.Text("Label", rt, text, 34, fg, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;
        return b;
    }

    // ------------------------------------------------------------------ 1. builder
    void StepBuilder()
    {
        Clear();
        Label("STEP 1 OF 3  -  AI WEBSITE BUILDER", 40, Amber, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero).fontStyle = FontStyles.Bold;
        Label("This works just like SUMO, the real AI website builder - but everything stays inside the game.", 28, Muted,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -110), new Vector2(0, -60));

        Label("YOUR PROMPT", 26, Muted, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -160), new Vector2(0, -125));
        var pbox = OHPopup.Rect("Prompt Box", body, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
        pbox.offsetMin = new Vector2(0, -400); pbox.offsetMax = new Vector2(0, -170);
        pbox.gameObject.AddComponent<Image>().color = Card;
        var pt = OHPopup.Text("Prompt", pbox, Rich(ch.prompt), 30, Cream, TextAlignmentOptions.TopLeft);
        OHPopup.Place(pt.rectTransform, Vector2.zero, Vector2.one, new Vector2(28, 20), new Vector2(-28, -20));
        pt.enableAutoSizing = true; pt.fontSizeMin = 20; pt.fontSizeMax = 30;

        Label("NAME YOUR WEBSITE  (we filled in an example - change it if you like)", 26, Muted,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -470), new Vector2(0, -430));
        nameField = Input(body, new Vector2(0, 1), new Vector2(0, -540), new Vector2(900, 80), ExampleName[Topic]);

        Btn(body, "Generate website  >", new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(560, 100), Amber, Ink, () =>
        {
            siteName = string.IsNullOrWhiteSpace(nameField.text) ? ExampleName[Topic] : nameField.text.Trim();
            if (siteName.Length > 28) siteName = siteName.Substring(0, 28);
            StartCoroutine(Generating());
        });
    }

    static string Rich(string p) =>
        (p ?? "").Replace("Role:", "<color=#F5C04A>Role:</color>").Replace("Brief:", "<color=#F5C04A>Brief:</color>").Replace("Rules:", "<color=#F5C04A>Rules:</color>");

    TMP_InputField Input(RectTransform parent, Vector2 anchor, Vector2 pos, Vector2 size, string value)
    {
        var rt = OHPopup.Rect("Site Name", parent, anchor, anchor, pos, size);
        rt.pivot = new Vector2(0, 0.5f); rt.anchoredPosition = pos;
        rt.gameObject.AddComponent<Image>().color = Cream;
        var area = OHPopup.Rect("Text Area", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        area.offsetMin = new Vector2(20, 6); area.offsetMax = new Vector2(-20, -6);
        area.gameObject.AddComponent<RectMask2D>();
        var t = OHPopup.Text("Text", area, "", 34, Ink, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var f = rt.gameObject.AddComponent<TMP_InputField>();
        f.textViewport = area; f.textComponent = t; f.characterLimit = 28;
        f.text = value;
        return f;
    }

    IEnumerator Generating()
    {
        Clear();
        Label("STEP 1 OF 3  -  AI WEBSITE BUILDER", 40, Amber, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero).fontStyle = FontStyles.Bold;
        var t = Label("", 40, Cream, new Vector2(0, 0.4f), new Vector2(1, 0.6f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        string[] lines = { "Reading your role", "Following your brief", "Applying your rules", "Building the page" };
        foreach (var l in lines)
            for (int d = 0; d < 4; d++) { t.text = "The AI is " + l.ToLower() + new string('.', d); yield return new WaitForSecondsRealtime(0.18f); }
        StepPreview();
    }

    // ------------------------------------------------------------------ 2. preview
    void StepPreview()
    {
        Clear();
        Label("STEP 2 OF 3  -  YOUR WEBSITE", 40, Amber, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero).fontStyle = FontStyles.Bold;
        Label("The AI followed your harness: your role, your brief and your rules. Here's how it looks on a phone.", 28, Muted,
            new Vector2(0, 1), new Vector2(0.55f, 1), new Vector2(0, -170), new Vector2(0, -70));

        // what the AI did with each part of the prompt
        string mustList = ch.must.Count == 0 ? "-" : string.Join(", ", ch.must.ConvertAll(m => new[] { "big button", "photos", "contact", "schedule" }[Mathf.Clamp(m, 0, 3)]));
        Label("<color=#F5C04A>Role</color>  web designer - short, " + new[] { "clear", "fun", "bold" }[Vibe] + " text\n\n" +
              "<color=#F5C04A>Brief</color>  " + siteName + " - with " + mustList + "\n\n" +
              "<color=#F5C04A>Rules</color>  phone-friendly, " + new[] { "blue", "purple", "red", "green" }[Mathf.Clamp(ch.colour, 0, 3)] + " theme, " +
              new[] { "clean", "playful", "bold" }[Vibe] + " style",
            30, Cream, new Vector2(0, 0.25f), new Vector2(0.55f, 0.8f), Vector2.zero, Vector2.zero);

        Phone(new Vector2(0.78f, 0.52f));

        Btn(body, "Publish to GitHub Pages  >", new Vector2(0.28f, 0), new Vector2(0, 70), new Vector2(620, 100), Amber, Ink, () => StartCoroutine(Publishing()));
    }

    // a phone with the generated page
    void Phone(Vector2 at)
    {
        var phone = OHPopup.Rect("Phone", body, at, at, Vector2.zero, new Vector2(380, 720));
        phone.gameObject.AddComponent<Image>().color = Ink;
        var scr = OHPopup.Rect("Screen", phone, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        scr.offsetMin = new Vector2(16, 40); scr.offsetMax = new Vector2(-16, -40);
        scr.gameObject.AddComponent<Image>().color = Vibe == 2 ? new Color32(18, 18, 24, 255) : Color.white;
        scr.gameObject.AddComponent<RectMask2D>();
        Color text = Vibe == 2 ? Color.white : new Color32(30, 34, 48, 255);

        float y = 0;
        RectTransform Block(string name, float h, Color c)
        {
            var r = OHPopup.Rect(name, scr, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            r.offsetMin = new Vector2(0, -(y + h)); r.offsetMax = new Vector2(0, -y);
            if (c.a > 0) r.gameObject.AddComponent<Image>().color = c;
            y += h;
            return r;
        }
        TextMeshProUGUI Txt(RectTransform r, string s, float size, Color c, TextAlignmentOptions al = TextAlignmentOptions.Center)
        {
            var t = OHPopup.Text("T", r, s, size, c, al);
            OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(14, 4), new Vector2(-14, -4));
            t.enableAutoSizing = true; t.fontSizeMin = 12; t.fontSizeMax = size;
            return t;
        }

        string shown = Vibe == 2 ? siteName.ToUpper() : siteName;
        var align = leftAligned ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        Color light = Color.Lerp(ThemeColor, Color.white, 0.55f), dark = Color.Lerp(ThemeColor, Color.black, 0.3f);
        switch (layout)
        {
            case 1:     // nav bar + big hero
                var nav = Block("Nav", 46, dark);
                Txt(nav, shown, 18, Color.white, TextAlignmentOptions.Left);
                Txt(nav, "=", 22, Color.white, TextAlignmentOptions.Right);
                var hero = Block("Hero", 150, Color.Lerp(ThemeColor, Color.white, 0.15f));
                Txt(hero, shown, 42, Color.white, align).fontStyle = FontStyles.Bold;
                break;
            case 2:     // logo + name side by side
                var lh = Block("Header", 150, ThemeColor);
                var logo = OHPopup.Rect("Logo", lh, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(62, 0), new Vector2(64, 64));
                logo.gameObject.AddComponent<Image>().color = light;
                logo.localRotation = Quaternion.Euler(0, 0, 45);
                var lt = OHPopup.Text("T", lh, shown, 34, Color.white, TextAlignmentOptions.Left);
                OHPopup.Place(lt.rectTransform, Vector2.zero, Vector2.one, new Vector2(112, 4), new Vector2(-12, -4));
                lt.enableAutoSizing = true; lt.fontSizeMin = 14; lt.fontSizeMax = 34; lt.fontStyle = FontStyles.Bold;
                break;
            case 3:     // minimal: coloured title on the page, thin line under it
                Block("Space", 20, Color.clear);
                Txt(Block("Title", 100, Color.clear), shown, 40, ThemeColor, align).fontStyle = FontStyles.Bold;
                var line = Block("Line", 6, Color.clear);
                var bar = OHPopup.Rect("Bar", line, new Vector2(leftAligned ? 0.04f : 0.3f, 0), new Vector2(leftAligned ? 0.4f : 0.7f, 1), Vector2.zero, Vector2.zero);
                bar.gameObject.AddComponent<Image>().color = ThemeColor;
                break;
            case 4:     // two-tone header with a menu strip
                Txt(Block("Header", 120, ThemeColor), shown, 38, Color.white, align).fontStyle = FontStyles.Bold;
                Txt(Block("Menu", 40, light), "Home    About    " + new[] { "Join", "Gallery", "Menu", "Events" }[Topic], 18, dark);
                break;
            default:    // classic: big coloured header
                Txt(Block("Header", Vibe == 1 ? 170 : 150, ThemeColor), shown, 40, Color.white, align).fontStyle = FontStyles.Bold;
                break;
        }
        Txt(Block("Tagline", 80, Color.clear), Tagline[Topic][Vibe], 24, text, align);
        foreach (int m in ch.must)
        {
            switch (m)
            {
                case 0:
                    var bb = Block("Button Row", 90, Color.clear);
                    var btn = OHPopup.Rect("Big Button", bb, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(layout == 3 ? 300 : 260, 64));
                    var bimg = btn.gameObject.AddComponent<Image>();
                    if (outlineButton)
                    {
                        bimg.color = Color.clear;
                        var o = btn.gameObject.AddComponent<Outline>(); o.effectColor = ThemeColor; o.effectDistance = new Vector2(3, 3);
                        bimg.color = new Color(ThemeColor.r, ThemeColor.g, ThemeColor.b, 0.08f);
                    }
                    else bimg.color = ThemeColor;
                    Txt(btn, new[] { "Join us!", "Have a look!", "Order now!", "Get tickets!" }[Topic], 26, outlineButton ? ThemeColor : Color.white).fontStyle = FontStyles.Bold;
                    break;
                case 1:
                    if (photoStyle == 1)        // one wide banner photo
                    {
                        var wide = Block("Photo Banner", 140, Color.clear);
                        var p = OHPopup.Rect("Photo", wide, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                        p.offsetMin = new Vector2(16, 10); p.offsetMax = new Vector2(-16, -10);
                        p.gameObject.AddComponent<Image>().color = Color.Lerp(ThemeColor, Color.white, 0.35f);
                        var sun = OHPopup.Rect("Sun", p, new Vector2(0.8f, 0.7f), new Vector2(0.8f, 0.7f), Vector2.zero, new Vector2(30, 30));
                        sun.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.8f);
                    }
                    else if (photoStyle == 2)   // 2 x 2 grid
                    {
                        var grid = Block("Photo Grid", 180, Color.clear);
                        for (int i = 0; i < 4; i++)
                        {
                            var cell = new Vector2(i % 2 == 0 ? 0.28f : 0.72f, i < 2 ? 0.74f : 0.26f);
                            var p = OHPopup.Rect("Photo", grid, cell, cell, Vector2.zero, new Vector2(140, 80));
                            p.gameObject.AddComponent<Image>().color = Color.Lerp(ThemeColor, Color.white, 0.2f + i * 0.15f);
                        }
                    }
                    else                        // three in a row
                    {
                        var ph = Block("Photos", 130, Color.clear);
                        for (int i = 0; i < 3; i++)
                        {
                            var p = OHPopup.Rect("Photo", ph, new Vector2(0.18f + i * 0.32f, 0.5f), new Vector2(0.18f + i * 0.32f, 0.5f), Vector2.zero, new Vector2(96, 96));
                            p.gameObject.AddComponent<Image>().color = Color.Lerp(ThemeColor, Color.white, 0.25f + i * 0.2f);
                        }
                    }
                    break;
                case 2:
                    Txt(Block("Contact", 90, Color.clear), "<b>Contact</b>\nhello@" + Slug[Topic] + ".com", 22, text);
                    break;
                case 3:
                    Txt(Block("Schedule", 130, Color.clear), "<b>Schedule</b>\nMon  4pm - 6pm\nWed  4pm - 6pm\nSat  10am - 1pm", 20, text);
                    break;
            }
        }
        Txt(Block("Footer", 50, Color.clear), "Made with AI at NYP Open House", 16, new Color(text.r, text.g, text.b, 0.6f));
    }

    // ------------------------------------------------------------------ 3. publishing
    IEnumerator Publishing()
    {
        Clear();
        Label("STEP 3 OF 3  -  GOING LIVE", 40, Amber, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero).fontStyle = FontStyles.Bold;
        var log = Label("", 32, Cream, new Vector2(0, 0.3f), new Vector2(0.6f, 0.85f), Vector2.zero, Vector2.zero);
        Phone(new Vector2(0.78f, 0.52f));
        string repo = Slug[Topic];
        string[] steps =
        {
            "Signing in to GitHub (pretend account: visitor)",
            "Creating a repository called '" + repo + "'",
            "Uploading index.html - the page the AI wrote",
            "Turning on GitHub Pages",
            "GitHub's servers are building your site",
            "Copying it to servers around the world",
        };
        string done = "";
        foreach (var s in steps)
        {
            for (int d = 0; d < 3; d++) { log.text = done + "<color=#F5C04A>></color> " + s + new string('.', d + 1); yield return new WaitForSecondsRealtime(0.25f); }
            done += "<color=#2EAA64>OK</color>  " + s + "\n";
            log.text = done;
        }
        yield return new WaitForSecondsRealtime(0.4f);
        string link = "visitor.github.io/" + repo;
        log.text = done + "\n<color=#2EAA64><b>YOUR SITE IS LIVE!</b></color>\n<color=#F5C04A>" + link + "</color>";
        Label("This was a simulation - nothing was really published. Want to do it for real? Try SUMO at sumo.nypcloud.com with a free GitHub account.",
            24, Muted, new Vector2(0, 0), new Vector2(0.6f, 0), new Vector2(0, 150), new Vector2(0, 230));
        Btn(body, "Finish  >", new Vector2(0.3f, 0), new Vector2(0, 70), new Vector2(420, 100), Amber, Ink, () =>
        {
            var cb = onDone;
            Destroy(gameObject);
            cb?.Invoke();
        });
    }
}
