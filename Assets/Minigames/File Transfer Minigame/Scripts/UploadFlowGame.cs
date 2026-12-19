using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// File Transfer minigame (reworked after the 20 Nov meeting + playtest feedback).
// The player follows ONE file on its journey:  Upload Screen -> Network -> Server -> Cloud  (then a quick download back).
// At every stop: a 1-sentence explanation of what's happening + one Level 1 question.
// Wrong answer -> a hint and try again (no guessing your way through). Right answer -> 1-sentence "why", then the file moves on.
// The whole UI is built from code at runtime, so nothing overlaps. Set up by
// Tools > File Transfer Game > Build Upload Flow (Level 1).
public class UploadFlowGame : MonoBehaviour
{
    [Header("Quest")]
    public string questName = "Download/Upload Game";   // must match the name in QuestManager

    [Header("Story (edit freely)")]
    public string title = "FILE TRANSFER";
    public string subtitle = "Archie's Open House video is stuck! Follow it all the way to the NYP Cloud.";
    public string[] stageNames = { "Upload Screen", "Network", "Server", "Cloud" };
    [TextArea(2, 3)]
    public string[] stageSentences =
    {
        "You choose a file and press Upload. Your device chops it into small pieces called packets, ready to travel.",
        "The packets travel across the internet - through Wi-Fi, cables and routers - to reach a data centre.",
        "A server in the data centre catches every packet and puts your file back together.",
        "The cloud stores your file safely, with backup copies, so you can open it on any device, anywhere.",
    };
    [TextArea(2, 3)]
    public string downloadSentence = "Downloading is the same trip in reverse: the cloud sends a copy of the file back to any device you sign in on.";

    [Header("Art (filled in by the builder)")]
    public Sprite panelSprite;
    public Sprite buttonSprite, chipSprite, bgTile, fileIcon, checkIcon, arrowIcon;
    public Sprite laptopIcon, networkIcon, serverIcon, cloudSleep, cloudNeutral, cloudHappy;
    public TMP_FontAsset headFont, bodyFont;

    [Header("Audio (optional)")]
    public AudioSource audioSource;
    public AudioClip clickClip, correctClip, wrongClip, moveClip, completeClip;
    [Tooltip("Right / wrong / finished sounds are played softer than clicks")]
    [Range(0, 1)] public float correctVolume = 0.35f, wrongVolume = 0.35f, completeVolume = 0.5f;

    // colours (match the pixel theme)
    static readonly Color Navy = Hex("#141B2E"), Ink = Hex("#0B0F1C"), Cream = Hex("#FBF6E9"), Amber = Hex("#F5C04A"),
        Emerald = Hex("#3DDC97"), DeepBlue = Hex("#232A4D"), Track = Hex("#2C3560"), Muted = Hex("#AEB8DA"), Red = Hex("#E8505B");

    const int STOPS = 4;
    RectTransform root, fileRT, laptopB;
    readonly RectTransform[] nodes = new RectTransform[STOPS];
    readonly Image[] nodeFrames = new Image[STOPS];
    readonly Image[] nodeChecks = new Image[STOPS];
    readonly Image[] links = new Image[STOPS - 1];
    Image cloudImage;
    TextMeshProUGUI stepText, infoTitle, infoText, questionText, feedbackText;
    readonly Button[] options = new Button[3];
    readonly TextMeshProUGUI[] optionLabels = new TextMeshProUGUI[3];
    Button continueButton;
    GameObject questionCard, overlay;
    int stage;
    bool waitingForAnswer, waitingForContinue;
    MinigameHint hint;
    RectTransform infoCard;

    void Start()
    {
        BuildUI();
        hint = MinigameHint.Create(root.parent, new Vector2(1, 1), new Vector2(-150, -150), () => waitingForAnswer, ShowHint, 20f)
            .Dock(infoCard, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 14), new Vector2(190, 58));
        ShowIntro();
    }

    // ================================================================ flow
    void ShowIntro()
    {
        Overlay("HOW TO PLAY",
            "Your file has to travel <color=#F5C04A>Upload Screen  >  Network  >  Server  >  Cloud</color>.\n\n" +
            "At each stop, read what's happening, then answer one quick question to send the file on.\n\n" +
            "Not sure? Pick your best guess - a wrong answer gives you a <color=#3DDC97>hint</color> and you can try again.",
            "Start upload", () => StartCoroutine(Begin()));
    }

    IEnumerator Begin()
    {
        stage = 0;
        SetNodeStates();
        yield return MoveFile(nodes[0].anchoredPosition, nodes[0].anchoredPosition, 0.01f);
        ShowStage();
    }

    void ShowStage()
    {
        SetNodeStates();
        stepText.text = "STOP " + (stage + 1) + " / " + STOPS;
        infoTitle.text = stageNames[stage].ToUpper();
        infoText.text = stageSentences[stage];
        var q = Question(stage);
        questionCard.SetActive(true);
        questionText.text = q.prompt;
        feedbackText.text = "";
        ((RectTransform)feedbackText.transform).anchoredPosition = new Vector2(0, -170);
        continueButton.gameObject.SetActive(false);
        for (int i = 0; i < options.Length; i++)
        {
            bool has = i < q.options.Length;
            options[i].gameObject.SetActive(has);
            ((RectTransform)options[i].transform).anchoredPosition = new Vector2(0, 75 - i * 84);
            if (!has) continue;
            options[i].interactable = true;
            options[i].GetComponent<Image>().color = Cream;
            optionLabels[i].text = (i + 1) + ".  " + q.options[i];
            optionLabels[i].color = Ink;
        }
        waitingForAnswer = true;
    }

    void Answer(int i)
    {
        if (!waitingForAnswer || !options[i].interactable) return;
        var q = Question(stage);
        if (i == q.correct)
        {
            waitingForAnswer = false;
            Play(correctClip);
            if (hint != null) hint.Progress();
            for (int k = 0; k < options.Length; k++) if (k != i) options[k].gameObject.SetActive(false);
            options[i].GetComponent<Image>().color = Emerald;
            options[i].interactable = false;
            // correct answer moves to the top row, the explanation under it, the button at the bottom (no overlap)
            ((RectTransform)options[i].transform).anchoredPosition = new Vector2(0, 75);
            ((RectTransform)feedbackText.transform).anchoredPosition = new Vector2(0, -15);
            feedbackText.color = Emerald;
            feedbackText.text = "<b>Correct!</b>  " + q.why;
            continueButton.gameObject.SetActive(true);
            continueButton.GetComponentInChildren<TextMeshProUGUI>().text = stage < STOPS - 1 ? "Send it on  >" : "Store it in the cloud  >";
            waitingForContinue = true;
        }
        else
        {
            Play(wrongClip);
            options[i].interactable = false;
            options[i].GetComponent<Image>().color = Red;
            optionLabels[i].color = Cream;
            feedbackText.color = Amber;
            feedbackText.text = "<b>Not quite - hint:</b>  " + q.hint;
        }
    }

    // hint: point at the explanation above and take away one wrong answer
    void ShowHint()
    {
        if (!waitingForAnswer) return;
        var q = Question(stage);
        int removed = -1;
        for (int k = 0; k < options.Length && k < q.options.Length; k++)
            if (k != q.correct && options[k].interactable && options[k].gameObject.activeSelf) { removed = k; break; }
        if (removed >= 0)
        {
            options[removed].interactable = false;
            options[removed].GetComponent<Image>().color = new Color(1, 1, 1, 0.25f);
            optionLabels[removed].color = Muted;
        }
        feedbackText.color = Amber;
        feedbackText.text = "<b>Hint:</b>  the answer is in the box above (" + stageNames[stage] + "). " +
            (removed >= 0 ? "One wrong answer has been crossed out. " : "") + q.hint;
        StartCoroutine(MinigameHint.Pulse((RectTransform)infoText.transform.parent));
    }

    void Continue()
    {
        if (!waitingForContinue) return;
        waitingForContinue = false;
        Play(clickClip);
        StartCoroutine(NextStop());
    }

    IEnumerator NextStop()
    {
        questionCard.SetActive(false);
        nodeChecks[stage].enabled = true;
        nodeFrames[stage].color = Emerald;
        if (stage < STOPS - 1)
        {
            links[stage].color = Emerald;
            infoTitle.text = "SENDING...";
            infoText.text = "Your file is on its way to the " + stageNames[stage + 1] + ".";
            Play(moveClip);
            yield return MoveFile(nodes[stage].anchoredPosition, nodes[stage + 1].anchoredPosition, 1.1f);
            stage++;
            if (stage == STOPS - 1 && cloudNeutral != null) cloudImage.sprite = cloudNeutral;
            ShowStage();
        }
        else
        {
            // uploaded! cloud wakes up, then a quick download back to a second device
            if (cloudHappy != null) cloudImage.sprite = cloudHappy;
            infoTitle.text = "UPLOADED!";
            infoText.text = "Archie's video is safe in the NYP Cloud.";
            yield return new WaitForSeconds(1.0f);
            laptopB.gameObject.SetActive(true);
            infoTitle.text = "NOW: DOWNLOAD";
            infoText.text = downloadSentence;
            Play(moveClip);
            yield return MoveFile(nodes[STOPS - 1].anchoredPosition, laptopB.anchoredPosition, 1.6f);
            yield return new WaitForSeconds(1.6f);
            Play(completeClip);
            Overlay("TRANSFER COMPLETE!",
                "You just did what the cloud does billions of times a day:\n\n" +
                "<color=#F5C04A>Upload Screen</color>  -  the file is split into packets\n" +
                "<color=#F5C04A>Network</color>  -  packets travel over the internet\n" +
                "<color=#F5C04A>Server</color>  -  a data-centre computer rebuilds the file\n" +
                "<color=#F5C04A>Cloud</color>  -  it's stored safely, ready to download anywhere",
                "Finish", Finish);
        }
    }

    void Finish()
    {
        QuestNavigator.FinishQuest(questName);      // "Did you know?" card, tick the quest, back to the map
    }

    IEnumerator MoveFile(Vector2 from, Vector2 to, float seconds)
    {
        float t = 0;
        while (t < seconds)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / seconds));
            var p = Vector2.Lerp(from, to, k);
            p.y += Mathf.Sin(k * Mathf.PI) * 60f + 120f;     // hop over the boxes
            fileRT.anchoredPosition = p;
            yield return null;
        }
        fileRT.anchoredPosition = to + new Vector2(0, 120f);
    }

    void Update()
    {
        // keyboard: 1/2/3 answer, Space/Enter continue
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        if (waitingForAnswer)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Answer(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Answer(1);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) Answer(2);
        }
        if (waitingForContinue && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) Continue();
#else
        if (waitingForAnswer)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Answer(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Answer(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) Answer(2);
        }
        if (waitingForContinue && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))) Continue();
#endif
    }

    // one random question per stop (OHContent.UploadQuestionPools), picked once per game
    OHContent.Question[] picked;
    OHContent.Question Question(int i)
    {
        if (picked == null) picked = OHContent.PickUploadQuestions();
        return picked[Mathf.Clamp(i, 0, picked.Length - 1)];
    }

    void SetNodeStates()
    {
        for (int i = 0; i < STOPS; i++)
        {
            bool done = i < stage, now = i == stage;
            nodeFrames[i].color = done ? Emerald : now ? Amber : Track;
            nodeChecks[i].enabled = done;
            var icon = nodes[i].Find("Icon").GetComponent<Image>();
            icon.color = (done || now) ? Color.white : new Color(1, 1, 1, 0.45f);
        }
        for (int i = 0; i < links.Length; i++) links[i].color = i < stage ? Emerald : Track;
    }

    // ================================================================ UI
    void BuildUI()
    {
        var canvasGO = new GameObject("Upload Flow UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;      // under the shared HUD (10)
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;               // whole layout always visible
        OHPopup.EnsureEventSystem();

        // background
        var bg = R("Background", canvasGO.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = Navy;
        if (bgTile != null) { bgImg.sprite = bgTile; bgImg.type = Image.Type.Tiled; bgImg.color = Color.white; }

        root = R("Layout", canvasGO.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920, 1080));

        // header
        var head = T("Title", root, title, 44, Amber, TextAlignmentOptions.Center, headFont);
        Box(head.rectTransform, 0, 478, 1600, 70);
        var sub = T("Subtitle", root, subtitle, 30, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(sub.rectTransform, 0, 418, 1600, 50);

        // journey: 4 stops + links
        float[] xs = { -630, -210, 210, 630 };
        const float y = 215;
        for (int i = 0; i < STOPS - 1; i++)
        {
            var l = R("Link " + i, root, C, C, new Vector2((xs[i] + xs[i + 1]) / 2, y), new Vector2(420 - 220, 14));
            links[i] = l.gameObject.AddComponent<Image>(); links[i].color = Track;
            var arrow = R("Arrow", l, C, C, Vector2.zero, new Vector2(44, 44)).gameObject.AddComponent<Image>();
            arrow.sprite = arrowIcon; arrow.preserveAspect = true; arrow.enabled = arrowIcon != null;
        }
        Sprite[] icons = { laptopIcon, networkIcon, serverIcon, cloudSleep };
        for (int i = 0; i < STOPS; i++)
        {
            var n = R("Stop " + (i + 1), root, C, C, new Vector2(xs[i], y), new Vector2(220, 220));
            nodeFrames[i] = n.gameObject.AddComponent<Image>(); nodeFrames[i].color = Track;
            var inner = R("Inner", n, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-16, -16));
            var innerImg = inner.gameObject.AddComponent<Image>(); innerImg.color = DeepBlue;
            if (panelSprite != null) { innerImg.sprite = panelSprite; innerImg.type = Image.Type.Sliced; innerImg.color = Color.white; }
            var icon = R("Icon", n, C, C, new Vector2(0, 6), new Vector2(150, 150)).gameObject.AddComponent<Image>();
            icon.sprite = icons[i]; icon.preserveAspect = true;
            if (i == STOPS - 1) cloudImage = icon;
            var check = R("Check", n, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(64, 64)).gameObject.AddComponent<Image>();
            check.sprite = checkIcon; check.enabled = false; nodeChecks[i] = check;
            var lbl = T("Label", root, stageNames[i], 28, Cream, TextAlignmentOptions.Center, bodyFont);
            Box(lbl.rectTransform, xs[i], y - 140, 320, 40);
            nodes[i] = n;
        }

        // second device for the download at the end (appears under the cloud)
        laptopB = R("Any device", root, C, C, new Vector2(855, 215), new Vector2(150, 150));
        var lb = laptopB.gameObject.AddComponent<Image>(); lb.sprite = laptopIcon; lb.preserveAspect = true;
        var lbl2 = T("Label", laptopB, "Any device", 24, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(lbl2.rectTransform, 0, -110, 200, 40);
        laptopB.gameObject.SetActive(false);

        // the travelling file
        fileRT = R("File", root, C, C, new Vector2(xs[0], y + 120), new Vector2(64, 86));
        var fi = fileRT.gameObject.AddComponent<Image>(); fi.sprite = fileIcon; fi.preserveAspect = true;
        if (fileIcon == null) fi.color = Cream;

        // info strip (what's happening at this stop)
        var info = Card("Info", root, 0, -20, 1560, 130);
        infoCard = info;
        infoTitle = T("InfoTitle", info, "", 24, Amber, TextAlignmentOptions.TopLeft, headFont);
        Fill(infoTitle.rectTransform, 36, 80, -36, -14);
        stepText = T("Step", info, "", 22, Muted, TextAlignmentOptions.TopRight, headFont);
        Fill(stepText.rectTransform, 36, 80, -36, -16);
        infoText = T("InfoText", info, "", 32, Cream, TextAlignmentOptions.TopLeft, bodyFont);
        Fill(infoText.rectTransform, 36, 10, -236, -52);   // room for the HINT button
        infoText.enableAutoSizing = true; infoText.fontSizeMin = 22; infoText.fontSizeMax = 32;

        // question card
        var qc = Card("Question", root, 0, -312, 1560, 420);
        questionCard = qc.gameObject;
        questionText = T("Prompt", qc, "", 34, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(questionText.rectTransform, 0, 160, 1460, 70);
        questionText.enableAutoSizing = true; questionText.fontSizeMin = 24; questionText.fontSizeMax = 34;
        for (int i = 0; i < 3; i++)
        {
            var b = R("Option " + (i + 1), qc, C, C, new Vector2(0, 75 - i * 84), new Vector2(1240, 72));
            var img = b.gameObject.AddComponent<Image>(); img.color = Cream;
            if (buttonSprite != null) { img.sprite = buttonSprite; img.type = Image.Type.Sliced; }
            options[i] = b.gameObject.AddComponent<Button>(); options[i].targetGraphic = img;
            var cols = options[i].colors; cols.disabledColor = Color.white; options[i].colors = cols;   // keep red / green when locked
            int idx = i; options[i].onClick.AddListener(() => Answer(idx));
            optionLabels[i] = T("Label", b, "", 28, Ink, TextAlignmentOptions.Center, bodyFont);
            Fill(optionLabels[i].rectTransform, 24, 4, -24, -4);
            optionLabels[i].enableAutoSizing = true; optionLabels[i].fontSizeMin = 18; optionLabels[i].fontSizeMax = 28;
        }
        feedbackText = T("Feedback", qc, "", 26, Amber, TextAlignmentOptions.Center, bodyFont);
        Box(feedbackText.rectTransform, 0, -170, 1460, 64);
        feedbackText.enableAutoSizing = true; feedbackText.fontSizeMin = 18; feedbackText.fontSizeMax = 26;
        var cb = R("Continue", qc, C, C, new Vector2(0, -120), new Vector2(520, 80));
        var cbi = cb.gameObject.AddComponent<Image>(); cbi.color = Amber;
        if (buttonSprite != null) { cbi.sprite = buttonSprite; cbi.type = Image.Type.Sliced; }
        continueButton = cb.gameObject.AddComponent<Button>(); continueButton.targetGraphic = cbi;
        continueButton.onClick.AddListener(Continue);
        var cbl = T("Label", cb, "Send it on  >", 30, Ink, TextAlignmentOptions.Center, bodyFont);
        Fill(cbl.rectTransform, 10, 4, -10, -4);
        continueButton.gameObject.SetActive(false);
        questionCard.SetActive(false);

        if (cloudSleep == null && cloudNeutral != null) cloudImage.sprite = cloudNeutral;
    }

    // full-screen card with one button (intro + finish)
    void Overlay(string heading, string body, string button, System.Action onClick)
    {
        if (overlay != null) Destroy(overlay);
        var o = R("Overlay", root.parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);
        var card = Card("Card", o, 0, 0, 1240, 680);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        var h = T("Heading", card, heading, 40, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 270, 1100, 70);
        var t = T("Body", card, body, 32, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 30, 1100, 380);
        t.enableAutoSizing = true; t.fontSizeMin = 20; t.fontSizeMax = 32; t.lineSpacing = 6;
        var b = R("Button", card, C, C, new Vector2(0, -260), new Vector2(460, 90));
        var bi = b.gameObject.AddComponent<Image>(); bi.color = Amber;
        if (buttonSprite != null) { bi.sprite = buttonSprite; bi.type = Image.Type.Sliced; }
        var btn = b.gameObject.AddComponent<Button>(); btn.targetGraphic = bi;
        btn.onClick.AddListener(() => { Play(clickClip); Destroy(overlay); overlay = null; onClick?.Invoke(); });
        var bl = T("Label", b, button, 32, Ink, TextAlignmentOptions.Center, bodyFont);
        Fill(bl.rectTransform, 10, 4, -10, -4);
    }

    // ---------------- helpers ----------------
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    RectTransform Card(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = R(name, parent, C, C, new Vector2(x, y), new Vector2(w, h));
        // dark card with a chunky pixel border + drop shadow (text on it is cream)
        var img = rt.gameObject.AddComponent<Image>(); img.color = DeepBlue;
        var border = rt.gameObject.AddComponent<Outline>(); border.effectColor = Track; border.effectDistance = new Vector2(6, 6);
        var shadow = rt.gameObject.AddComponent<Shadow>(); shadow.effectColor = Ink; shadow.effectDistance = new Vector2(10, -10);
        return rt;
    }

    static RectTransform R(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
        => OHPopup.Rect(name, parent, aMin, aMax, pos, size);

    static void Box(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = C; rt.anchoredPosition = new Vector2(x, y); rt.sizeDelta = new Vector2(w, h);
    }

    static void Fill(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(r, t);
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
