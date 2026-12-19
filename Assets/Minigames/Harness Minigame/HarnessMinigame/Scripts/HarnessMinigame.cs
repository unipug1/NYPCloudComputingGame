using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// revamped ai website builder harness minigame with pixel art ui animations and real dialogue manager
public class HarnessMinigame : MonoBehaviour
{
    public static bool OpenDirectlyToHandoff;
    static string lastPromptRich;
    static string lastPromptPlain;

    [Header("Panels (one per screen)")]
    public GameObject storyPanel;
    public GameObject builderPanel;
    public GameObject recapPanel;
    public GameObject quizPanel;
    public GameObject yourTurnPanel;
    public GameObject handoffPanel;
    public GameObject hud;

    [Header("Builder")]
    public Image[] roleCards = new Image[3];
    public Image[] briefCards = new Image[3];
    public Image[] rulesCards = new Image[3];
    public Image phoneScreen;
    public TMP_Text meiText;
    public TMP_Text checklistText;
    public GameObject generateButton;
    public GameObject builderContinueButton;
    public RectTransform builderHintButtonRect;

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
    public TMP_Text templateText;
    public TMP_Text yourTurnError;

    [Header("Handoff")]
    public TMP_Text handoffPromptText;
    public string websiteUrl = "https://your-friends-site.com";
    public TMP_Text copyLabel;

    [Header("Animated UI Targets")]
    public RectTransform storyBrowserRect;
    public RectTransform storyBadgeRect;
    public RectTransform storyFixButtonRect;
    public RectTransform phoneFrameRect;

    [Header("Quest")]
    public QuestCompleteTrigger questTrigger;

    [Header("Start")]
    public bool startHidden = false;
    [Tooltip("Must match the quest name in QuestManager")]
    public string questName = "Harness Game";

    // gameplay state
    int role = -1, brief = -1, rules = -1, topic = -1, vibe = -1, colour = -1;
    readonly List<int> must = new List<int>();
    bool questDone, generating, reachedHandoff, transitioning, dialogueActive;
    bool playedBuilderTip, playedWrongFeedbackOnce, playedYourTurnTip, playedHandoffTip;
    Sprite[] pages;
    Sprite screenEmpty, screenLoading;

    // custom pixel art card sprites created in aseprite
    Sprite sprCardNormal, sprCardSelected, sprCardCorrect, sprCardWrong;
    GameObject activePanel;
    AudioSource sfxSource;
    AudioClip sfxScan, sfxSuccess, sfxWrong;

    readonly string[] topicText =
    {
        "a page for my CCA: [type your CCA name]",
        "a page about my hobby: [type your hobby]",
        "a page for my dream business: [type your idea]",
        "a page for an event: [type the event]"
    };
    readonly string[] vibeText = { "clear and simple", "fun and playful", "bold and exciting" };
    readonly string[] colourText = { "blue", "purple", "red", "green" };
    readonly string[] mustText = { "a big button", "a photo section", "a contact section", "a schedule" };

    static readonly string[] StoryIntroLines =
    {
        "Ugh, the Traffic Storm hit our Open House website too! Look at that giant 503 error.",
        "Bez said you already helped fix the other booths, so you're my last hope \u2014 doors open in minutes!",
        "Our AI website builder can spin up a fresh booth page in seconds, if we set up its harness right."
    };

    static readonly string[] BuilderTipLines =
    {
        "Think of a harness like briefing a teammate: pick a Role, a Brief, and Rules, then hit Generate!"
    };

    static readonly string[] YourTurnTipLines =
    {
        "Now it's your turn! Pick a topic, colour theme, vibe, and up to two must-have sections on the left.",
        "Watch your custom AI prompt build itself live on the right, then hit Build It For Real when you're ready!"
    };

    static readonly string[] HandoffTipLines =
    {
        "Your custom harness prompt is ready! Try publishing a simulated preview, try SUMO, or head back to the map."
    };

    void Awake()
    {
        pages = Resources.LoadAll<Sprite>("Harness/Phone/Pages");
        Array.Sort(pages, (a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        screenEmpty = Resources.Load<Sprite>("Harness/Phone/screen_empty");
        screenLoading = Resources.Load<Sprite>("Harness/Phone/screen_loading");

        sprCardNormal = Resources.Load<Sprite>("HarnessUI/harness_card_normal");
        sprCardSelected = Resources.Load<Sprite>("HarnessUI/harness_card_selected");
        sprCardCorrect = Resources.Load<Sprite>("HarnessUI/harness_card_correct");
        sprCardWrong = Resources.Load<Sprite>("HarnessUI/harness_card_wrong");
        SetupAudio();
    }

    void SetupAudio()
    {
        sfxSource = GetComponent<AudioSource>();
        if (sfxSource == null) sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        AudioMixerRouter.RouteAsSFX(sfxSource);
        sfxScan = MakeTone("h_scan", 0.14f, 420f, 680f);
        sfxSuccess = MakeChime("h_ok");
        sfxWrong = MakeTone("h_bad", 0.18f, 220f, 150f);
    }

    void PlayHarnessSfx(AudioClip clip, float vol)
    {
        if (sfxSource != null && clip != null) sfxSource.PlayOneShot(clip, vol);
    }

    static AudioClip MakeTone(string name, float dur, float f0, float f1)
    {
        int rate = 22050;
        int n = Mathf.Max(64, Mathf.RoundToInt(rate * dur));
        float[] d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float env = Mathf.Sin(Mathf.Clamp01(t * 12f) * Mathf.PI * 0.5f) * (1f - t);
            ph += 2f * Mathf.PI * Mathf.Lerp(f0, f1, t) / rate;
            d[i] = Mathf.Sin(ph) * env * 0.35f;
        }
        var c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    static AudioClip MakeChime(string name)
    {
        int rate = 22050;
        int n = Mathf.RoundToInt(rate * 0.32f);
        float[] d = new float[n];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t * notes.Length));
            float env = (1f - t * 0.6f);
            ph += 2f * Mathf.PI * notes[idx] / rate;
            d[i] = Mathf.Sin(ph) * env * 0.32f;
        }
        var c = AudioClip.Create(name, n, 1, rate, false);
        c.SetData(d, 0);
        return c;
    }

    void Start()
    {
        // keep shared bottom left back to map button hidden throughout harness minigame
        SetBackToMapVisible(false);
        if (startHidden) ShowOnlyImmediate(null);
        else Open();
    }

    void Update()
    {
        // keep shared back to map button hidden inside this minigame
        var btm = FindFirstObjectByType<BackToMapButton>(FindObjectsInactive.Include);
        if (btm != null && btm.button != null && btm.button.activeSelf)
            btm.button.SetActive(false);

        // subtle centered pulse on the 503 crash badge and lets fix it button on story screen
        if (storyPanel != null && storyPanel.activeInHierarchy && !transitioning)
        {
            if (storyBadgeRect != null)
            {
                float s = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 4.5f);
                storyBadgeRect.localScale = new Vector3(s, s, 1f);
            }
            if (storyFixButtonRect != null && !dialogueActive)
            {
                float b = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4.0f);
                storyFixButtonRect.localScale = new Vector3(b, b, 1f);
            }
        }
    }

    void SetBackToMapVisible(bool visible)
    {
        var btm = FindFirstObjectByType<BackToMapButton>(FindObjectsInactive.Include);
        if (btm != null && btm.button != null) btm.button.SetActive(visible);
    }

    // plays pixel dialogue using the shared persona style dialogue manager
    void PlayPixelDialogue(string[] lines, Action onDone = null, string skipSummary = null)
    {
        var dm = DialogueManager.Instance;
        if (dm == null) dm = FindFirstObjectByType<DialogueManager>(FindObjectsInactive.Include);

        if (dm != null && !dm.IsDialogueRunning && lines != null && lines.Length > 0)
        {
            dialogueActive = true;
            SetBackToMapVisible(false);
            var list = new List<DialogueLine>();
            for (int i = 0; i < lines.Length; i++)
            {
                list.Add(new DialogueLine
                {
                    speakerName = "Pixel",
                    sentence = lines[i],
                    expression = "neutral",
                    displayMode = DialogueDisplayMode.Character
                });
            }
            dm.StartDialogue(list, () =>
            {
                dialogueActive = false;
                SetBackToMapVisible(false);
                onDone?.Invoke();
            }, skipSummary);
        }
        else
        {
            dialogueActive = false;
            SetBackToMapVisible(false);
            onDone?.Invoke();
        }
    }

    // called by the dedicated bottom right hint button on the builder screen
    public void OnBuilderHintClicked()
    {
        if (dialogueActive || transitioning || generating) return;
        if (builderHintButtonRect != null) StartCoroutine(PopScaleRoutine(builderHintButtonRect, 0.16f));

        RectTransform target = null;
        string msg;
        if (role != 0)
        {
            target = Rt(roleCards, 0);
            msg = "Check the ROLE row \u2014 pick the web designer who writes short, friendly text for Open House visitors.";
        }
        else if (brief != 0)
        {
            target = Rt(briefCards, 0);
            msg = "Check the BRIEF row \u2014 give the AI our real booth details: Level 3, 10am-4pm, and a Find Us button.";
        }
        else if (rules != 0)
        {
            target = Rt(rulesCards, 0);
            msg = "Check the RULES row \u2014 visitors browse on phones, so keep it phone-friendly with NYP blue and one clear button.";
        }
        else
        {
            target = generateButton ? generateButton.GetComponent<RectTransform>() : null;
            msg = "All three rows look solid \u2014 hit GENERATE PREVIEW!";
        }

        if (target != null) StartCoroutine(PopScaleRoutine(target, 0.24f));
        PlayPixelDialogue(new[] { msg }, null, "Pixel gives you a quick hint for the harness builder.");
    }

    static RectTransform Rt(Image[] cards, int i) => cards != null && i < cards.Length && cards[i] ? cards[i].rectTransform : null;

    // navigation and animated screen transitions
    public void Open()
    {
        role = brief = rules = topic = vibe = colour = -1;
        must.Clear();
        reachedHandoff = false;
        playedBuilderTip = false;
        playedWrongFeedbackOnce = false;
        playedYourTurnTip = false;
        playedHandoffTip = false;

        // if player already beat harness and talked to pixel again jump straight to the publish handoff screen
        bool alreadyDone = QuestManager.Instance != null && QuestManager.Instance.IsCompleted(questName);
        if (OpenDirectlyToHandoff || alreadyDone)
        {
            OpenDirectlyToHandoff = false;
            questDone = true;
            reachedHandoff = true;
            if (handoffPromptText != null)
            {
                handoffPromptText.text = !string.IsNullOrEmpty(lastPromptRich)
                    ? lastPromptRich
                    : "<color=#F5C04A>Role:</color> You're a web designer. Write short, clear and simple text.\n"
                    + "<color=#F5C04A>Brief:</color> Make a page for NYP Cloud Club Open House. Include a big button and a schedule.\n"
                    + "<color=#F5C04A>Rules:</color> Phone-friendly, blue colour theme, clear and simple style.";
            }
            ShowOnlyImmediate(handoffPanel);
            return;
        }

        if (storyPanel != null)
        {
            ShowOnlyImmediate(storyPanel);
            StartCoroutine(StoryEntranceRoutine());
        }
        else
        {
            GoToBuilder();
        }
    }

    // wait for scene wipe then gently move 503 browser up with subtle bounce and open pixel dialogue
    IEnumerator StoryEntranceRoutine()
    {
        transitioning = true;
        SetBackToMapVisible(false);

        RectTransform target = storyBrowserRect != null ? storyBrowserRect : storyPanel.GetComponent<RectTransform>();
        Vector2 restPos = target != null ? target.anchoredPosition : Vector2.zero;
        if (target != null) target.anchoredPosition = restPos + new Vector2(0f, -1040f);
        if (storyFixButtonRect != null) storyFixButtonRect.gameObject.SetActive(false);

        float waitWipe = 0f;
        while (ScreenFader.IsTransitioning && waitWipe < 5f)
        {
            waitWipe += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.20f);

        if (target != null)
        {
            float dur = 0.78f;
            float t = 0f;
            const float overshoot = 0.45f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / dur) - 1f;
                float k = 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
                target.anchoredPosition = Vector2.LerpUnclamped(restPos + new Vector2(0f, -1040f), restPos, k);
                yield return null;
            }
            target.anchoredPosition = restPos;
        }

        yield return new WaitForSecondsRealtime(0.30f);
        transitioning = false;

        PlayPixelDialogue(StoryIntroLines, () =>
        {
            if (storyFixButtonRect != null)
            {
                storyFixButtonRect.gameObject.SetActive(true);
                StartCoroutine(PopScaleRoutine(storyFixButtonRect, 0.25f));
            }
        }, "Pixel explains that the Traffic Storm crashed the booth website with a 503 error and asks you to set up the AI website harness.");
    }

    public void Close()
    {
        if (dialogueActive || transitioning) return;
        bool finished = reachedHandoff || (handoffPanel != null && handoffPanel.activeInHierarchy);
        ShowOnlyImmediate(null);
        if (finished && !questDone)
        {
            CompleteQuest();
            return;
        }
        if (QuestNavigator.Instance != null) QuestNavigator.ExitToMap();
    }

    public void GoToBuilder()
    {
        if (dialogueActive || transitioning) return;
        ResetRowVisuals(roleCards, -1, "normal");
        ResetRowVisuals(briefCards, -1, "normal");
        ResetRowVisuals(rulesCards, -1, "normal");
        role = brief = rules = -1;
        generating = false;
        if (phoneScreen) phoneScreen.sprite = screenEmpty;
        if (checklistText) checklistText.text = "";
        if (generateButton) generateButton.SetActive(true);
        if (builderContinueButton) builderContinueButton.SetActive(false);
        if (builderHintButtonRect != null) builderHintButtonRect.gameObject.SetActive(true);

        TransitionToPanel(builderPanel, () =>
        {
            if (!playedBuilderTip)
            {
                playedBuilderTip = true;
                PlayPixelDialogue(BuilderTipLines, null, "Pixel tells you to pick one Role, one Brief, and one Rules card, then press Generate.");
            }
        });
    }

    public void GoToRecap()
    {
        if (dialogueActive || transitioning) return;
        TransitionToPanel(recapPanel);
    }

    public void GoToQuiz()
    {
        // quiz screen removed so flow jumps straight into your turn
        GoToYourTurn();
    }

    public void GoToYourTurn()
    {
        if (dialogueActive || transitioning) return;
        ResetRowVisuals(topicCards, -1, "normal");
        ResetRowVisuals(vibeCards, -1, "normal");
        ResetRowVisuals(mustCards, -1, "normal");
        foreach (var r in swatchRings) if (r) r.SetActive(false);
        if (yourTurnError) yourTurnError.text = "";
        UpdateTemplate();
        TransitionToPanel(yourTurnPanel, () =>
        {
            if (!playedYourTurnTip)
            {
                playedYourTurnTip = true;
                PlayPixelDialogue(YourTurnTipLines, null, "Pixel explains how to build your own custom website harness prompt.");
            }
        });
    }

    void ShowOnlyImmediate(GameObject panel)
    {
        foreach (var p in new[] { storyPanel, builderPanel, recapPanel, quizPanel, yourTurnPanel, handoffPanel })
        {
            if (p == null) continue;
            p.SetActive(p == panel);
            var rt = p.GetComponent<RectTransform>();
            if (rt != null) rt.anchoredPosition = Vector2.zero;
        }
        activePanel = panel;
        if (hud != null) hud.SetActive(panel != null);
    }

    void TransitionToPanel(GameObject nextPanel, Action onArrived = null)
    {
        if (activePanel == null || activePanel == nextPanel)
        {
            ShowOnlyImmediate(nextPanel);
            onArrived?.Invoke();
            return;
        }
        StartCoroutine(SlidePanelsRoutine(activePanel, nextPanel, onArrived));
    }

    // slides current screen left and brings next screen in from right smoothly
    IEnumerator SlidePanelsRoutine(GameObject fromPanel, GameObject toPanel, Action onArrived)
    {
        transitioning = true;
        var fromRt = fromPanel != null ? fromPanel.GetComponent<RectTransform>() : null;
        var toRt = toPanel != null ? toPanel.GetComponent<RectTransform>() : null;

        float outDur = 0.26f;
        float t = 0f;
        while (t < outDur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Pow(Mathf.Clamp01(t / outDur), 2f);
            if (fromRt != null) fromRt.anchoredPosition = new Vector2(Mathf.Lerp(0f, -2050f, k), 0f);
            yield return null;
        }
        if (fromPanel != null) fromPanel.SetActive(false);
        if (fromRt != null) fromRt.anchoredPosition = Vector2.zero;

        if (toPanel != null) toPanel.SetActive(true);
        if (toRt != null) toRt.anchoredPosition = new Vector2(2050f, 0f);
        activePanel = toPanel;

        float inDur = 0.34f;
        t = 0f;
        while (t < inDur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / inDur), 3f);
            if (toRt != null) toRt.anchoredPosition = new Vector2(Mathf.Lerp(2050f, 0f, k), 0f);
            yield return null;
        }
        if (toRt != null) toRt.anchoredPosition = Vector2.zero;

        transitioning = false;
        onArrived?.Invoke();
    }

    // builder interactions
    public void SelectRole(int i)
    {
        if (dialogueActive || transitioning || generating) return;
        role = i;
        ResetRowVisuals(roleCards, i, "selected");
        if (i >= 0 && i < roleCards.Length && roleCards[i] != null) StartCoroutine(PopScaleRoutine(roleCards[i].rectTransform, 0.16f));
    }

    public void SelectBrief(int i)
    {
        if (dialogueActive || transitioning || generating) return;
        brief = i;
        ResetRowVisuals(briefCards, i, "selected");
        if (i >= 0 && i < briefCards.Length && briefCards[i] != null) StartCoroutine(PopScaleRoutine(briefCards[i].rectTransform, 0.16f));
    }

    public void SelectRules(int i)
    {
        if (dialogueActive || transitioning || generating) return;
        rules = i;
        ResetRowVisuals(rulesCards, i, "selected");
        if (i >= 0 && i < rulesCards.Length && rulesCards[i] != null) StartCoroutine(PopScaleRoutine(rulesCards[i].rectTransform, 0.16f));
    }

    public void Generate()
    {
        if (generating || dialogueActive || transitioning) return;
        if (role < 0 || brief < 0 || rules < 0)
        {
            PlayPixelDialogue(new[] { "Hold up \u2014 pick one card in every row first!" }, null, "Pixel reminds you to select one card in each row before generating.");
            return;
        }
        generating = true;
        StartCoroutine(GenerateRoutine());
    }

    IEnumerator GenerateRoutine()
    {
        PlayHarnessSfx(sfxScan, 0.38f);
        if (phoneScreen) phoneScreen.sprite = screenLoading;
        if (checklistText) checklistText.text = "<color=#F5C04A>Generating preview...</color>";

        float dur = 0.80f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            if (phoneFrameRect != null)
            {
                float s = 1f + 0.02f * Mathf.Sin(t * 14f);
                phoneFrameRect.localScale = new Vector3(s, s, 1f);
            }
            yield return null;
        }
        if (phoneFrameRect != null) phoneFrameRect.localScale = Vector3.one;

        int page = role * 9 + brief * 3 + rules;
        if (phoneScreen && pages != null && page < pages.Length) phoneScreen.sprite = pages[page];
        if (phoneFrameRect != null) StartCoroutine(PopScaleRoutine(phoneFrameRect, 0.20f));
        generating = false;

        bool roleOk = role == 0, briefOk = brief == 0, rulesOk = rules == 0;
        ResetRowVisuals(roleCards, role, roleOk ? "correct" : "wrong");
        ResetRowVisuals(briefCards, brief, briefOk ? "correct" : "wrong");
        ResetRowVisuals(rulesCards, rules, rulesOk ? "correct" : "wrong");

        if (checklistText)
        {
            checklistText.text =
                Mark(briefOk) + " Booth info   " +
                Mark(roleOk) + " Friendly   " +
                Mark(rulesOk) + " Mobile";
        }

        if (roleOk && briefOk && rulesOk)
        {
            PlayHarnessSfx(sfxSuccess, 0.42f);
            if (generateButton) generateButton.SetActive(false);
            if (builderHintButtonRect != null) builderHintButtonRect.gameObject.SetActive(false);
            if (builderContinueButton)
            {
                builderContinueButton.SetActive(true);
                StartCoroutine(PopScaleRoutine(builderContinueButton.GetComponent<RectTransform>(), 0.24f));
            }
            PlayPixelDialogue(
                new[] { "Boom! Clean, phone-friendly, and visitors can actually find our booth now. Hit Continue!" },
                null,
                "Pixel confirms your booth page looks great and tells you to press Continue.");
        }
        else
        {
            PlayHarnessSfx(sfxWrong, 0.36f);
            if (!playedWrongFeedbackOnce)
            {
                // show wrong row dialogue only once so repeated retries stay snappy
                playedWrongFeedbackOnce = true;
                var bad = new List<string>();
                if (!roleOk) bad.Add("ROLE");
                if (!briefOk) bad.Add("BRIEF");
                if (!rulesOk) bad.Add("RULES");
                string badJoin = string.Join(" and ", bad);
                PlayPixelDialogue(
                    new[] { "Hmm, not quite! Check the " + badJoin + " row, then hit Generate again." },
                    null,
                    "Pixel points out which rows need adjusting before generating again.");
            }
        }
    }

    string Mark(bool ok) => ok ? "<color=#3DDC97><b>OK</b></color>" : "<color=#E8505B><b>X</b></color>";

    public void Answer(int i) { GoToYourTurn(); }

    // your turn interactions
    public void SelectTopic(int i)
    {
        if (dialogueActive || transitioning) return;
        topic = i;
        ResetRowVisuals(topicCards, i, "selected");
        if (i >= 0 && i < topicCards.Length && topicCards[i] != null) StartCoroutine(PopScaleRoutine(topicCards[i].rectTransform, 0.15f));
        UpdateTemplate();
    }

    public void SelectVibe(int i)
    {
        if (dialogueActive || transitioning) return;
        vibe = i;
        ResetRowVisuals(vibeCards, i, "selected");
        if (i >= 0 && i < vibeCards.Length && vibeCards[i] != null) StartCoroutine(PopScaleRoutine(vibeCards[i].rectTransform, 0.15f));
        UpdateTemplate();
    }

    public void SelectColour(int i)
    {
        if (dialogueActive || transitioning) return;
        colour = i;
        for (int k = 0; k < swatchRings.Length; k++)
        {
            if (swatchRings[k])
            {
                swatchRings[k].SetActive(k == i);
                if (k == i) StartCoroutine(PopScaleRoutine(swatchRings[k].GetComponent<RectTransform>(), 0.18f));
            }
        }
        UpdateTemplate();
    }

    public void ToggleMust(int i)
    {
        if (dialogueActive || transitioning) return;
        if (must.Contains(i)) must.Remove(i);
        else
        {
            if (must.Count >= 2) must.RemoveAt(0);
            must.Add(i);
        }
        for (int k = 0; k < mustCards.Length; k++)
            ApplyCardStyle(mustCards[k], must.Contains(k) ? "selected" : "normal");
        if (i >= 0 && i < mustCards.Length && mustCards[i] != null) StartCoroutine(PopScaleRoutine(mustCards[i].rectTransform, 0.15f));
        UpdateTemplate();
    }

    bool TemplateDone => topic >= 0 && vibe >= 0 && colour >= 0 && must.Count > 0;

    string BuildPrompt(bool rich)
    {
        if (topic < 0 && vibe < 0 && colour < 0 && must.Count == 0 && !string.IsNullOrEmpty(lastPromptPlain))
            return rich ? lastPromptRich : lastPromptPlain;

        string v = vibe >= 0 ? vibeText[vibe] : "[pick a vibe]";
        string t = topic >= 0 ? topicText[topic] : "[pick what it's about]";
        string c = colour >= 0 ? colourText[colour] : "[pick a colour]";
        string m = must.Count > 0 ? string.Join(" and ", must.ConvertAll(x => mustText[x])) : "[pick up to 2]";
        if (rich) t = t.Replace("[", "<color=#7AD0FF>[").Replace("]", "]</color>");
        string R = rich ? "<color=#F5C04A>Role:</color>" : "Role:";
        string B = rich ? "<color=#F5C04A>Brief:</color>" : "Brief:";
        string U = rich ? "<color=#F5C04A>Rules:</color>" : "Rules:";
        return $"{R} You're a web designer. Write short, {v} text.\n{B} Make {t}. Include {m}.\n{U} Phone-friendly, {c} colour theme, {v} style.";
    }

    void UpdateTemplate()
    {
        if (templateText) templateText.text = BuildPrompt(true);
        if (yourTurnError) yourTurnError.text = "";
    }

    public void BuildItForReal()
    {
        if (dialogueActive || transitioning) return;
        if (!TemplateDone)
        {
            if (yourTurnError) yourTurnError.text = "Pick an option in every section first!";
            return;
        }
        reachedHandoff = true;
        lastPromptRich = BuildPrompt(true);
        lastPromptPlain = BuildPrompt(false);
        if (handoffPromptText) handoffPromptText.text = lastPromptRich;
        TransitionToPanel(handoffPanel, () =>
        {
            if (!playedHandoffTip)
            {
                playedHandoffTip = true;
                PlayPixelDialogue(HandoffTipLines, null, "Pixel says your custom harness prompt is ready to publish or return to the map.");
            }
        });
    }

    public void CopyPrompt()
    {
        WebClipboard.Copy(BuildPrompt(false));
        if (copyLabel != null)
        {
            StopCoroutine(nameof(CopiedFlash));
            StartCoroutine(nameof(CopiedFlash));
        }
    }

    IEnumerator CopiedFlash()
    {
        copyLabel.text = "COPIED!";
        yield return new WaitForSecondsRealtime(1.5f);
        copyLabel.text = "COPY";
    }

    public void OpenWebsite()
    {
        if (dialogueActive || transitioning) return;
        OHPopup.Ask("HOW DO YOU WANT TO PUBLISH?",
            "<b>Simulated</b> - stay in the game. See the AI build your page and watch it go live, no account needed.\n\n" +
            "<b>Real</b> - use SUMO, the real AI website builder, and put your page on the internet with a free GitHub account (opens a new tab).",
            "Simulated", "Real (GitHub)", OpenSimulator, () => GitHubGuide.Show(OpenSumo));
    }

    void OpenSimulator()
    {
        HarnessSimulator.Show(new HarnessSimulator.Choices
        {
            topic = Mathf.Max(0, topic),
            colour = Mathf.Max(0, colour),
            vibe = Mathf.Max(0, vibe),
            must = must.Count > 0 ? new List<int>(must) : new List<int> { 0 },
            prompt = BuildPrompt(false)
        }, CompleteQuest);
    }

    void OpenSumo()
    {
        string prompt = UnityEngine.Networking.UnityWebRequest.EscapeURL(BuildPrompt(false));
        string url = (string.IsNullOrEmpty(SumoSettings.Url) ? websiteUrl : SumoSettings.Url) + "?prompt=" + prompt;
        WebClipboard.Copy(BuildPrompt(false));
        SumoEmbed.Open(url, "SUMO  -  build your website with AI", _ => CompleteQuest(), CompleteQuest);
    }

    void CompleteQuest()
    {
        if (questDone)
        {
            if (QuestNavigator.Instance != null) QuestNavigator.ExitToMap();
            return;
        }
        questDone = true;
        if (QuestNavigator.Instance != null) { QuestNavigator.FinishQuest(questName); return; }
        if (QuestManager.Instance != null) QuestManager.Instance.CompleteQuest(questName);
        else if (questTrigger != null) questTrigger.Complete();
    }

    // card styling helpers using our custom aseprite 9 slice sprites
    void ApplyCardStyle(Image img, string state)
    {
        if (img == null) return;
        Sprite sp = sprCardNormal;
        if (state == "selected" && sprCardSelected != null) sp = sprCardSelected;
        else if (state == "correct" && sprCardCorrect != null) sp = sprCardCorrect;
        else if (state == "wrong" && sprCardWrong != null) sp = sprCardWrong;
        if (sp != null)
        {
            img.sprite = sp;
            img.type = Image.Type.Sliced;
            img.color = Color.white;
        }
    }

    void ResetRowVisuals(Image[] cards, int picked, string state)
    {
        if (cards == null) return;
        for (int k = 0; k < cards.Length; k++)
            ApplyCardStyle(cards[k], k == picked ? state : "normal");
    }

    IEnumerator PopScaleRoutine(RectTransform rt, float dur)
    {
        if (rt == null) yield break;
        float t = 0f;
        while (t < dur && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.10f;
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }
}
