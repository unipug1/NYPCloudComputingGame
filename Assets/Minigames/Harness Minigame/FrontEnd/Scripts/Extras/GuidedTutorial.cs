using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Step-by-step tutorial the first time someone starts the game (after the home screen).
//   1. walk (WASD / arrows)   2. talk to Nimbus (E)   3. open + close the map (M)   4. click a quest (top left)
// Each step shows an objective box at the top, arrows point at what to use, and there's always a Skip button.
// Added by Tools > Gameplay > Build Map Gameplay (newmap).
public class GuidedTutorial : MonoBehaviour
{
    public Transform nimbus;                 // the lobby guide (set by the builder)
    public float moveDistanceToPass = 3f;

    public static bool Running { get; private set; }
    static bool doneThisSession;

    enum Step { None, Move, Talk, Map, Quest, Done }
    Step step = Step.None;

    Transform player;
    Vector3 lastPos;
    float moved;
    bool sawDialogue, sawMapOpen;
    string questPicked;

    // UI
    GameObject ui;
    TextMeshProUGUI stepLabel, objective;
    Button helpButton;
    TextMeshProUGUI helpLabel;
    RectTransform edgeArrow, highlight;
    CanvasGroup boxGroup;                   // objective box: hidden while a chat is on screen (the chat box is at the bottom too)
    CanvasGroup highlightGroup;
    GameObject worldArrow;
    Sprite triangle;

    static readonly Color Navy = new Color32(20, 27, 46, 235), Amber = new Color32(245, 192, 74, 255),
        Cream = new Color32(251, 246, 233, 255), Muted = new Color32(174, 184, 218, 255), Emerald = new Color32(61, 220, 151, 255);

    static GuidedTutorial instance;

    void OnEnable()
    {
        instance = this;
        FrontEndUI.OnGameStarted += Begin;
        QuestNavigator.OnQuestSelected += OnQuestSelected;
    }

    void OnDisable()
    {
        FrontEndUI.OnGameStarted -= Begin;
        QuestNavigator.OnQuestSelected -= OnQuestSelected;
        Running = false;
    }

    void Start()
    {
        var fe = FindFirstObjectByType<FrontEndUI>();
        if (fe == null || fe.frontEndRoot == null || !fe.frontEndRoot.activeInHierarchy) Begin();
    }

    // ================================================================ flow
    // pause menu "New visitor" calls this so the next player gets the tutorial again
    // pause menu "New visitor": stop a tutorial that's halfway, so the next visitor gets it from the start
    public static void ResetForNewVisitor()
    {
        doneThisSession = false;
        if (instance != null && Running)
        {
            instance.StopAllCoroutines();
            if (OHPopup.Current != null) OHPopup.Current.Close(false);
            instance.Finish();
        }
    }

    void Begin()
    {
        // old standalone tutorial is disabled in favor of the ordered opening story
        doneThisSession = true;
        Running = false;
        return;
    }

    IEnumerator Run()
    {
        yield return null;
        // wait until the opening story cutscene finishes before showing tutorial ui
        while (CampusStoryDirector.IsOpeningCutsceneRunning || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning))
        {
            if (!Running) yield break;
            yield return null;
        }
        var p = GameObject.FindWithTag("Player");
        if (p == null) { Running = false; yield break; }
        player = p.transform;
        BuildUI();

        // welcome
        bool go = false;
        OHPopup.Show("WELCOME TO THE NYP CLOUD!",
            "Oh no - a Traffic Storm of Open House visitors crashed the <b>NYP Cloud</b>!\n\n" +
            "Finish the <color=#F5C04A>4 quests</color> to fill the <color=#F5C04A>Cloud Network bar</color> (top of the screen) and get it back online.\n\n" +
            "First, a <b>30-second tutorial</b> so you know how to play.",
            null, 1.5f, 0f, "Start tutorial", () => go = true);
        while (!go) { if (!Running) yield break; yield return null; }

        // 1. move
        SetStep(Step.Move);
        lastPos = player.position; moved = 0;
        while (moved < moveDistanceToPass && Running)
        {
            moved += Vector3.Distance(player.position, lastPos); lastPos = player.position;
            yield return null;
        }
        if (!Running) yield break;
        yield return Tick();

        // 2. talk to Nimbus
        if (nimbus != null)
        {
            SetStep(Step.Talk);
            sawDialogue = false;
            while (Running)
            {
                var dm = DialogueManager.Instance;
                bool talking = dm != null && dm.IsDialogueRunning;
                if (talking && Vector3.Distance(player.position, nimbus.position) < 5f) sawDialogue = true;
                if (sawDialogue && !talking) break;
                yield return null;
            }
            if (!Running) yield break;
            yield return Tick();
        }

        // 3. map
        var map = FindFirstObjectByType<MinimapManager>();
        if (map != null && map.mapUIPanel != null)
        {
            SetStep(Step.Map);
            sawMapOpen = false;
            while (Running)
            {
                if (map.mapUIPanel.activeSelf) sawMapOpen = true;
                else if (sawMapOpen) break;
                yield return null;
            }
            if (!Running) yield break;
            yield return Tick();
        }

        // 4. quest panel
        SetStep(Step.Quest);
        questPicked = null;
        while (questPicked == null && Running) yield return null;
        if (!Running) yield break;
        yield return Tick();
        yield return new WaitForSeconds(1.6f);       // let the teleport wipe finish

        SetStep(Step.Done);
        OHPopup.Show("YOU'RE READY!",
            "You're at your first quest. <b>Talk to the person here (E)</b> to start it.\n\n" +
            "Every quest you finish fills the <color=#F5C04A>Cloud Network bar</color>. Fill it up to restore the NYP Cloud!\n\n" +
            "Press <color=#F5C04A>H</color> for the controls, or <color=#F5C04A>Esc</color> to pause.",
            null, 1f, 0f, "Let's go!");
        Finish();
    }

    IEnumerator Tick()
    {
        objective.text = "<color=#3DDC97>Nice!</color>";
        stepLabel.color = Emerald;
        yield return new WaitForSeconds(0.8f);
        stepLabel.color = Muted;
    }

    void SetStep(Step s)
    {
        step = s;
        worldArrow.SetActive(s == Step.Talk);
        highlight.gameObject.SetActive(s == Step.Quest);
        edgeArrow.gameObject.SetActive(false);
        helpButton.gameObject.SetActive(s == Step.Talk);
        switch (s)
        {
            case Step.Move:
                stepLabel.text = "TUTORIAL  1 / 4";
                objective.text = "Walk around with <color=#F5C04A>W A S D</color> or the <color=#F5C04A>arrow keys</color>";
                break;
            case Step.Talk:
                stepLabel.text = "TUTORIAL  2 / 4";
                objective.text = "Follow the arrow to <color=#F5C04A>Nimbus</color>, our student guide, and press <color=#F5C04A>E</color> to talk";
                helpLabel.text = "Take me there";
                break;
            case Step.Map:
                stepLabel.text = "TUTORIAL  3 / 4";
                objective.text = "Press <color=#F5C04A>M</color> to open the big map, then <color=#F5C04A>M</color> again to close it";
                break;
            case Step.Quest:
                stepLabel.text = "TUTORIAL  4 / 4";
                objective.text = "Your quests are on the <color=#F5C04A>left</color>. <color=#F5C04A>Click one</color> to jump straight to it!";
                break;
        }
    }

    void OnQuestSelected(string q) { if (step == Step.Quest) questPicked = q; }

    public void Skip()
    {
        if (!Running) return;
        StopAllCoroutines();
        if (OHPopup.Current != null) OHPopup.Current.Close(false);
        Finish();
        OHPopup.Show("TUTORIAL SKIPPED", OHContent.Controls, null, 0f, 0f, "Got it");
    }

    void Finish()
    {
        Running = false;
        step = Step.None;
        if (ui != null) Destroy(ui);
        if (worldArrow != null) Destroy(worldArrow);
    }

    void TakeMeThere()
    {
        if (nimbus == null || player == null) return;
        PlayerTeleport.To(nimbus.position + new Vector3(0, -1.0f, 0), "Lobby");
    }

    // ================================================================ pointers
    void LateUpdate()
    {
        if (!Running || ui == null) return;
        if (boxGroup != null)
        {
            bool chatting = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
            boxGroup.alpha = chatting ? 0f : 1f; boxGroup.blocksRaycasts = !chatting;
        }

        // world arrow bobbing above Nimbus + screen-edge arrow when he's off screen
        if (step == Step.Talk && nimbus != null)
        {
            worldArrow.transform.position = nimbus.position + new Vector3(0, 2.4f + Mathf.Sin(Time.time * 4f) * 0.2f, 0);
            var cam = Camera.main;
            if (cam != null)
            {
                var sp = cam.WorldToScreenPoint(nimbus.position);
                bool onScreen = sp.z > 0 && sp.x > 40 && sp.x < Screen.width - 40 && sp.y > 40 && sp.y < Screen.height - 40;
                edgeArrow.gameObject.SetActive(!onScreen);
                if (!onScreen)
                {
                    var centre = new Vector2(Screen.width / 2f, Screen.height / 2f);
                    var dir = ((Vector2)sp - centre); if (sp.z < 0) dir = -dir;
                    dir.Normalize();
                    float m = 110f;
                    float sx = (Screen.width / 2f - m) / Mathf.Max(0.0001f, Mathf.Abs(dir.x));
                    float sy = (Screen.height / 2f - m) / Mathf.Max(0.0001f, Mathf.Abs(dir.y));
                    var pos = centre + dir * Mathf.Min(sx, sy);
                    // never on top of the instruction box at the bottom: slide it up above the box
                    if (boxGroup != null && boxGroup.alpha > 0.5f)
                    {
                        var corners = new Vector3[4];
                        ((RectTransform)boxGroup.transform).GetWorldCorners(corners);
                        float sf = ui.GetComponent<Canvas>().scaleFactor, pad = 80f * sf;
                        if (pos.x > corners[0].x - pad && pos.x < corners[2].x + pad && pos.y < corners[1].y + pad)
                            pos.y = corners[1].y + pad;
                    }
                    edgeArrow.position = pos;
                    edgeArrow.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
                }
            }
        }

        // pulsing frame around the quest panel
        if (step == Step.Quest)
        {
            var panel = FindFirstObjectByType<QuestPanelUI>();
            var rt = panel != null ? (panel.panel != null ? panel.panel : (RectTransform)panel.transform) : null;
            if (rt != null)
            {
                var corners = new Vector3[4];
                rt.GetWorldCorners(corners);
                var cv = rt.GetComponentInParent<Canvas>();
                Camera uiCam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(uiCam, corners[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(uiCam, corners[2]);
                highlight.position = (a + b) / 2f;
                var scale = ui.GetComponent<Canvas>().scaleFactor;
                highlight.sizeDelta = (b - a) / scale + new Vector2(24, 24);
            }
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
            highlightGroup.alpha = 0.4f + 0.6f * k;
        }
    }

    // ================================================================ UI
    void BuildUI()
    {
        triangle = MakeTriangle();

        ui = new GameObject("Tutorial UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        ui.transform.SetParent(transform, false);
        var c = ui.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 350;
        var sc = ui.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
        OHPopup.EnsureEventSystem();

        // objective box (bottom middle, easier to read; the skip / help buttons sit under it)
        var box = OHPopup.Rect("Objective", ui.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(1100, 120));
        boxGroup = box.gameObject.AddComponent<CanvasGroup>();
        var bi = box.gameObject.AddComponent<Image>(); bi.color = Navy; bi.raycastTarget = false;
        var ol = box.gameObject.AddComponent<Outline>(); ol.effectColor = Amber; ol.effectDistance = new Vector2(4, 4);
        stepLabel = OHPopup.Text("Step", box, "", 22, Muted, TextAlignmentOptions.TopLeft);
        OHPopup.Place(stepLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(24, 0), new Vector2(-24, -12));
        objective = OHPopup.Text("Objective", box, "", 32, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(objective.rectTransform, Vector2.zero, Vector2.one, new Vector2(24, 8), new Vector2(-24, -38));
        objective.enableAutoSizing = true; objective.fontSizeMin = 20; objective.fontSizeMax = 32;

        // skip + help buttons under the box
        MakeButton(box, "Skip tutorial", new Vector2(420, -96), new Vector2(220, 52), new Color32(60, 70, 110, 255), Cream, Skip);
        helpButton = MakeButton(box, "Take me there", new Vector2(-400, -96), new Vector2(260, 52), Amber, new Color32(11, 15, 28, 255), TakeMeThere);
        helpLabel = helpButton.GetComponentInChildren<TextMeshProUGUI>();
        helpButton.gameObject.SetActive(false);

        // screen-edge arrow
        edgeArrow = OHPopup.Rect("Edge Arrow", ui.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(130, 130));
        var ea = edgeArrow.gameObject.AddComponent<Image>(); ea.sprite = triangle; ea.color = Amber; ea.raycastTarget = false;
        edgeArrow.gameObject.SetActive(false);

        // highlight frame (quest panel)
        highlight = OHPopup.Rect("Highlight", ui.transform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(100, 100));
        highlightGroup = highlight.gameObject.AddComponent<CanvasGroup>();
        highlightGroup.blocksRaycasts = false; highlightGroup.interactable = false;
        var frame = OHPopup.Rect("Frame", highlight, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        foreach (var side in new[] { (new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -8)), (new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 8)) })
        {
            var r = OHPopup.Rect("Edge", frame, side.Item1, side.Item2, Vector2.zero, new Vector2(0, 8));
            r.pivot = new Vector2(0.5f, side.Item1.y);
            var e = r.gameObject.AddComponent<Image>(); e.raycastTarget = false; e.color = Amber;
        }
        foreach (var side in new[] { (new Vector2(0, 0), new Vector2(0, 1)), (new Vector2(1, 0), new Vector2(1, 1)) })
        {
            var r = OHPopup.Rect("Edge", frame, side.Item1, side.Item2, Vector2.zero, new Vector2(8, 0));
            r.pivot = new Vector2(side.Item1.x, 0.5f);
            var e = r.gameObject.AddComponent<Image>(); e.raycastTarget = false; e.color = Amber;
        }
        highlight.gameObject.SetActive(false);

        // world arrow above Nimbus
        worldArrow = new GameObject("Tutorial Arrow");
        var sr = worldArrow.AddComponent<SpriteRenderer>();
        sr.sprite = triangle; sr.color = Amber; sr.sortingOrder = 95;
        worldArrow.transform.localScale = new Vector3(1.5f, 1.5f, 1);
        worldArrow.transform.rotation = Quaternion.Euler(0, 0, 180);   // point down
        worldArrow.SetActive(false);
    }

    Button MakeButton(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
    {
        var r = OHPopup.Rect(label, parent, new Vector2(0.5f, 0), new Vector2(0.5f, 0), pos, size);
        var img = r.gameObject.AddComponent<Image>(); img.color = bg;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(onClick);
        var t = OHPopup.Text("Label", r, label, 24, fg, TextAlignmentOptions.Center);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return b;
    }

    // simple up-pointing triangle sprite made in code (no art needed)
    static Sprite MakeTriangle()
    {
        const int S = 32;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float half = (S - y) / 2f;              // narrow at the top
                bool inside = Mathf.Abs(x - S / 2f + 0.5f) <= half * 0.95f && y > 2;
                bool edge = inside && (Mathf.Abs(x - S / 2f + 0.5f) > half * 0.95f - 2.5f || y < 6);
                tex.SetPixel(x, y, inside ? (edge ? new Color32(20, 27, 46, 255) : Color.white) : Color.clear);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 32);
    }
}
