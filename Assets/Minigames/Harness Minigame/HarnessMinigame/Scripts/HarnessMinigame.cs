using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// "Rebuild the Booth Page" - AI website builder harness mini-game (image-based version).
// Each screen = one background Image + separate button/card Images on top.
// Card + phone sprites are loaded by name from  Assets/Resources/Harness/...
// so you only drag the Image objects in, not every sprite.
public class HarnessMinigame : MonoBehaviour
{
    [Header("Panels (one per screen)")]
    public GameObject storyPanel;
    public GameObject builderPanel;
    public GameObject recapPanel;
    public GameObject quizPanel;
    public GameObject yourTurnPanel;
    public GameObject handoffPanel;
    public GameObject hud;                       // meter fill + % (shown while the mini-game is open)

    [Header("Builder")]
    public Image[] roleCards = new Image[3];     // Image components, in order 0,1,2
    public Image[] briefCards = new Image[3];
    public Image[] rulesCards = new Image[3];
    public Image phoneScreen;                    // sits BEHIND the phone_frame image
    public TMP_Text meiText;                     // text inside the dialogue box
    public TMP_Text checklistText;
    public GameObject generateButton;            // btn_generate / btn_generate_again
    public GameObject builderContinueButton;     // btn_continue_wide (hidden at start)

    [Header("Quiz")]
    public Image[] answerCards = new Image[3];
    public TMP_Text explanationText;
    public GameObject quizContinueButton;
    public int correctAnswer = 1;
    [TextArea] public string explanation = "The AI worked fine. It just followed its instructions, which told it to act like a poet. Good instructions lead to good results.";

    [Header("Your Turn")]
    public Image[] topicCards = new Image[4];
    public Image[] vibeCards = new Image[3];
    public GameObject[] swatchRings = new GameObject[4];
    public Image[] mustCards = new Image[4];
    public TMP_Text templateText;                // inside the prompt box
    public TMP_Text yourTurnError;

    [Header("Handoff")]
    public TMP_Text handoffPromptText;
    public string websiteUrl = "https://your-friends-site.com";
    public TMP_Text copyLabel;                   // label on the COPY button (shows "COPIED!")

    [Header("Quest")]
    public QuestCompleteTrigger questTrigger;

    // ---------- state ----------
    int role = -1, brief = -1, rules = -1, topic = -1, vibe = -1, colour = -1;
    readonly List<int> must = new List<int>();
    bool questDone, generating, reachedHandoff;
    MinigameHint hint;
    Sprite[] pages;          // 27 preview pages, index = role*9 + brief*3 + rules
    Sprite screenEmpty, screenLoading;

    readonly string[] topicText = { "a page for my CCA: [type your CCA name]", "a page about my hobby: [type your hobby]", "a page for my dream business: [type your idea]", "a page for an event: [type the event]" };
    readonly string[] vibeText = { "clear and simple", "fun and playful", "bold and exciting" };
    readonly string[] colourText = { "blue", "purple", "red", "green" };
    readonly string[] mustText = { "a big button", "a photo section", "a contact section", "a schedule" };

    [Header("Start")]
    public bool startHidden = false;             // false = opens as soon as the Harness scene loads
    [Tooltip("Must match the quest name in QuestManager")]
    public string questName = "Harness Game";

    void Start()
    {
        if (startHidden) ShowOnly(null);
        else Open();
        var canvas = builderPanel != null ? builderPanel.transform.parent : transform;
        hint = MinigameHint.Create(canvas, new Vector2(1, 1), new Vector2(-150, -150),
            () => (builderPanel != null && builderPanel.activeInHierarchy && !(role == 0 && brief == 0 && rules == 0)) || (quizPanel != null && quizPanel.activeInHierarchy && quizContinueButton != null && !quizContinueButton.activeSelf)
                  || (yourTurnPanel != null && yourTurnPanel.activeInHierarchy),
            ShowHint, 25f)
            // next to the instruction text of whichever screen is showing (Mei's box / the quiz answer / Your Turn)
            .Dock(HintBox, HintSpot);
    }

    // the box (panel with a background) that holds each screen's instruction text
    RectTransform HintBox()
    {
        if (builderPanel != null && builderPanel.activeInHierarchy) return BoxOf(meiText);
        if (quizPanel != null && quizPanel.activeInHierarchy)      // where CONTINUE appears once answered (free until then)
            return quizContinueButton != null ? quizContinueButton.transform.parent as RectTransform : BoxOf(explanationText, outermost: true);
        if (yourTurnPanel != null && yourTurnPanel.activeInHierarchy) return BoxOf(templateText != null ? templateText : yourTurnError);
        return null;
    }

    // Mei's box / the Your Turn prompt box: just above the box, right-aligned (clear of the text).
    // Quiz: inside the question card, bottom-right (the Continue button only shows up after answering).
    (Vector2, Vector2, Vector2) HintSpot(RectTransform box)
    {
        if (quizPanel != null && quizPanel.activeInHierarchy)
        {
            var c = quizContinueButton != null ? quizContinueButton.transform as RectTransform : null;
            if (c != null && box == c.parent)
            {
                // right edge of the hint lines up with the right edge of CONTINUE, same height
                var a = (c.anchorMin + c.anchorMax) * 0.5f;
                var right = c.anchoredPosition + new Vector2((1f - c.pivot.x) * c.rect.width, (0.5f - c.pivot.y) * c.rect.height);
                return (a, new Vector2(1, 0.5f), right);
            }
            return (new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 22));
        }
        // Your Turn: a bit higher so it clears the prompt box's frame
        bool yourTurn = yourTurnPanel != null && yourTurnPanel.activeInHierarchy;
        return (new Vector2(1, 1), new Vector2(1, 0), new Vector2(-8, yourTurn ? 36f : 28f));
    }

    // nearest parent with a background image that isn't the whole screen
    // (outermost: the biggest such parent instead of the nearest, e.g. the whole quiz card)
    static RectTransform BoxOf(TMP_Text t, bool outermost = false)
    {
        if (t == null) return null;
        var root = t.canvas != null ? t.canvas.rootCanvas.transform as RectTransform : null;
        float w = root != null ? root.rect.width : 1920f;
        RectTransform found = null;
        for (var p = t.rectTransform.parent as RectTransform; p != null; p = p.parent as RectTransform)
            if (p.GetComponent<Image>() != null && p.rect.width < w * 0.9f)
            {
                found = p;
                if (!outermost) break;
            }
        return found != null ? found : t.rectTransform;
    }

    // hint for new players: point at what to do next on this screen
    void ShowHint()
    {
        RectTransform target = null;
        if (builderPanel != null && builderPanel.activeInHierarchy)
        {
            string msg;
            if (role != 0) { target = Rt(roleCards, 0); msg = "Hint: ROLE row - pick the helper who writes <b>short, friendly</b> text for NYP Open House visitors."; }
            else if (brief != 0) { target = Rt(briefCards, 0); msg = "Hint: BRIEF row - give the AI the <b>real booth details</b>: where, when, and a find-us button."; }
            else if (rules != 0) { target = Rt(rulesCards, 0); msg = "Hint: RULES row - visitors use their phones, so the page must be <b>phone-friendly</b> and easy to read."; }
            else { target = generateButton ? generateButton.GetComponent<RectTransform>() : null; msg = "All 3 rows look good - press <b>GENERATE</b>!"; }
            if (meiText) meiText.text = msg;
        }
        else if (quizPanel != null && quizPanel.activeInHierarchy)
        {
            if (explanationText) explanationText.text = "<color=#B8780F>Hint:</color> did the AI break, or did it just do what its instructions told it to do?";
        }
        else if (yourTurnPanel != null && yourTurnPanel.activeInHierarchy)
        {
            string msg;
            if (topic < 0) { target = Rt(topicCards, 0); msg = "Hint: first pick what your page is about."; }
            else if (vibe < 0) { target = Rt(vibeCards, 0); msg = "Hint: now pick a vibe for the words."; }
            else if (colour < 0) { target = swatchRings.Length > 0 && swatchRings[0] ? swatchRings[0].transform.parent as RectTransform : null; msg = "Hint: pick a colour theme."; }
            else if (must.Count == 0) { target = Rt(mustCards, 0); msg = "Hint: pick up to 2 things your page must have."; }
            else msg = "Your prompt is ready - press <b>BUILD IT FOR REAL</b>!";
            if (yourTurnError) yourTurnError.text = "<color=#B8780F>" + msg + "</color>";
        }
        if (target != null) StartCoroutine(MinigameHint.Pulse(target));
    }

    static RectTransform Rt(Image[] cards, int i) => cards != null && i < cards.Length && cards[i] ? cards[i].rectTransform : null;

    void Awake()
    {
        pages = Resources.LoadAll<Sprite>("Harness/Phone/Pages");
        System.Array.Sort(pages, (a, b) => string.Compare(a.name, b.name));   // page_00 ... page_26
        screenEmpty = Resources.Load<Sprite>("Harness/Phone/screen_empty");
        screenLoading = Resources.Load<Sprite>("Harness/Phone/screen_loading");
        if (pages.Length != 27) Debug.LogWarning("[Harness] Expected 27 preview pages in Resources/Harness/Phone/Pages, found " + pages.Length);
    }

    // =========================================================
    // NAVIGATION
    // =========================================================
    public void Open()                       // call from the NPC / terminal
    {
        role = brief = rules = topic = vibe = colour = -1;
        must.Clear();
        reachedHandoff = false;
        // start at the story screen, or the builder if this scene has no story panel
        if (storyPanel != null) ShowOnly(storyPanel);
        else GoToBuilder();
    }

    // back to the game button completes harness once the player reaches the final handoff screen
    public void Close()
    {
        bool finished = reachedHandoff || (handoffPanel != null && handoffPanel.activeInHierarchy);
        ShowOnly(null);
        if (finished && !questDone)
        {
            CompleteQuest();
            return;
        }
        if (QuestNavigator.Instance != null) QuestNavigator.ExitToMap();
    }

    public void GoToBuilder()
    {
        ShowOnly(builderPanel);
        SetRow(roleCards, "Builder/role", -1, "selected");
        SetRow(briefCards, "Builder/brief", -1, "selected");
        SetRow(rulesCards, "Builder/rules", -1, "selected");
        generating = false;
        if (phoneScreen) phoneScreen.sprite = screenEmpty;
        if (checklistText) checklistText.text = "";
        if (generateButton) generateButton.SetActive(true);
        if (builderContinueButton) builderContinueButton.SetActive(false);
        if (meiText) meiText.text = "Think of it like briefing a new helper: who should they be, what should they make, and what rules should they follow?";
    }

    public void GoToRecap() => ShowOnly(recapPanel);

    public void GoToQuiz()
    {
        ShowOnly(quizPanel);
        for (int i = 0; i < answerCards.Length; i++) SetCard(answerCards[i], "Quiz/answer_" + "ABC"[i], "normal");
        if (explanationText) explanationText.text = "";
        if (quizContinueButton) quizContinueButton.SetActive(false);
    }

    public void GoToYourTurn()
    {
        // the quest now completes when the visitor's real website is live (OnSiteVerified), not here
        ShowOnly(yourTurnPanel);
        SetRow(topicCards, "YourTurn/topic", -1, "selected");
        SetRow(vibeCards, "YourTurn/vibe", -1, "selected");
        SetRow(mustCards, "YourTurn/must", -1, "selected");
        foreach (var r in swatchRings) if (r) r.SetActive(false);
        if (yourTurnError) yourTurnError.text = "";
        UpdateTemplate();
    }

    void ShowOnly(GameObject panel)
    {
        foreach (var p in new[] { storyPanel, builderPanel, recapPanel, quizPanel, yourTurnPanel, handoffPanel })
            if (p != null) p.SetActive(p == panel);
        if (hud != null) hud.SetActive(panel != null);
    }

    // =========================================================
    // BUILDER (card Button OnClick with int 0/1/2)
    // =========================================================
    public void SelectRole(int i)  { role = i;  SetRow(roleCards, "Builder/role", i, "selected"); if (hint) hint.Progress(); }
    public void SelectBrief(int i) { brief = i; SetRow(briefCards, "Builder/brief", i, "selected"); if (hint) hint.Progress(); }
    public void SelectRules(int i) { rules = i; SetRow(rulesCards, "Builder/rules", i, "selected"); if (hint) hint.Progress(); }

    public void Generate()
    {
        if (generating) return;
        if (role < 0 || brief < 0 || rules < 0) { if (meiText) meiText.text = "Pick one card in every row first!"; return; }
        generating = true;
        StartCoroutine(GenerateRoutine());
    }

    IEnumerator GenerateRoutine()
    {
        if (phoneScreen) phoneScreen.sprite = screenLoading;
        yield return new WaitForSeconds(1f);
        int page = role * 9 + brief * 3 + rules;
        if (phoneScreen && pages != null && page < pages.Length) phoneScreen.sprite = pages[page];
        generating = false;

        bool roleOk = role == 0, briefOk = brief == 0, rulesOk = rules == 0;
        SetRow(roleCards, "Builder/role", role, roleOk ? "correct" : "wrong");
        SetRow(briefCards, "Builder/brief", brief, briefOk ? "correct" : "wrong");
        SetRow(rulesCards, "Builder/rules", rules, rulesOk ? "correct" : "wrong");

        if (checklistText) checklistText.text = Mark(briefOk) + " Shows booth info\n" + Mark(roleOk) + " Short, friendly words\n" + Mark(rulesOk) + " Readable on a phone";

        if (roleOk && briefOk && rulesOk)
        {
            if (meiText) meiText.text = "Perfect, visitors can find us now!";
            generateButton.SetActive(false);
            builderContinueButton.SetActive(true);
        }
        else
        {
            var bad = new List<string>();
            if (!roleOk) bad.Add("ROLE");
            if (!briefOk) bad.Add("BRIEF");
            if (!rulesOk) bad.Add("RULES");
            if (meiText) meiText.text = "Hmm, not quite. Check the " + string.Join(" and ", bad) + " row, then generate again.";
        }
    }

    // plain letters: the default TMP font has no tick/cross glyphs
    string Mark(bool ok) => ok ? "<color=#2EAA64><b>OK</b></color>" : "<color=#E24C46><b>X </b></color>";

    // =========================================================
    // QUIZ (answer Button OnClick with int 0/1/2)
    // =========================================================
    public void Answer(int i)
    {
        SetCard(answerCards[correctAnswer], "Quiz/answer_" + "ABC"[correctAnswer], "correct");
        if (i != correctAnswer) SetCard(answerCards[i], "Quiz/answer_" + "ABC"[i], "wrong");
        if (explanationText) explanationText.text = (i == correctAnswer ? "<color=#2EAA64>Correct!</color> " : "<color=#B8780F>Not quite.</color> ") + explanation;
        if (quizContinueButton) quizContinueButton.SetActive(true);
    }

    // =========================================================
    // YOUR TURN
    // =========================================================
    public void SelectTopic(int i) { topic = i; SetRow(topicCards, "YourTurn/topic", i, "selected"); UpdateTemplate(); if (hint) hint.Progress(); }
    public void SelectVibe(int i)  { vibe = i;  SetRow(vibeCards, "YourTurn/vibe", i, "selected");  UpdateTemplate(); if (hint) hint.Progress(); }

    public void SelectColour(int i)
    {
        colour = i;
        if (hint) hint.Progress();
        for (int k = 0; k < swatchRings.Length; k++) if (swatchRings[k]) swatchRings[k].SetActive(k == i);
        UpdateTemplate();
    }

    public void ToggleMust(int i)    // up to 2
    {
        if (must.Contains(i)) must.Remove(i);
        else { if (must.Count >= 2) must.RemoveAt(0); must.Add(i); }
        for (int k = 0; k < mustCards.Length; k++) SetCard(mustCards[k], "YourTurn/must_" + k, must.Contains(k) ? "selected" : "normal");
        UpdateTemplate();
    }

    bool TemplateDone => topic >= 0 && vibe >= 0 && colour >= 0 && must.Count > 0;

    string BuildPrompt(bool rich)
    {
        string v = vibe >= 0 ? vibeText[vibe] : "[pick a vibe]";
        string t = topic >= 0 ? topicText[topic] : "[pick what it's about]";
        string c = colour >= 0 ? colourText[colour] : "[pick a colour]";
        string m = must.Count > 0 ? string.Join(" and ", must.ConvertAll(x => mustText[x])) : "[pick up to 2]";
        if (rich) t = t.Replace("[", "<color=#8CB9EC>[").Replace("]", "]</color>");
        string R = rich ? "<color=#F2B33D>Role:</color>" : "Role:";
        string B = rich ? "<color=#F2B33D>Brief:</color>" : "Brief:";
        string U = rich ? "<color=#F2B33D>Rules:</color>" : "Rules:";
        return $"{R} You're a web designer. Write short, {v} text.\n{B} Make {t}. Include {m}.\n{U} Phone-friendly, {c} colour theme, {v} style.";
    }

    void UpdateTemplate() { if (templateText) templateText.text = BuildPrompt(true); if (yourTurnError) yourTurnError.text = ""; }

    public void BuildItForReal()
    {
        if (!TemplateDone) { if (yourTurnError) yourTurnError.text = "Pick an option in every section first."; return; }
        reachedHandoff = true;
        ShowOnly(handoffPanel);
        if (handoffPromptText) handoffPromptText.text = BuildPrompt(true);
    }

    // COPY button: puts the plain prompt (no colours) on the clipboard - works in WebGL too
    public void CopyPrompt()
    {
        WebClipboard.Copy(BuildPrompt(false));
        if (copyLabel != null) { StopCoroutine(nameof(CopiedFlash)); StartCoroutine(nameof(CopiedFlash)); }
    }

    IEnumerator CopiedFlash()
    {
        copyLabel.text = "COPIED!";
        yield return new WaitForSeconds(1.5f);
        copyLabel.text = "COPY";
    }

    // Publish: the visitor picks
    //   SIMULATED - stays in the game, no account needed (HarnessSimulator.cs: build -> preview -> "publish")
    //   REAL      - a short "make a free GitHub account" card (GitHubGuide.cs), then SUMO in a new tab
    public void OpenWebsite()
    {
        OHPopup.Ask("HOW DO YOU WANT TO PUBLISH?",
            "<b>Simulated</b> - stay in the game. See the AI build your page and watch it go live, no account needed.\n\n" +
            "<b>Real</b> - use SUMO, the real AI website builder, and put your page on the internet with a free GitHub account (opens a new tab).",
            "Simulated", "Real (GitHub)", OpenSimulator, () => GitHubGuide.Show(OpenSumo));
    }

    void OpenSimulator()
    {
        HarnessSimulator.Show(new HarnessSimulator.Choices
        {
            topic = topic, colour = colour, vibe = vibe, must = new List<int>(must), prompt = BuildPrompt(false)
        }, () => OHPopup.Show("NICE WORK!",
            "You briefed an AI with a role, a brief and rules - and it built and published your page.\n\n" +
            "That's exactly how SUMO works for real. Try it at home at <color=#F5C04A>sumo.nypcloud.com</color> with a free GitHub account!",
            null, 1f, 0f, "Continue", CompleteQuest));
    }

    void OpenSumo()
    {
        string prompt = UnityEngine.Networking.UnityWebRequest.EscapeURL(BuildPrompt(false));
        string url = (string.IsNullOrEmpty(SumoSettings.Url) ? websiteUrl : SumoSettings.Url) + "?prompt=" + prompt;   // link: Assets/Signup & SUMO/SumoSettings.cs
        WebClipboard.Copy(BuildPrompt(false));      // in case SUMO doesn't read ?prompt=, the visitor can just paste
        // SUMO card (Assets/Signup & SUMO/SumoEmbed.cs) with the finish line: paste the published GitHub Pages link
        SumoEmbed.Open(url, "SUMO  -  build your website with AI", OnSiteVerified, FinishWithoutSite);
    }

    // The visitor's site is live on GitHub Pages (SiteLink.Check): quest done -> Cloud Network bar goes up
    void OnSiteVerified(string siteUrl)
    {
        OHPopup.Show("YOUR WEBSITE IS LIVE!",
            "You wrote the prompt, SUMO's AI built the page, and GitHub Pages put it on the internet.\n\n" +
            "<color=#F5C04A>" + siteUrl + "</color>\n\nOpen it on your phone and show your friends!",
            null, 1f, 0f, "Awesome!", CompleteQuest);
    }

    // No GitHub account (or SUMO is busy): they still learnt the skill, so the quest still completes
    void FinishWithoutSite()
    {
        OHPopup.Show("NICE PROMPT!",
            "You know how to brief an AI: a role, a clear brief, and rules.\n\n" +
            "Make a free GitHub account at home and try SUMO at <color=#F5C04A>sumo.nypcloud.com</color> to put your page online!",
            null, 1f, 0f, "Continue", CompleteQuest);
    }

    void CompleteQuest()
    {
        if (questDone) return;
        questDone = true;
        if (QuestNavigator.Instance != null) { QuestNavigator.FinishQuest(questName); return; }   // "Did you know?" card + back to the map
        if (QuestManager.Instance != null) QuestManager.Instance.CompleteQuest(questName);
        else if (questTrigger != null) questTrigger.Complete();
    }

    // =========================================================
    // HELPERS - cards load their sprite by name from Resources/Harness/Cards/
    // =========================================================
    void SetCard(Image img, string baseName, string state)
    {
        if (img == null) return;
        var s = Resources.Load<Sprite>("Harness/Cards/" + baseName + "_" + state);
        if (s != null) img.sprite = s;
        else Debug.LogWarning("[Harness] Missing sprite: Harness/Cards/" + baseName + "_" + state);
    }

    // picked card gets 'state', every other card in the row goes back to normal
    void SetRow(Image[] cards, string baseName, int picked, string state)
    {
        if (cards == null) return;
        for (int k = 0; k < cards.Length; k++) SetCard(cards[k], baseName + "_" + k, k == picked ? state : "normal");
    }
}
