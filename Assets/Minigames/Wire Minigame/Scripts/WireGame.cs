using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Wire Game (same pixel look as File Transfer).
// The Traffic Storm yanked 4 cables out of the server rack. Drag each loose cable to the port with the same colour
// (or tap a cable, then tap a port). Every cable you plug in explains in 1 sentence what that connection does.
// Then one Level 1 question, picked at random from OHContent.WireQuestions (wrong -> hint, try again), and the quest is done.
// Scene + setup: Tools > Wire Game > Build Wire Game Scene.
public class WireGame : MonoBehaviour
{
    [Header("Quest")]
    public string questName = "Wire Game";

    [Header("Story (edit freely)")]
    public string title = "WIRE GAME";
    public string subtitle = "The Traffic Storm yanked the cables out of the server rack! Plug each one back in.";

    [System.Serializable]
    public class Cable
    {
        public string name;
        public Color color;
        [TextArea(2, 3)] public string explain;
    }

    public Cable[] cables =
    {
        new Cable { name = "INTERNET", color = new Color32(232, 80, 91, 255),
            explain = "Internet uplink: connects the server to the internet, so people everywhere can reach it." },
        new Cable { name = "POWER", color = new Color32(245, 192, 74, 255),
            explain = "Power: servers run 24/7, so data centres even keep backup power in case the electricity cuts out." },
        new Cable { name = "NETWORK SWITCH", color = new Color32(80, 140, 255, 255),
            explain = "Network switch: links this server to the other servers in the data centre so they can share the work." },
        new Cable { name = "BACKUP", color = new Color32(61, 220, 151, 255),
            explain = "Backup link: copies the data to another server, so nothing is lost if one breaks." },
    };

    [Header("Art (filled in by the builder)")]
    public Sprite bgTile;
    public Sprite buttonSprite, serverIcon, checkIcon;
    public TMP_FontAsset headFont, bodyFont;

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip clickClip, correctClip, wrongClip, completeClip;
    [Tooltip("Right / wrong / finished sounds are played softer than clicks")]
    [Range(0, 1)] public float correctVolume = 0.35f, wrongVolume = 0.35f, completeVolume = 0.5f;

    static readonly Color Navy = Hex("#141B2E"), Ink = Hex("#0B0F1C"), Cream = Hex("#FBF6E9"), Amber = Hex("#F5C04A"),
        Emerald = Hex("#3DDC97"), DeepBlue = Hex("#232A4D"), Track = Hex("#2C3560"), Muted = Hex("#AEB8DA"), Red = Hex("#E8505B");
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    RectTransform root, wireLayer;
    readonly List<RectTransform> plugs = new List<RectTransform>();
    readonly List<RectTransform> ports = new List<RectTransform>();
    readonly List<int> portCable = new List<int>();          // which cable each port wants
    readonly List<Image> portLeds = new List<Image>();
    readonly List<TextMeshProUGUI> portLabels = new List<TextMeshProUGUI>();
    readonly Dictionary<int, RectTransform> fixedWires = new Dictionary<int, RectTransform>();
    readonly HashSet<int> done = new HashSet<int>();
    TextMeshProUGUI infoTitle, infoText, counter;
    RectTransform infoCard;
    GameObject overlay;

    int held = -1;                 // cable being dragged / selected
    RectTransform heldWire;
    Vector2 downPos;
    bool playing, quizOpen;
    MinigameHint hint;
    int wrongTries;

    void Start()
    {
        BuildUI();
        hint = MinigameHint.Create(root.parent, new Vector2(1, 1), new Vector2(-150, -150),
            () => playing && !quizOpen && done.Count < cables.Length, ShowHint, 15f)
            .Dock(infoCard, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 16), new Vector2(190, 62));
        Overlay("HOW TO PLAY",
            "4 cables were pulled out of the server rack.\n\n" +
            "<color=#F5C04A>Drag each cable</color> on the left to the <color=#F5C04A>port with the same colour</color> on the right.\n" +
            "(On a phone: tap a cable, then tap a port.)\n\n" +
            "Each cable tells you what it does for the cloud!",
            "Start", () => playing = true);
    }

    // ================================================================ input
    void Update()
    {
        if (!playing || quizOpen) return;
        if (!PointerState(out var pos, out bool down, out bool up)) return;

        if (held >= 0) UpdateWire(heldWire, PlugEnd(held), ScreenToLocal(pos));

        if (down)
        {
            int c = CableUnder(pos);
            if (c >= 0 && !done.Contains(c)) { Pick(c); downPos = pos; return; }
            if (held >= 0)
            {
                int p = PortUnder(pos);
                if (p >= 0) TryConnect(p); else Drop();
            }
        }
        else if (up && held >= 0)
        {
            int p = PortUnder(pos);
            if (p >= 0) TryConnect(p);
            else if ((pos - downPos).magnitude > 30f) Drop();     // a real drag that missed; a tap keeps it selected
        }
    }

    void Pick(int c)
    {
        Drop();
        held = c;
        heldWire = Wire(cables[c].color);
        Play(clickClip);
        infoTitle.text = cables[c].name + " CABLE";
        infoText.text = "Now plug it into the port with the same colour.";
    }

    void Drop()
    {
        if (heldWire != null) Destroy(heldWire.gameObject);
        heldWire = null; held = -1;
    }

    void TryConnect(int port)
    {
        int c = held;
        if (portCable[port] == c && !done.Contains(c))
        {
            done.Add(c);
            UpdateWire(heldWire, PlugEnd(c), PortEnd(port));
            fixedWires[c] = heldWire; heldWire = null; held = -1;
            portLeds[port].color = Emerald;
            portLabels[port].text = cables[c].name;
            plugs[c].GetComponent<Image>().color = Color.Lerp(cables[c].color, Color.white, 0.25f);
            Play(correctClip);
            infoTitle.text = "<color=#3DDC97>CONNECTED!</color>";
            infoText.text = cables[c].explain;
            counter.text = "CABLES  " + done.Count + " / " + cables.Length;
            wrongTries = 0;
            if (hint != null) hint.Progress();
            if (done.Count == cables.Length) StartCoroutine(AllConnected());
        }
        else
        {
            Play(wrongClip);
            StartCoroutine(Flash(portLeds[port]));
            infoTitle.text = "<color=#E8505B>WRONG PORT</color>";
            infoText.text = "Hint: match the colour of the cable to the colour around the port.";
            Drop();
            if (++wrongTries >= 2) { wrongTries = 0; ShowHint(); }
        }
    }

    // hint: point at the next cable and the port it belongs in
    void ShowHint()
    {
        Drop();
        int c = -1;
        for (int i = 0; i < cables.Length; i++) if (!done.Contains(i)) { c = i; break; }
        if (c < 0) return;
        int port = portCable.IndexOf(c);
        string hex = ColorUtility.ToHtmlStringRGB(cables[c].color);
        infoTitle.text = "<color=#F5C04A>HINT</color>";
        infoText.text = "Drag the <color=#" + hex + "><b>" + cables[c].name + "</b></color> cable on the left onto the <b>blinking port</b> on the right - it's the same colour! (On a phone: tap the cable, then tap the port.)";
        StartCoroutine(MinigameHint.Pulse(plugs[c]));
        if (port >= 0) { StartCoroutine(MinigameHint.Pulse(ports[port])); StartCoroutine(Flash(portLeds[port])); }
    }

    IEnumerator Flash(Image led)
    {
        var was = led.color;
        for (int i = 0; i < 3; i++) { led.color = Red; yield return new WaitForSeconds(0.12f); led.color = was; yield return new WaitForSeconds(0.12f); }
    }

    IEnumerator AllConnected()
    {
        playing = false;
        yield return new WaitForSeconds(2.2f);
        Play(completeClip);
        infoTitle.text = "SERVER BACK ONLINE!";
        infoText.text = "All 4 cables are in - data can flow again.";
        yield return new WaitForSeconds(1.2f);
        Quiz(OHContent.RandomWireQuestion());       // random from OHContent.WireQuestions
    }

    // ================================================================ final question
    void Quiz(OHContent.Question q)
    {
        quizOpen = true;
        if (overlay != null) Destroy(overlay);
        var o = R("Quiz", root.parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        var card = Card("Card", o, 0, 0, 1300, 700);
        var h = T("Heading", card, "QUICK CHECK", 36, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 290, 1100, 60);
        var prompt = T("Prompt", card, q.prompt, 34, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(prompt.rectTransform, 0, 200, 1200, 90);
        prompt.enableAutoSizing = true; prompt.fontSizeMin = 22; prompt.fontSizeMax = 34;
        var feedback = T("Feedback", card, "", 26, Amber, TextAlignmentOptions.Center, bodyFont);
        Box(feedback.rectTransform, 0, -175, 1200, 70);
        feedback.enableAutoSizing = true; feedback.fontSizeMin = 18; feedback.fontSizeMax = 26;
        var opts = new List<Button>();
        Button cont = null;
        for (int i = 0; i < q.options.Length; i++)
        {
            int idx = i;
            var b = Btn(card, (i + 1) + ".  " + q.options[i], new Vector2(0, 90 - i * 86), new Vector2(1100, 74), Cream, Ink);
            opts.Add(b);
            b.onClick.AddListener(() =>
            {
                if (idx == q.correct)
                {
                    Play(correctClip);
                    for (int k = 0; k < opts.Count; k++) if (k != idx) opts[k].gameObject.SetActive(false);
                    b.GetComponent<Image>().color = Emerald; b.interactable = false;
                    feedback.color = Emerald; feedback.text = "<b>Correct!</b>  " + q.why;
                    cont.gameObject.SetActive(true);
                }
                else
                {
                    Play(wrongClip);
                    b.GetComponent<Image>().color = Red; b.interactable = false;
                    b.GetComponentInChildren<TextMeshProUGUI>().color = Cream;
                    feedback.color = Amber; feedback.text = "<b>Not quite - hint:</b>  " + q.hint;
                }
            });
            var cols = b.colors; cols.disabledColor = Color.white; b.colors = cols;
        }
        cont = Btn(card, "Finish  >", new Vector2(0, -275), new Vector2(420, 84), Amber, Ink);
        cont.onClick.AddListener(() => { Play(clickClip); QuestNavigator.FinishQuest(questName); });
        cont.gameObject.SetActive(false);
    }

    // ================================================================ wires
    RectTransform Wire(Color col)
    {
        var w = R("Wire", wireLayer, C, C, Vector2.zero, new Vector2(10, 22));
        w.pivot = new Vector2(0, 0.5f);
        var img = w.gameObject.AddComponent<Image>(); img.color = col; img.raycastTarget = false;
        var ol = w.gameObject.AddComponent<Outline>(); ol.effectColor = Ink; ol.effectDistance = new Vector2(4, 4);
        return w;
    }

    static void UpdateWire(RectTransform w, Vector2 a, Vector2 b)
    {
        if (w == null) return;
        var d = b - a;
        w.anchoredPosition = a;
        w.sizeDelta = new Vector2(d.magnitude, 22);
        w.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
    }

    Vector2 PlugEnd(int c) => (Vector2)root.InverseTransformPoint(plugs[c].TransformPoint(new Vector3(plugs[c].rect.xMax, 0)));
    Vector2 PortEnd(int p) => (Vector2)root.InverseTransformPoint(ports[p].TransformPoint(new Vector3(ports[p].rect.xMin + 24, 0)));

    Vector2 ScreenToLocal(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, null, out var local);
        return local;
    }

    int CableUnder(Vector2 screen)
    {
        for (int i = 0; i < plugs.Count; i++) if (RectTransformUtility.RectangleContainsScreenPoint(plugs[i], screen, null)) return i;
        return -1;
    }

    int PortUnder(Vector2 screen)
    {
        for (int i = 0; i < ports.Count; i++)
        {
            var r = ports[i];
            // generous hit box
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r, screen, null, out var l);
            var rect = r.rect; rect.xMin -= 40; rect.xMax += 40; rect.yMin -= 20; rect.yMax += 20;
            if (rect.Contains(l)) return i;
        }
        return -1;
    }

    static bool PointerState(out Vector2 pos, out bool down, out bool up)
    {
#if ENABLE_INPUT_SYSTEM
        var p = UnityEngine.InputSystem.Pointer.current;
        if (p == null) { pos = default; down = up = false; return false; }
        pos = p.position.ReadValue();
        down = p.press.wasPressedThisFrame;
        up = p.press.wasReleasedThisFrame;
        return true;
#else
        pos = Input.mousePosition;
        down = Input.GetMouseButtonDown(0);
        up = Input.GetMouseButtonUp(0);
        return true;
#endif
    }

    // ================================================================ UI
    void BuildUI()
    {
        var canvasGO = new GameObject("Wire Game UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        OHPopup.EnsureEventSystem();

        var bg = R("Background", canvasGO.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var bgImg = bg.gameObject.AddComponent<Image>(); bgImg.color = Navy;
        if (bgTile != null) { bgImg.sprite = bgTile; bgImg.type = Image.Type.Tiled; bgImg.color = Color.white; }

        root = R("Layout", canvasGO.transform, C, C, Vector2.zero, new Vector2(1920, 1080));

        var head = T("Title", root, title, 44, Amber, TextAlignmentOptions.Center, headFont);
        Box(head.rectTransform, 0, 478, 1600, 70);
        var sub = T("Subtitle", root, subtitle, 30, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(sub.rectTransform, 0, 418, 1700, 50);

        // left: loose cables
        var left = Card("Loose Cables", root, -560, 60, 520, 600);
        var lh = T("Heading", left, "LOOSE CABLES", 24, Muted, TextAlignmentOptions.Center, headFont);
        Box(lh.rectTransform, 0, 255, 480, 40);
        // right: server rack
        var right = Card("Server Rack", root, 560, 60, 520, 600);
        var rh = T("Heading", right, "SERVER RACK", 24, Muted, TextAlignmentOptions.Center, headFont);
        Box(rh.rectTransform, 0, 255, 480, 40);
        if (serverIcon != null)
        {
            var si = R("Rack Art", right, C, C, new Vector2(170, 0), new Vector2(150, 360)).gameObject.AddComponent<Image>();
            si.sprite = serverIcon; si.preserveAspect = true; si.color = new Color(1, 1, 1, 0.9f);
        }

        float[] ys = { 165, 55, -55, -165 };
        for (int i = 0; i < cables.Length && i < ys.Length; i++)
        {
            var label = T("Label " + i, left, cables[i].name, 26, Cream, TextAlignmentOptions.MidlineRight, bodyFont);
            Box(label.rectTransform, -60, ys[i], 300, 60);
            var plug = R("Cable " + i, left, C, C, new Vector2(170, ys[i]), new Vector2(120, 64));
            var pi = plug.gameObject.AddComponent<Image>(); pi.color = cables[i].color;
            var po = plug.gameObject.AddComponent<Outline>(); po.effectColor = Ink; po.effectDistance = new Vector2(4, 4);
            var tip = R("Tip", plug, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(10, 0), new Vector2(20, 30));
            tip.gameObject.AddComponent<Image>().color = Muted;
            plugs.Add(plug);
        }

        // ports in a shuffled order
        var order = new List<int>(); for (int i = 0; i < cables.Length; i++) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }
        if (order.Count > 1 && SameOrder(order)) (order[0], order[1]) = (order[1], order[0]);
        for (int i = 0; i < order.Count && i < ys.Length; i++)
        {
            int c = order[i];
            var ring = R("Port " + i, right, C, C, new Vector2(-110, ys[i]), new Vector2(150, 76));
            ring.gameObject.AddComponent<Image>().color = cables[c].color;
            var hole = R("Socket", ring, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20, -20));
            hole.gameObject.AddComponent<Image>().color = Ink;
            var led = R("LED", right, C, C, new Vector2(-10, ys[i] + 20), new Vector2(22, 22)).gameObject.AddComponent<Image>();
            led.color = Red;
            var pl = T("PortLabel " + i, ring, "", 16, Cream, TextAlignmentOptions.Center, bodyFont);
            OHPopup.Place(pl.rectTransform, Vector2.zero, Vector2.one, new Vector2(12, 8), new Vector2(-12, -8));
            pl.enableAutoSizing = true; pl.fontSizeMin = 10; pl.fontSizeMax = 16;
            ports.Add(ring); portCable.Add(c); portLeds.Add(led); portLabels.Add(pl);
        }

        wireLayer = R("Wires", root, C, C, Vector2.zero, new Vector2(1920, 1080));

        // info strip
        var info = Card("Info", root, 0, -365, 1560, 150);
        infoCard = info;
        infoTitle = T("InfoTitle", info, "PLUG THE CABLES BACK IN", 24, Amber, TextAlignmentOptions.TopLeft, headFont);
        OHPopup.Place(infoTitle.rectTransform, Vector2.zero, Vector2.one, new Vector2(36, 96), new Vector2(-36, -16));
        counter = T("Counter", info, "CABLES  0 / " + cables.Length, 22, Muted, TextAlignmentOptions.TopRight, headFont);
        OHPopup.Place(counter.rectTransform, Vector2.zero, Vector2.one, new Vector2(36, 96), new Vector2(-36, -18));
        infoText = T("InfoText", info, "Drag a cable from the left to the port with the same colour.", 32, Cream, TextAlignmentOptions.TopLeft, bodyFont);
        OHPopup.Place(infoText.rectTransform, Vector2.zero, Vector2.one, new Vector2(36, 12), new Vector2(-236, -60));   // room for the HINT button
        infoText.enableAutoSizing = true; infoText.fontSizeMin = 22; infoText.fontSizeMax = 32;
    }

    static bool SameOrder(List<int> o) { for (int i = 0; i < o.Count; i++) if (o[i] != i) return false; return true; }

    void Overlay(string heading, string body, string button, System.Action onClick)
    {
        var o = R("Overlay", root.parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        var card = Card("Card", o, 0, 0, 1240, 680);
        var h = T("Heading", card, heading, 40, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 270, 1100, 70);
        var t = T("Body", card, body, 32, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 30, 1100, 380);
        t.enableAutoSizing = true; t.fontSizeMin = 20; t.fontSizeMax = 32; t.lineSpacing = 6;
        var b = Btn(card, button, new Vector2(0, -260), new Vector2(460, 90), Amber, Ink);
        b.onClick.AddListener(() => { Play(clickClip); Destroy(overlay); overlay = null; onClick?.Invoke(); });
    }

    // ---------------- helpers ----------------
    RectTransform Card(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = R(name, parent, C, C, new Vector2(x, y), new Vector2(w, h));
        var img = rt.gameObject.AddComponent<Image>(); img.color = DeepBlue;
        var border = rt.gameObject.AddComponent<Outline>(); border.effectColor = Track; border.effectDistance = new Vector2(6, 6);
        var shadow = rt.gameObject.AddComponent<Shadow>(); shadow.effectColor = Ink; shadow.effectDistance = new Vector2(10, -10);
        return rt;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Color fg)
    {
        var r = R(label, parent, C, C, pos, size);
        var img = r.gameObject.AddComponent<Image>(); img.color = bg;
        if (buttonSprite != null) { img.sprite = buttonSprite; img.type = Image.Type.Sliced; }
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
        var t = T("Label", r, label, 28, fg, TextAlignmentOptions.Center, bodyFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 4), new Vector2(-20, -4));
        t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = 28;
        return b;
    }

    static RectTransform R(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        => OHPopup.Rect(name, parent, aMin, aMax, pos, size);

    static void Box(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = C; rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    static TextMeshProUGUI T(string name, Transform parent, string s, float size, Color c, TextAlignmentOptions a, TMP_FontAsset f)
    {
        var t = OHPopup.Text(name, parent, s, size, c, a);
        if (f != null) t.font = f;
        return t;
    }

    void Play(AudioClip clip)
    {
        if (audioSource == null || clip == null) return;
        float v = clip == correctClip ? correctVolume : clip == wrongClip ? wrongVolume : clip == completeClip ? completeVolume : 1f;
        audioSource.PlayOneShot(clip, v);
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
