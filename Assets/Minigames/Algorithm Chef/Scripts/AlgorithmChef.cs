using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ALGORITHM CHEF - Course & Elective Matcher (replaces the Wire Game).
// The Traffic Storm scrambled the Open House course-matching algorithm, so the player becomes the algorithm:
// a student profile sits on the left, module / career cards ride down the conveyor, and the player presses
// RECOMMEND for cards that fit the student's diploma and REJECT for everything else (other diplomas + non-IT decoys).
// 6 matches fixes it, then a quick check question, then QuestNavigator.FinishQuest.
// Everything is built in code (like the Wire Game) with Wei Li's pixel UI sprites from Resources/PixelSkin
// and this game's own pixel icons in Resources/AlgorithmChef.
// Card data comes from "Algorithm Chef: Course & Elective Matcher - Game Data" + the 42-card expansion pack.
public class AlgorithmChef : MonoBehaviour
{
    [Tooltip("Quest id in QuestManager (kept as \"Wire Game\" so saves, map and story keep working; players see \"Algorithm Chef\")")]
    public string questName = "Wire Game";
    public int goal = 6;
    public float timeLimit = 90f;
    public int lives = 3;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip clickClip, correctClip, wrongClip, completeClip;
    [Range(0, 1)] public float correctVolume = 0.35f, wrongVolume = 0.35f, completeVolume = 0.5f;

    // ------------------------------------------------------------------ data
    class Course
    {
        public string full, shortTitle, track, cardWord, portrait;
        public string[] likes, tags;
    }

    class Card
    {
        public string head, name, tag, icon;
        public int course;            // index into Courses, -1 = not an IT course at all
        public bool career;
    }

    static readonly Course[] Courses =
    {
        new Course { full = "DIPLOMA IN CYBERSECURITY & DIGITAL FORENSICS (C54)", shortTitle = "Diploma in Cybersecurity", track = "CYBERSECURITY",
            cardWord = "CYBERSEC", portrait = "DialoguePortraits/ray_0",
            likes = new[] { "ETHICAL HACKING", "NETWORK SECURITY", "DIGITAL FORENSICS" }, tags = new[] { "SECURITY", "CYBERSEC", "FORENSICS" } },
        new Course { full = "DIPLOMA IN APPLIED AI & ANALYTICS (C43)", shortTitle = "Diploma in Applied AI", track = "AI & DATA",
            cardWord = "AI", portrait = "DialoguePortraits/wire_game_girl_0",
            likes = new[] { "ARTIFICIAL INTELLIGENCE", "DATA ANALYTICS", "MACHINE LEARNING" }, tags = new[] { "AI", "DATA" } },
        new Course { full = "DIPLOMA IN COMPUTING (C85)", shortTitle = "Diploma in Computing", track = "CLOUD & APPS",
            cardWord = "COMPUTING", portrait = "DialoguePortraits/ray_0",
            likes = new[] { "CLOUD COMPUTING", "FULL STACK DEV", "UX & AGILE DESIGN" }, tags = new[] { "CLOUD", "APPS" } },
        new Course { full = "DIPLOMA IN BUSINESS & FINANCIAL TECHNOLOGY (C35)", shortTitle = "Diploma in FinTech", track = "FINTECH",
            cardWord = "FINTECH", portrait = "DialoguePortraits/wire_game_girl_0",
            likes = new[] { "BLOCKCHAIN", "DIGITAL BANKING", "FINANCIAL ANALYTICS" }, tags = new[] { "FINTECH", "BANKING", "BUSINESS" } },
    };

    static List<Card> deckData;
    static List<Card> AllCards()
    {
        if (deckData != null) return deckData;
        var d = new List<Card>();
        void M(int course, string name, string tag, string icon) =>
            d.Add(new Card { course = course, name = name, tag = tag + " TRACK", icon = icon, head = Courses[course].cardWord + " MODULE:" });
        void J(int course, string name, string tag, string icon) =>
            d.Add(new Card { course = course, name = name, tag = tag + " CAREER", icon = icon, head = "CAREER PATH:", career = true });
        void X(string name, string icon, bool career) =>
            d.Add(new Card { course = -1, name = name, tag = career ? "NON-IT CAREER" : "NOT AN IT MODULE", icon = icon, head = career ? "CAREER PATH:" : "MODULE:", career = career });

        // Cybersecurity & Digital Forensics (C54)
        M(0, "Ethical Hacking", "CYBERSEC", "shield");
        M(0, "Network Security & Firewalls", "SECURITY", "lock");
        M(0, "Cryptography & Encryption", "CYBERSEC", "lock");
        M(0, "Cloud Security Operations", "SECURITY", "shield");
        M(0, "Secure Software Development", "CYBERSEC", "code");
        M(0, "Digital Evidence Recovery", "FORENSICS", "search");
        M(0, "Malware Analysis", "CYBERSEC", "search");
        J(0, "Forensics Investigator", "FORENSICS", "search");
        J(0, "Security Engineer", "SECURITY", "shield");
        J(0, "Penetration Tester", "CYBERSEC", "lock");
        J(0, "Incident Response Specialist", "FORENSICS", "search");

        // Applied AI & Analytics (C43)
        M(1, "Machine Learning", "AI", "chip");
        M(1, "Generative AI & Prompting", "AI", "chip");
        M(1, "Deep Learning & Neural Nets", "AI", "chip");
        M(1, "Computer Vision", "AI", "search");
        M(1, "Data Visualisation & Dashboards", "DATA", "chart");
        M(1, "Big Data Analytics", "DATA", "chart");
        M(1, "Python for Data Science", "DATA", "code");
        J(1, "Data Scientist", "DATA", "chart");
        J(1, "Data Analyst", "DATA", "chart");
        J(1, "AI Solutions Architect", "AI", "chip");
        J(1, "Business Intelligence Analyst", "DATA", "chart");

        // Computing (C85)
        M(2, "Cloud Architecture", "CLOUD", "cloud");
        M(2, "Cloud Infrastructure & Networks", "CLOUD", "cloud");
        M(2, "Database Management Systems", "CLOUD", "cloud");
        M(2, "Agile Software Development", "APPS", "code");
        M(2, "Web Application Development", "APPS", "code");
        M(2, "Internet of Things (IoT)", "APPS", "phone");
        J(2, "Full Stack Developer", "APPS", "code");
        J(2, "Cloud Developer", "CLOUD", "cloud");
        J(2, "UI/UX Designer", "APPS", "phone");
        J(2, "Mobile App Developer", "APPS", "phone");

        // Business & Financial Technology (C35)
        M(3, "Blockchain Technology", "FINTECH", "chain");
        M(3, "Smart Contracts & Web3", "FINTECH", "chain");
        M(3, "Digital Payments & E-Wallets", "BANKING", "coin");
        M(3, "Financial Analytics", "BANKING", "chart");
        M(3, "Digital Banking Systems", "BANKING", "bank");
        M(3, "Tech Innovation for Business", "BUSINESS", "case");
        J(3, "FinTech Specialist", "FINTECH", "coin");
        J(3, "FinTech Application Developer", "FINTECH", "phone");
        J(3, "Digital Product Manager", "BUSINESS", "case");
        J(3, "IT Business Consultant", "BUSINESS", "case");

        // decoys: not IT at all
        X("Barista Latte Art", "cup", false);
        X("Bubble Tea Mixology", "cup", false);
        X("Pastry Baking Basics", "cup", false);
        X("Intro to Dental Care", "what", false);
        X("Origami Folding 101", "what", false);
        X("Scuba Diving Basics", "wave", false);
        X("Horseback Riding", "what", false);
        X("Pottery & Ceramics", "what", false);
        X("Ballroom Dancing", "star", false);
        X("Astronaut", "star", true);
        X("Florist", "flower", true);
        X("Lifeguard", "wave", true);
        X("Magician", "star", true);
        X("Zookeeper", "what", true);
        deckData = d;
        return d;
    }

    static readonly OHContent.Question[] Questions =
    {
        new OHContent.Question("What does a recommendation algorithm do?",
            new[] { "Deletes apps you don't use", "Compares what you like with each item and suggests the best matches", "Makes your phone battery last longer" }, 1,
            "Think about what you just did with each card.",
            "It matches your profile against every item's tags - just like you matched modules to the student."),
        new OHContent.Question("Where do apps like YouTube and Spotify run their recommendation algorithms?",
            new[] { "On cloud servers in data centres", "Inside your earphones", "On a paper list at the office" }, 0,
            "Millions of people get suggestions at the same time - that needs a LOT of computers.",
            "Cloud servers crunch millions of profiles at once, so everyone gets suggestions in a split second."),
        new OHContent.Question("Why did you REJECT cards like Bubble Tea Mixology?",
            new[] { "Bubble tea is bad for you", "The card was too long", "It didn't match the student's interests, so it was filtered out" }, 2,
            "What were you matching each card against?",
            "Algorithms filter out items that don't fit your profile, so you only see useful suggestions."),
        new OHContent.Question("What information does a recommendation algorithm need first?",
            new[] { "A profile of what the person likes", "The colour of their phone", "Their favourite food only" }, 0,
            "Look at the left panel of the game.",
            "No profile, no match - the algorithm compares items against what the person likes."),
        new OHContent.Question("A student loves cloud computing. Which suggestion fits best?",
            new[] { "Horseback Riding", "Cloud Infrastructure & Networks", "Pottery & Ceramics" }, 1,
            "Which one is tagged CLOUD?",
            "Cloud Infrastructure & Networks matches the CLOUD track - a perfect recommendation."),
    };
    static int lastQuestion = -1;

    // ------------------------------------------------------------------ look
    static readonly Color Navy = Hex("#141B2E"), Ink = Hex("#0B0F1C"), Cream = Hex("#FBF6E9"), Amber = Hex("#F5C04A"),
        Emerald = Hex("#3DDC97"), DeepBlue = Hex("#232A4D"), Slate = Hex("#2C3560"), Muted = Hex("#AEB8DA"), Red = Hex("#E8505B"),
        CardInk = Hex("#1B2440"), CardMuted = Hex("#5A6488");
    static readonly Vector2 C = new Vector2(0.5f, 0.5f);
    const float CardW = 580, CardH = 190, SlotNext = 255, SlotNow = 0, SlotPrev = -265, SlotOut = -560, SlotIn = 560;

    Sprite modal, modalWin, modalDanger, btnAmber, btnRed, btnGreen, btnSlate, cardSprite, glowSprite, tagSprite, heartOn, heartOff, clockIcon, checkIcon;
    TMP_FontAsset headFont, bodyFont;
    readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();

    // ------------------------------------------------------------------ state
    Canvas canvas;
    RectTransform canvasRT, root, belt, stackGrid, rejectBtn, recommendBtn, footer, explainCard;
    RawImage beltStripes;
    TextMeshProUGUI timeText, matchedText, scoreText, collectedText, explainText, explainTitle;
    readonly List<Image> hearts = new List<Image>();
    readonly List<Image> stackSlots = new List<Image>();
    readonly List<TextMeshProUGUI> tagLabels = new List<TextMeshProUGUI>();
    Image portrait;
    TextMeshProUGUI courseText, trackText;
    readonly List<TextMeshProUGUI> likeTexts = new List<TextMeshProUGUI>();
    GameObject overlay;
    MinigameHint hint;

    class View { public RectTransform rt; public CanvasGroup cg; public Image glow; public RectTransform tagChip; public Card card; }
    View prev, now, next;
    readonly List<string> recent = new List<string>();

    int courseIdx;
    int matched, score, livesLeft, wrongStreak, cardsSeen, sinceMatch;
    float timeLeft, beltScroll;
    bool playing, busy, quizOpen;

    Course Me => Courses[courseIdx];

    // ================================================================ start
    void Start()
    {
        LoadArt();
        BuildUI();
        hint = MinigameHint.Create(canvasRT, new Vector2(1, 1), new Vector2(-150, -150),
            () => playing && !busy && !quizOpen && now != null, ShowHint, 14f)
            .Dock(explainCard, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -14), new Vector2(176, 52));
        NewRound(Random.Range(0, Courses.Length));
        Overlay("HOW TO PLAY",
            "The Traffic Storm scrambled our <color=#F5C04A>course-matching algorithm</color> - it's telling cyber students to take Bubble Tea Mixology!\n\n" +
            "<color=#F5C04A>You are the algorithm now.</color> Read the student's profile on the left, then for every card on the conveyor:\n" +
            "<color=#3DDC97>RECOMMEND</color> it if it fits their diploma,   <color=#E8505B>REJECT</color> it if it doesn't.\n\n" +
            "Get <color=#F5C04A>" + goal + " matches</color> before the timer runs out. 3 wrong picks and the network crashes!" +
            (IsMobile() ? "" : "\n<size=80%>Keyboard: <color=#F5C04A>LEFT</color> = Reject,  <color=#F5C04A>RIGHT</color> = Recommend</size>"),
            "Start", modal, () => { playing = true; if (hint != null) hint.Progress(); });
    }

    void NewRound(int course)
    {
        courseIdx = course;
        matched = 0; score = 0; livesLeft = lives; wrongStreak = 0; cardsSeen = 0; sinceMatch = 0;
        timeLeft = timeLimit;
        recent.Clear();
        foreach (var v in new[] { prev, now, next }) if (v != null && v.rt != null) Destroy(v.rt.gameObject);
        prev = now = next = null;
        for (int i = 0; i < stackSlots.Count; i++) { stackSlots[i].sprite = null; stackSlots[i].color = new Color(1, 1, 1, 0); }

        var c = Me;
        courseText.text = c.full;
        trackText.text = "INTEREST TRACK: <color=#F5C04A>" + c.track + "</color>";
        for (int i = 0; i < likeTexts.Count; i++) likeTexts[i].text = i < c.likes.Length ? c.likes[i] : "";
        for (int i = 0; i < tagLabels.Count; i++)
        {
            tagLabels[i].transform.parent.gameObject.SetActive(i < c.tags.Length);
            if (i < c.tags.Length) tagLabels[i].text = c.tags[i];
        }
        var p = Resources.Load<Sprite>(c.portrait);
        portrait.sprite = p; portrait.color = p != null ? Color.white : new Color(1, 1, 1, 0);

        now = Spawn(SlotNow); SetActive(now, true);
        next = Spawn(SlotNext);
        Explain("THE STUDENT", "Match modules & careers to the <color=#F5C04A>" + c.shortTitle + "</color> student. Look for cards tagged " + TagList() + ".");
        RefreshStats();
    }

    string TagList()
    {
        var parts = new List<string>();
        foreach (var t in Me.tags) parts.Add("<color=#F5C04A>" + t + "</color>");
        return string.Join(", ", parts);
    }

    // next card off the conveyor: about half match the student, the rest are other diplomas or non-IT decoys
    Card Draw()
    {
        var all = AllCards();
        cardsSeen++;
        int want;                                   // 0 match, 1 other diploma, 2 decoy
        if (cardsSeen == 1) want = 0;               // gentle start: first card matches, second is an obvious decoy
        else if (cardsSeen == 2) want = 2;
        else if (sinceMatch >= 2) want = 0;        // never more than 2 non-matches in a row
        else { float r = Random.value; want = r < 0.5f ? 0 : r < 0.75f ? 1 : 2; }
        sinceMatch = want == 0 ? 0 : sinceMatch + 1;
        var pool = all.FindAll(k => (want == 0 ? k.course == courseIdx : want == 1 ? (k.course >= 0 && k.course != courseIdx) : k.course < 0) && !recent.Contains(k.name));
        if (pool.Count == 0) pool = all.FindAll(k => !recent.Contains(k.name));
        var card = pool[Random.Range(0, pool.Count)];
        recent.Add(card.name);
        if (recent.Count > 14) recent.RemoveAt(0);
        return card;
    }

    // ================================================================ loop
    void Update()
    {
        // conveyor stripes drift while cards move
        if (beltStripes != null)
        {
            var uv = beltStripes.uvRect; uv.y = beltScroll; beltStripes.uvRect = uv;
        }
        if (!playing || quizOpen) return;

        timeLeft -= Time.deltaTime;
        if (timeLeft <= 0f) { timeLeft = 0f; RefreshStats(); Fail("TIME'S UP!", "The conveyor kept running and the algorithm got " + matched + " of " + goal + " matches."); return; }
        RefreshStats();

        if (busy || overlay != null) return;
        if (KeyLeft()) Decide(false);
        else if (KeyRight()) Decide(true);
    }

    void RefreshStats()
    {
        int s = Mathf.CeilToInt(timeLeft);
        timeText.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        timeText.color = timeLeft <= 10f && playing ? Red : Cream;
        matchedText.text = matched + " / " + goal;
        scoreText.text = score.ToString("N0");
        collectedText.text = "COLLECTED: " + matched + " / " + goal;
        for (int i = 0; i < hearts.Count; i++) hearts[i].sprite = i < livesLeft ? heartOn : heartOff;
    }

    // ================================================================ decisions
    void Decide(bool recommend)
    {
        if (!playing || busy || now == null || overlay != null) return;
        var card = now.card;
        bool match = card.course == courseIdx;
        bool right = recommend == match;
        string kind = card.career ? "career" : "module";
        var decided = now;

        if (right)
        {
            wrongStreak = 0;
            if (hint != null) hint.Progress();
            if (match)
            {
                matched++; score += 150;
                Play(correctClip);
                Float("MATCH! +150", Emerald);
                Explain("<color=#3DDC97>RECOMMENDED!</color>", "<b>" + card.name + "</b> is tagged " + card.tag + " - a perfect fit for the " + Me.shortTitle + " student.");
            }
            else
            {
                score += 50;
                Play(clickClip);
                Float("FILTERED +50", Amber);
                Explain("<color=#F5C04A>GOOD REJECT!</color>", card.course < 0
                    ? "<b>" + card.name + "</b> isn't an IT " + kind + " at all - filtered out."
                    : "<b>" + card.name + "</b> belongs to the " + Courses[card.course].shortTitle + ", not this student - filtered out.");
            }
        }
        else
        {
            livesLeft--; wrongStreak++;
            Play(wrongClip);
            Float(match ? "THAT WAS A MATCH!" : "WRONG PICK!", Red);
            Explain("<color=#E8505B>" + (match ? "OOPS - IT MATCHED" : "OOPS - NOT A MATCH") + "</color>", match
                ? "<b>" + card.name + "</b> is tagged " + card.tag + " - that's this student's track, so it should be RECOMMENDED."
                : card.course < 0
                    ? "<b>" + card.name + "</b> isn't an IT " + kind + ". REJECT cards that don't fit the student."
                    : "<b>" + card.name + "</b> is for the " + Courses[card.course].shortTitle + ". This student wants " + TagList() + " cards.");
            StartCoroutine(Shake(decided.rt));
        }
        RefreshStats();
        StartCoroutine(Advance(decided, right && match));

        if (matched >= goal) { playing = false; StartCoroutine(Win()); }
        else if (livesLeft <= 0) Fail("NETWORK INTEGRITY LOST", "3 wrong picks crashed the algorithm. Shake it off and try again - read the card's tag and compare it with the student's track.");
        else if (wrongStreak >= 2) { wrongStreak = 0; ShowHint(); }
    }

    // belt moves one slot: decided card goes down (or flies into the Matched Stack), next card becomes the current one
    IEnumerator Advance(View decided, bool toStack)
    {
        busy = true;
        var old = prev;
        prev = toStack ? null : decided;
        var incoming = Spawn(SlotIn);
        var promoted = next;
        next = incoming;
        now = promoted;
        SetActive(decided, false);

        if (toStack)
        {
            int slot = Mathf.Clamp(matched - 1, 0, stackSlots.Count - 1);
            StartCoroutine(FlyToStack(decided, slot));
        }

        float t = 0f, dur = 0.32f;
        float yOld = old != null ? old.rt.anchoredPosition.y : 0, yDec = decided.rt.anchoredPosition.y, yPro = promoted.rt.anchoredPosition.y, yIn = incoming.rt.anchoredPosition.y;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / dur));
            if (old != null) { old.rt.anchoredPosition = new Vector2(0, Mathf.Lerp(yOld, SlotOut, k)); old.cg.alpha = Mathf.Lerp(0.45f, 0f, k); }
            if (!toStack) { decided.rt.anchoredPosition = new Vector2(decided.rt.anchoredPosition.x, Mathf.Lerp(yDec, SlotPrev, k)); decided.cg.alpha = Mathf.Lerp(1f, 0.45f, k); }
            promoted.rt.anchoredPosition = new Vector2(0, Mathf.Lerp(yPro, SlotNow, k));
            promoted.cg.alpha = Mathf.Lerp(0.6f, 1f, k);
            promoted.rt.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, k);
            incoming.rt.anchoredPosition = new Vector2(0, Mathf.Lerp(yIn, SlotNext, k));
            beltScroll -= Time.deltaTime * 0.9f;
            yield return null;
        }
        if (old != null) Destroy(old.rt.gameObject);
        SetActive(now, true);
        busy = false;
    }

    IEnumerator FlyToStack(View v, int slot)
    {
        var target = stackSlots[slot];
        v.rt.SetParent(root, true);
        Vector3 from = v.rt.position, to = target.rectTransform.position;
        float t = 0f, dur = 0.45f;
        while (t < dur)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(t / dur));
            v.rt.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 60f * canvas.scaleFactor;
            v.rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.18f, k);
            v.cg.alpha = Mathf.Lerp(1f, 0.3f, k);
            yield return null;
        }
        target.sprite = Icon(v.card.icon); target.color = Color.white; target.preserveAspect = true;
        StartCoroutine(MinigameHint.Pulse(target.rectTransform, 2));
        Destroy(v.rt.gameObject);
    }

    IEnumerator Shake(RectTransform rt)
    {
        if (rt == null) yield break;
        for (int i = 0; i < 6 && rt != null; i++)
        {
            rt.anchoredPosition = new Vector2((i % 2 == 0 ? 1 : -1) * 16f, rt.anchoredPosition.y);
            yield return new WaitForSeconds(0.035f);
        }
        if (rt != null) rt.anchoredPosition = new Vector2(0, rt.anchoredPosition.y);
    }

    void ShowHint()
    {
        if (now == null) return;
        var card = now.card;
        bool match = card.course == courseIdx;
        Explain("<color=#F5C04A>HINT</color>",
            "This student's cards are tagged " + TagList() + ". This card says <color=#F5C04A>" + card.tag + "</color> - " +
            (match ? "same track, so press <color=#3DDC97>RECOMMEND</color>!" : "not one of theirs, so press <color=#E8505B>REJECT</color>!"));
        if (now.tagChip != null) StartCoroutine(MinigameHint.Pulse(now.tagChip));
        StartCoroutine(MinigameHint.Pulse(match ? recommendBtn : rejectBtn));
    }

    // ================================================================ end of round
    void Fail(string title, string body)
    {
        if (!playing) return;
        playing = false;
        StartCoroutine(FailLater(title, body));
    }

    IEnumerator FailLater(string title, string body)
    {
        yield return new WaitForSeconds(0.55f);
        Play(wrongClip);
        Overlay(title, body + "\n\nYou'll get a new student to match.", "Try again", modalDanger, () =>
        {
            int c = courseIdx;
            if (Courses.Length > 1) { c = Random.Range(0, Courses.Length - 1); if (c >= courseIdx) c++; }
            NewRound(c);
            playing = true;
            if (hint != null) hint.Progress();
        });
    }

    IEnumerator Win()
    {
        busy = true;
        yield return new WaitForSeconds(0.9f);
        Play(completeClip);
        Overlay("ALGORITHM FIXED!",
            "You recommended <color=#3DDC97>" + goal + " perfect matches</color> for the " + Me.shortTitle + " student!\n\n" +
            "That's exactly how a <color=#F5C04A>recommendation algorithm</color> works: it compares a person's profile with the tags on every item, " +
            "recommends the matches and filters out the rest.\n\n" +
            "YouTube, Spotify and online shops run algorithms like this on <color=#F5C04A>cloud servers</color>, matching millions of people in a split second.",
            "Next  >", modalWin, () => Quiz(NextQuestion()));
    }

    static OHContent.Question NextQuestion()
    {
        int i = Random.Range(0, Questions.Length);
        if (Questions.Length > 1 && i == lastQuestion) i = (i + 1) % Questions.Length;
        lastQuestion = i;
        return Questions[i];
    }

    void Quiz(OHContent.Question q)
    {
        quizOpen = true;
        if (overlay != null) Destroy(overlay);
        var o = R("Quiz", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
        var card = Panel("Card", o, 0, 0, 1300, 720, modal);
        var h = T("Heading", card, "QUICK CHECK", 40, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 295, 1100, 60);
        var prompt = T("Prompt", card, q.prompt, 40, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(prompt.rectTransform, 0, 205, 1200, 100);
        prompt.enableAutoSizing = true; prompt.fontSizeMin = 26; prompt.fontSizeMax = 40;
        var feedback = T("Feedback", card, "", 32, Amber, TextAlignmentOptions.Center, bodyFont);
        Box(feedback.rectTransform, 0, -178, 1200, 76);
        feedback.enableAutoSizing = true; feedback.fontSizeMin = 22; feedback.fontSizeMax = 32;
        var opts = new List<Button>();
        Button cont = null;
        for (int i = 0; i < q.options.Length; i++)
        {
            int idx = i;
            var b = Btn(card, (i + 1) + ".  " + q.options[i], new Vector2(0, 95 - i * 88), new Vector2(1120, 76), btnSlate, Cream);
            opts.Add(b);
            b.onClick.AddListener(() =>
            {
                if (idx == q.correct)
                {
                    Play(correctClip);
                    for (int k = 0; k < opts.Count; k++) if (k != idx) opts[k].gameObject.SetActive(false);
                    var img = b.GetComponent<Image>(); img.sprite = btnGreen; b.interactable = false;
                    b.GetComponentInChildren<TextMeshProUGUI>().color = Ink;
                    feedback.color = Emerald; feedback.text = "<b>Correct!</b>  " + q.why;
                    cont.gameObject.SetActive(true);
                }
                else
                {
                    Play(wrongClip);
                    b.GetComponent<Image>().sprite = btnRed; b.interactable = false;
                    feedback.color = Amber; feedback.text = "<b>Not quite - hint:</b>  " + q.hint;
                }
            });
            var cols = b.colors; cols.disabledColor = Color.white; b.colors = cols;
        }
        cont = Btn(card, "Finish  >", new Vector2(0, -282), new Vector2(440, 88), btnAmber, Ink);
        cont.onClick.AddListener(() => { Play(clickClip); QuestNavigator.FinishQuest(questName); });
        cont.gameObject.SetActive(false);
    }

    // ================================================================ input
    static bool KeyLeft()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A);
#endif
    }

    static bool KeyRight()
    {
#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D);
#endif
    }

    static bool IsMobile()
    {
        try { return MobileControls.IsMobileActive || Application.isMobilePlatform; } catch { return Application.isMobilePlatform; }
    }

    // ================================================================ UI
    void LoadArt()
    {
        modal = Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        modalWin = Resources.Load<Sprite>("PixelSkin/pixel_modal_win") ?? modal;
        modalDanger = Resources.Load<Sprite>("PixelSkin/pixel_modal_danger") ?? modal;
        btnAmber = Resources.Load<Sprite>("PixelSkin/pixel_btn_amber");
        btnRed = Resources.Load<Sprite>("PixelSkin/pixel_btn_red");
        btnSlate = Resources.Load<Sprite>("PixelSkin/pixel_btn_slate");
        btnGreen = Resources.Load<Sprite>("AlgorithmChef/ac_btn_green") ?? btnAmber;
        cardSprite = Resources.Load<Sprite>("AlgorithmChef/ac_card");
        glowSprite = Resources.Load<Sprite>("AlgorithmChef/ac_glow");
        tagSprite = Resources.Load<Sprite>("AlgorithmChef/ac_tag");
        heartOn = Resources.Load<Sprite>("AlgorithmChef/ac_heart");
        heartOff = Resources.Load<Sprite>("AlgorithmChef/ac_heart_off");
        clockIcon = Resources.Load<Sprite>("AlgorithmChef/ac_clock");
        checkIcon = Resources.Load<Sprite>("AlgorithmChef/ac_check");
        headFont = Resources.Load<TMP_FontAsset>("PixelSkin/PixelifySans SDF");
        bodyFont = Resources.Load<TMP_FontAsset>("OHFont SDF") ?? headFont;
        if (modal == null || cardSprite == null) Debug.LogWarning("[AlgorithmChef] Missing sprites - run Tools > Algorithm Chef > Build Scene once.");
    }

    Sprite Icon(string key)
    {
        if (string.IsNullOrEmpty(key)) key = "what";
        if (!icons.TryGetValue(key, out var s)) { s = Resources.Load<Sprite>("AlgorithmChef/ac_" + key); icons[key] = s; }
        return s;
    }

    void BuildUI()
    {
        var canvasGO = new GameObject("Algorithm Chef UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 5;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        canvasRT = canvasGO.GetComponent<RectTransform>();
        OHPopup.EnsureEventSystem();

        var bg = R("Background", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        bg.gameObject.AddComponent<Image>().color = Navy;
        CircuitBackdrop(bg);

        root = R("Layout", canvasRT, C, C, Vector2.zero, new Vector2(1920, 1080));

        // ---------- top bar ----------
        var title = Panel("Title", root, -590, 470, 660, 110, modal);
        var t1 = T("Name", title, "ALGORITHM CHEF", 40, Amber, TextAlignmentOptions.Left, headFont);
        OHPopup.Place(t1.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(30, -4), new Vector2(-20, -12));
        var t2 = T("Sub", title, "COURSE & ELECTIVE MATCHER", 26, Muted, TextAlignmentOptions.Left, bodyFont);
        OHPopup.Place(t2.rectTransform, new Vector2(0, 0), new Vector2(1, 0.5f), new Vector2(30, 10), new Vector2(-20, 4));

        var stats = Panel("Stats", root, 75, 470, 650, 110, modal);
        timeText = Stat(stats, -215, "TIME", "01:30", clockIcon);
        matchedText = Stat(stats, 0, "MATCHED", "0 / " + goal, null);
        scoreText = Stat(stats, 215, "SCORE", "0", null);
        scoreText.color = Amber;

        var integ = Panel("Integrity", root, 660, 470, 500, 110, modal);
        var it = T("Label", integ, "NETWORK INTEGRITY", 24, Muted, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(it.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(10, 0), new Vector2(-10, -10));
        for (int i = 0; i < lives; i++)
        {
            var h = R("Heart " + i, integ, C, C, new Vector2((i - (lives - 1) / 2f) * 70, -18), new Vector2(52, 52)).gameObject.AddComponent<Image>();
            h.sprite = heartOn; h.preserveAspect = true;
            hearts.Add(h);
        }

        // ---------- student profile (left) ----------
        var prof = Panel("Student Profile", root, -660, 70, 520, 640, modal);
        var frame = R("Portrait Frame", prof, new Vector2(0, 1), new Vector2(0, 1), new Vector2(105, -105), new Vector2(150, 150));
        var fi = frame.gameObject.AddComponent<Image>(); fi.sprite = tagSprite; fi.type = Image.Type.Sliced; fi.color = Slate;
        portrait = R("Portrait", frame, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -12)).gameObject.AddComponent<Image>();
        portrait.preserveAspect = true;
        courseText = T("Course", prof, "", 30, Amber, TextAlignmentOptions.TopLeft, headFont);
        OHPopup.Place(courseText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(195, -185), new Vector2(-24, -28));
        courseText.enableAutoSizing = true; courseText.fontSizeMin = 18; courseText.fontSizeMax = 30;
        trackText = T("Track", prof, "", 26, Cream, TextAlignmentOptions.Left, headFont);
        OHPopup.Place(trackText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -240), new Vector2(-20, -198));
        trackText.enableAutoSizing = true; trackText.fontSizeMin = 16; trackText.fontSizeMax = 26;
        var likesLabel = T("Likes", prof, "LIKES:", 22, Muted, TextAlignmentOptions.Left, headFont);
        OHPopup.Place(likesLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(28, -276), new Vector2(-20, -246));
        for (int i = 0; i < 3; i++)
        {
            var chip = R("Like " + i, prof, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            OHPopup.Place(chip, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -350 - i * 74), new Vector2(-24, -284 - i * 74));
            var ci = chip.gameObject.AddComponent<Image>(); ci.sprite = btnSlate; ci.type = Image.Type.Sliced;
            var lt = T("Text", chip, "", 26, Cream, TextAlignmentOptions.Left, headFont);
            OHPopup.Place(lt.rectTransform, Vector2.zero, Vector2.one, new Vector2(22, 4), new Vector2(-12, -4));
            lt.enableAutoSizing = true; lt.fontSizeMin = 16; lt.fontSizeMax = 26;
            likeTexts.Add(lt);
        }
        var look = T("Look", prof, "LOOK FOR CARDS TAGGED:", 20, Muted, TextAlignmentOptions.Left, headFont);
        OHPopup.Place(look.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(28, 70), new Vector2(-20, 100));
        for (int i = 0; i < 3; i++)
        {
            var chip = R("Tag " + i, prof, new Vector2(0, 0), new Vector2(0, 0), new Vector2(98 + i * 160, 42), new Vector2(150, 44));
            var ci = chip.gameObject.AddComponent<Image>(); ci.sprite = btnAmber; ci.type = Image.Type.Sliced;
            var lt = T("Text", chip, "", 22, Ink, TextAlignmentOptions.Center, headFont);
            OHPopup.Place(lt.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 2), new Vector2(-6, -2));
            lt.enableAutoSizing = true; lt.fontSizeMin = 12; lt.fontSizeMax = 22;
            tagLabels.Add(lt);
        }

        // ---------- conveyor (middle) ----------
        var rails = R("Conveyor", root, C, C, new Vector2(0, 10), new Vector2(680, 800));
        var ri = rails.gameObject.AddComponent<Image>(); ri.color = Ink;
        var beltArea = R("Belt", rails, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(beltArea, Vector2.zero, Vector2.one, new Vector2(22, 0), new Vector2(-22, 0));
        beltStripes = beltArea.gameObject.AddComponent<RawImage>();
        beltStripes.texture = StripeTexture();
        beltStripes.uvRect = new Rect(0, 0, 1, 800f / 64f);
        beltArea.gameObject.AddComponent<RectMask2D>();
        for (int side = -1; side <= 1; side += 2)
        {
            var rail = R("Rail", rails, new Vector2(side < 0 ? 0 : 1, 0), new Vector2(side < 0 ? 0 : 1, 1), new Vector2(side * -11, 0), new Vector2(22, 0));
            rail.gameObject.AddComponent<Image>().color = Slate;
        }
        belt = R("Cards", beltArea, C, C, Vector2.zero, new Vector2(636, 800));

        // ---------- matched stack (right) ----------
        var stack = Panel("Matched Stack", root, 660, 175, 500, 430, modal);
        var sh = T("Heading", stack, "MATCHED STACK", 28, Muted, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(sh.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(10, -70), new Vector2(-10, -22));
        stackGrid = R("Grid", stack, C, C, new Vector2(0, -8), new Vector2(420, 260));
        int cols = 3, rows = Mathf.CeilToInt(goal / 3f);
        for (int i = 0; i < goal; i++)
        {
            int cx = i % cols, cy = i / cols;
            var slot = R("Slot " + i, stackGrid, C, C, new Vector2((cx - 1) * 135, ((rows - 1) / 2f - cy) * 125), new Vector2(112, 112));
            var si = slot.gameObject.AddComponent<Image>(); si.sprite = tagSprite; si.type = Image.Type.Sliced; si.color = Slate;
            var icon = R("Icon", slot, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, -30)).gameObject.AddComponent<Image>();
            icon.color = new Color(1, 1, 1, 0); icon.preserveAspect = true;
            stackSlots.Add(icon);
        }
        collectedText = T("Collected", stack, "", 26, Amber, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(collectedText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(10, 18), new Vector2(-10, 60));

        // ---------- what just happened (right, under the stack) ----------
        explainCard = Panel("Explain", root, 660, -150, 500, 200, modal);
        explainTitle = T("Title", explainCard, "", 26, Amber, TextAlignmentOptions.TopLeft, headFont);
        OHPopup.Place(explainTitle.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(26, -56), new Vector2(-210, -18));   // HINT button sits top-right
        explainText = T("Text", explainCard, "", 28, Cream, TextAlignmentOptions.TopLeft, bodyFont);
        OHPopup.Place(explainText.rectTransform, Vector2.zero, Vector2.one, new Vector2(26, 16), new Vector2(-20, -60));
        explainText.enableAutoSizing = true; explainText.fontSizeMin = 18; explainText.fontSizeMax = 28; explainText.lineSpacing = -4;

        // ---------- buttons ----------
        rejectBtn = BigButton("Reject", -660, -330, "[ REJECT ]", btnRed, Cream, () => Decide(false), "LEFT");
        recommendBtn = BigButton("Recommend", 660, -330, "[ RECOMMEND ]", btnGreen, Ink, () => Decide(true), "RIGHT");

        // ---------- footer ----------
        footer = Panel("Footer", root, 0, -480, 1840, 96, modal);
        var f1 = T("Line", footer, "MATCH MODULES & CAREERS TO THE STUDENT'S COURSE  •  RECOMMEND OR REJECT", 30, Amber, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(f1.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 8), new Vector2(-20, -8));
        f1.enableAutoSizing = true; f1.fontSizeMin = 18; f1.fontSizeMax = 30;
    }

    TextMeshProUGUI Stat(RectTransform parent, float x, string label, string value, Sprite icon)
    {
        var l = T(label, parent, label, 20, Muted, TextAlignmentOptions.Center, headFont);
        Box(l.rectTransform, x, 22, 200, 30);
        var v = T(label + " Value", parent, value, 38, Cream, TextAlignmentOptions.Center, headFont);
        Box(v.rectTransform, x + (icon != null ? 18 : 0), -16, 180, 48);
        if (icon != null)
        {
            var i = R(label + " Icon", parent, C, C, new Vector2(x - 72, -16), new Vector2(34, 34)).gameObject.AddComponent<Image>();
            i.sprite = icon; i.preserveAspect = true;
        }
        return v;
    }

    RectTransform BigButton(string name, float x, float y, string label, Sprite sprite, Color fg, System.Action click, string key)
    {
        var b = Btn(root, label, new Vector2(x, y), new Vector2(480, 130), sprite, fg);
        b.name = name;
        var t = b.GetComponentInChildren<TextMeshProUGUI>();
        t.fontSizeMax = 46; t.fontSize = 46; t.fontStyle = FontStyles.Bold;
        b.onClick.AddListener(() => click());
        if (!IsMobile())
        {
            var k = T("Key", b.transform, "[" + key + "]", 20, fg, TextAlignmentOptions.Bottom, headFont);
            OHPopup.Place(k.rectTransform, Vector2.zero, new Vector2(1, 0.32f), new Vector2(0, 6), Vector2.zero);
            k.alpha = 0.7f;
            OHPopup.Place(t.rectTransform, new Vector2(0, 0.25f), Vector2.one, new Vector2(20, 0), new Vector2(-20, -6));
        }
        return (RectTransform)b.transform;
    }

    // a card on the conveyor
    View Spawn(float y)
    {
        var card = Draw();
        var rt = R("Card - " + card.name, belt, C, C, new Vector2(0, y), new Vector2(CardW, CardH));
        var v = new View { rt = rt, card = card, cg = rt.gameObject.AddComponent<CanvasGroup>() };
        v.cg.alpha = 0.6f; rt.localScale = Vector3.one * 0.92f;

        var glow = R("Glow", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        OHPopup.Place(glow, Vector2.zero, Vector2.one, new Vector2(-14, -14), new Vector2(14, 14));
        v.glow = glow.gameObject.AddComponent<Image>(); v.glow.sprite = glowSprite; v.glow.type = Image.Type.Sliced; v.glow.raycastTarget = false;
        glow.gameObject.SetActive(false);

        var bgImg = rt.gameObject.AddComponent<Image>(); bgImg.sprite = cardSprite; bgImg.type = Image.Type.Sliced; bgImg.raycastTarget = false;
        if (cardSprite == null) bgImg.color = Cream;

        var iconBox = R("Icon Box", rt, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(92, 0), new Vector2(136, 136));
        var ib = iconBox.gameObject.AddComponent<Image>(); ib.sprite = tagSprite; ib.type = Image.Type.Sliced; ib.color = Slate;
        var icon = R("Icon", iconBox, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-34, -34)).gameObject.AddComponent<Image>();
        icon.sprite = Icon(card.icon); icon.preserveAspect = true;

        var head = T("Head", rt, card.head, 24, CardMuted, TextAlignmentOptions.TopLeft, headFont);
        OHPopup.Place(head.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(180, -54), new Vector2(-20, -18));
        var nm = T("Name", rt, card.name.ToUpperInvariant(), 38, CardInk, TextAlignmentOptions.Left, headFont);
        OHPopup.Place(nm.rectTransform, Vector2.zero, Vector2.one, new Vector2(180, 56), new Vector2(-20, -52));
        nm.enableAutoSizing = true; nm.fontSizeMin = 22; nm.fontSizeMax = 38; nm.lineSpacing = -12;

        var chip = R("Tag", rt, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, Vector2.zero);
        var tagText = T("Text", chip, card.tag, 20, Cream, TextAlignmentOptions.Center, headFont);
        float w = Mathf.Clamp(tagText.GetPreferredValues(card.tag, 400, 40).x + 30, 120, 380);
        chip.anchoredPosition = new Vector2(180 + w / 2f, 34); chip.sizeDelta = new Vector2(w, 38);
        var tagImg = chip.gameObject.AddComponent<Image>(); tagImg.sprite = tagSprite; tagImg.type = Image.Type.Sliced;
        tagImg.color = card.course == courseIdx ? Hex("#2C3560") : card.course < 0 ? Hex("#5A3A48") : Hex("#2C3560");
        OHPopup.Place(tagText.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 2), new Vector2(-8, -2));
        tagText.transform.SetAsLastSibling();
        v.tagChip = chip;
        return v;
    }

    void SetActive(View v, bool on)
    {
        if (v == null) return;
        if (v.glow != null) v.glow.gameObject.SetActive(on);
        v.cg.alpha = on ? 1f : v.cg.alpha;
        v.rt.localScale = Vector3.one * (on ? 1f : 0.92f);
    }

    void Explain(string title, string body)
    {
        if (explainTitle != null) explainTitle.text = title;
        if (explainText != null) explainText.text = body;
    }

    void Float(string text, Color c)
    {
        var t = T("Float", root, text, 40, c, TextAlignmentOptions.Center, headFont);
        Box(t.rectTransform, 0, 128, 900, 64);      // in the gap between the current card and the next one
        t.fontStyle = FontStyles.Bold;
        t.outlineWidth = 0.25f; t.outlineColor = Ink;
        StartCoroutine(FloatUp(t));
    }

    IEnumerator FloatUp(TextMeshProUGUI t)
    {
        float time = 0f;
        var start = t.rectTransform.anchoredPosition;
        while (time < 0.9f && t != null)
        {
            time += Time.deltaTime;
            t.rectTransform.anchoredPosition = start + new Vector2(0, time * 45f);
            t.alpha = 1f - Mathf.Clamp01((time - 0.45f) / 0.45f);
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    void Overlay(string heading, string body, string button, Sprite panelSprite, System.Action onClick)
    {
        if (overlay != null) Destroy(overlay);
        var o = R("Overlay", canvasRT, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        overlay = o.gameObject;
        o.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);
        var card = Panel("Card", o, 0, 0, 1280, 720, panelSprite != null ? panelSprite : modal);
        var h = T("Heading", card, heading, 46, Amber, TextAlignmentOptions.Center, headFont);
        Box(h.rectTransform, 0, 285, 1100, 70);
        var t = T("Body", card, body, 36, Cream, TextAlignmentOptions.Center, bodyFont);
        Box(t.rectTransform, 0, 30, 1120, 400);
        t.enableAutoSizing = true; t.fontSizeMin = 22; t.fontSizeMax = 36; t.lineSpacing = 4;
        var b = Btn(card, button, new Vector2(0, -268), new Vector2(460, 96), btnAmber, Ink);
        b.onClick.AddListener(() => { Play(clickClip); Destroy(overlay); overlay = null; busy = false; onClick?.Invoke(); });
    }

    // ---------------- helpers ----------------
    RectTransform Panel(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
    {
        var rt = R(name, parent, C, C, new Vector2(x, y), new Vector2(w, h));
        var img = rt.gameObject.AddComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; }
        else img.color = DeepBlue;
        return rt;
    }

    Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Sprite sprite, Color fg)
    {
        var r = R(label, parent, C, C, pos, size);
        var img = r.gameObject.AddComponent<Image>();
        if (sprite != null) { img.sprite = sprite; img.type = Image.Type.Sliced; } else img.color = Amber;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
        var cb = b.colors; cb.highlightedColor = new Color(1, 1, 1, 0.92f); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f); b.colors = cb;
        var t = T("Label", r, label, 32, fg, TextAlignmentOptions.Center, headFont);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, new Vector2(20, 6), new Vector2(-20, -6));
        t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = 32;
        return b;
    }

    // faint circuit lines behind everything, like the mockup
    void CircuitBackdrop(RectTransform bg)
    {
        var tex = new Texture2D(64, 64) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        var clear = new Color(0, 0, 0, 0); var line = new Color(0.35f, 0.45f, 0.75f, 0.16f); var dot = new Color(0.35f, 0.55f, 0.9f, 0.35f);
        for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) tex.SetPixel(x, y, clear);
        for (int x = 4; x < 40; x++) tex.SetPixel(x, 12, line);
        for (int y = 12; y < 44; y++) tex.SetPixel(40, y, line);
        for (int x = 40; x < 60; x++) tex.SetPixel(x, 44, line);
        for (int y = 30; y < 60; y++) tex.SetPixel(14, y, line);
        foreach (var p in new[] { new Vector2Int(4, 12), new Vector2Int(60, 44), new Vector2Int(14, 60), new Vector2Int(14, 30) })
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) tex.SetPixel((p.x + dx + 64) % 64, (p.y + dy + 64) % 64, dot);
        tex.Apply();
        var ri = R("Circuit", bg, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<RawImage>();
        ri.texture = tex; ri.uvRect = new Rect(0, 0, 1920f / 192f, 1080f / 192f); ri.raycastTarget = false;
    }

    static Texture2D StripeTexture()
    {
        var tex = new Texture2D(4, 64) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        Color a = Hex("#1B2440"), b = Hex("#222C4E"), edge = Hex("#2C3560");
        for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) tex.SetPixel(x, y, y < 4 ? edge : y < 32 ? a : b);
        tex.Apply();
        return tex;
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
        t.raycastTarget = false;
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
