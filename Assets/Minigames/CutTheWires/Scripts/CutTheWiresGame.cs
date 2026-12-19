using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

// five level wire cutting and routing minigame replacing the old file transfer mcq
public class CutTheWiresGame : MonoBehaviour
{
    [Header("Quest")]
    public string questName = "Download/Upload Game";

    [Header("Shared Style Assets")]
    public Sprite bgTile;
    public Sprite panelSprite;
    public Sprite buttonSprite;
    public Sprite chipSprite;
    public TMP_FontAsset headFont;
    public TMP_FontAsset bodyFont;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip sliceClip;
    public AudioClip plugClip;
    public AudioClip clearClip;
    public AudioClip buzzClip;

    // color palette matching the pixel ui theme
    static readonly Color Navy = Hex("#141B2E");
    static readonly Color Cream = Hex("#FBF6E9");
    static readonly Color Amber = Hex("#F5C04A");
    static readonly Color Emerald = Hex("#3DDC97");
    static readonly Color Red = Hex("#E8505B");
    static readonly Color Muted = Hex("#AEB8DA");
    static readonly Color WireNeutral = Color.white;
    static readonly Color WireGhostTint = new Color32(220, 234, 255, 220);
    static readonly Color WireCutDimmed = new Color32(150, 165, 200, 112);
    static readonly Color HintGlow = Hex("#F5C04A");
    static readonly Color HintAddGlow = Hex("#3DDC97");

    static readonly string[] IntroLines =
    {
        "Hold on \u2014 my Open House video was halfway to the cloud when a few lab PCs got hacked.",
        "Slice every wire touching the red hacked PCs so it can't spread, but keep every green PC linked to the server."
    };

    static readonly string[] ReturnLines =
    {
        "Back again? No worries \u2014 just slice the wires touching the red PCs and keep the green ones linked."
    };

    static readonly string[] Level3AddLines =
    {
        "Wait \u2014 one of the healthy PCs got left behind with no cable!",
        "See those dotted wires? Tap one to plug a new cable in and reconnect it to the server."
    };

    static readonly string[] OutroLines =
    {
        "All green PCs online, hacked ones locked out. My video's safely in the NYP Cloud \u2014 thanks for saving the demo!"
    };

    const float MinSliceDragPixels = 15f;
    const float GhostTapRadius = 46f;
    const float HintSlideDelay = 3.5f;

    // tracks whether the visitor already entered and backed out undone
    static bool hasEnteredBefore;
    bool playedLevel3AddIntro;

    public static void ResetSessionFlags()
    {
        hasEnteredBefore = false;
    }

    // sprites loaded from resources
    Sprite sprServer, sprPcOnline, sprPcOffline, sprPcHacked, sprPcQuarantined;
    Sprite sprCircleServer, sprCircleOnline, sprCircleOffline, sprCircleHacked, sprCircleQuarantined;
    Sprite sprWireStrip, sprWireDotted;
    Sprite sprIconCut, sprIconAdd, sprIconLock, sprSpark, sprSlashSpark;
    Sprite sprHandPointer, sprFlowPacket;
    Sprite[] sprElectricFrames = new Sprite[3];
    Sprite sprPixelBtnAmber, sprPixelBtnRed, sprPixelModalNavy;

    // runtime graph classes
    class NodeRuntime
    {
        public CutTheWiresLevels.NodeDef def;
        public RectTransform rect;
        public Image circleBg;
        public Image iconImg;
        public Image lockStamp;
        public TextMeshProUGUI label;
        public float labelAlpha;
        public Vector2 pos;
        public bool wasQuarantined;
    }

    class WireRuntime
    {
        public string key;
        public string a;
        public string b;
        public Vector2[] elbowsNorm;
        public float badgeT;
        public bool isSolid;
        public bool isGhost;
        public bool isCut;
        public bool isDrawing;
        public bool isAddedByPlayer;
        public Vector2[] pathPts;
        public BezierWireGraphic graphic;
        public RectTransform addBadge;
        public bool isHintTarget;
    }

    class FlowDot
    {
        public WireRuntime wire;
        public RectTransform rect;
        public Image img;
        public float t;
        public float speed;
    }

    // persistent dangling rope half kept visible at dimmed opacity until level resets or changes
    class DanglingHalf
    {
        public BezierWireGraphic graphic;
        public Vector2[] pts;
        public Vector2[] prev;
        public float[] lens;
        public Vector2 anchor;
        public float age;
    }

    // ui references
    Canvas canvas;
    RectTransform safeRoot;
    RectTransform slidePanel;
    RectTransform boardRect;
    RectTransform cutRopeLayer;
    RectTransform wireLayer;
    RectTransform flowLayer;
    RectTransform fxLayer;
    RectTransform nodeLayer;
    RectTransform tutorialLayer;
    RectTransform hintSlideHost;
    SwipeTrailGraphic swipeTrail;
    MinigameHint hintWidget;

    TextMeshProUGUI levelLabelText;
    TextMeshProUGUI cutsCounterText;
    TextMeshProUGUI addsCounterText;
    GameObject cutsChipObj;
    GameObject addsChipObj;
    TextMeshProUGUI nudgeText;
    GameObject resetButtonObj;
    RectTransform resetButtonRect;
    Image resetButtonImg;
    readonly List<Image> levelDots = new List<Image>();

    // tutorial visuals for level 1 slice and level 3 add
    bool tutorialActive;
    bool tutorialTapMode;
    RectTransform tutHandRect;
    Vector2 tutStartPos;
    Vector2 tutEndPos;
    float tutAnimTime;

    // gameplay state
    CutTheWiresLevels.LevelDef[] levels;
    int currentLevel;
    readonly bool[] levelCleared = new bool[5];
    int cutsLeft;
    int addsLeft;
    bool levelTouched;
    bool outOfMovesActive;
    bool hintActive;
    bool pendingWinCheck;
    bool levelCompleting;
    bool finishedAllLevels;
    bool dialogueActive;
    float levelIdleTimer;
    bool hintSlidIn;

    // split animation locks so falling wires never block responsive slicing or adding
    int inputLockAnims;
    int visualFxAnims;
    bool InputLocked => inputLockAnims > 0 || dialogueActive || levelCompleting || finishedAllLevels;

    readonly Dictionary<string, NodeRuntime> nodeMap = new Dictionary<string, NodeRuntime>();
    readonly List<NodeRuntime> nodes = new List<NodeRuntime>();
    readonly List<WireRuntime> wires = new List<WireRuntime>();
    readonly List<FlowDot> flowDots = new List<FlowDot>();
    readonly List<DanglingHalf> danglingHalves = new List<DanglingHalf>();

    // pointer drag state
    bool pointerDown;
    bool draggingSlice;
    Vector2 pointerDownBoardPos;
    Vector2 prevPointerBoardPos;
    float nextSlashParticleAt;
    Vector2 boardBasePos;
    Rect lastSafeArea = Rect.zero;
    int lastScreenW;
    int lastScreenH;

    void Start()
    {
        EnsureEventSystem();
        LoadResources();
        EnsureAudio();
        levels = CutTheWiresLevels.BuildAll();
        BuildUI();
        LoadLevel(0);
        StartCoroutine(EntranceAndIntroRoutine());
    }

    void OnDestroy()
    {
        // make sure shared back to map button is never left hidden
        SetBackToMapVisible(true);
    }

    void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    void LoadResources()
    {
        sprServer = Resources.Load<Sprite>("CutTheWires/node_server");
        sprPcOnline = Resources.Load<Sprite>("CutTheWires/node_pc_online");
        sprPcOffline = Resources.Load<Sprite>("CutTheWires/node_pc_offline");
        sprPcHacked = Resources.Load<Sprite>("CutTheWires/node_pc_hacked");
        sprPcQuarantined = Resources.Load<Sprite>("CutTheWires/node_pc_quarantined");

        sprCircleServer = Resources.Load<Sprite>("CutTheWires/node_circle_server");
        sprCircleOnline = Resources.Load<Sprite>("CutTheWires/node_circle_online");
        sprCircleOffline = Resources.Load<Sprite>("CutTheWires/node_circle_offline");
        sprCircleHacked = Resources.Load<Sprite>("CutTheWires/node_circle_hacked");
        sprCircleQuarantined = Resources.Load<Sprite>("CutTheWires/node_circle_quarantined");

        sprWireStrip = Resources.Load<Sprite>("CutTheWires/wire_strip");
        sprWireDotted = Resources.Load<Sprite>("CutTheWires/wire_dotted");
        sprIconCut = Resources.Load<Sprite>("CutTheWires/icon_cut");
        sprIconAdd = Resources.Load<Sprite>("CutTheWires/icon_add");
        sprIconLock = Resources.Load<Sprite>("CutTheWires/icon_lock");
        sprSpark = Resources.Load<Sprite>("CutTheWires/fx_spark");
        sprSlashSpark = Resources.Load<Sprite>("CutTheWires/fx_slash_spark");
        sprHandPointer = Resources.Load<Sprite>("CutTheWires/icon_hand_pointer");
        sprFlowPacket = Resources.Load<Sprite>("CutTheWires/fx_flow_packet");
        sprElectricFrames[0] = Resources.Load<Sprite>("CutTheWires/fx_electric_0");
        sprElectricFrames[1] = Resources.Load<Sprite>("CutTheWires/fx_electric_1");
        sprElectricFrames[2] = Resources.Load<Sprite>("CutTheWires/fx_electric_2");

        sprPixelBtnAmber = Resources.Load<Sprite>("PixelSkin/pixel_btn_amber");
        sprPixelBtnRed = Resources.Load<Sprite>("PixelSkin/pixel_btn_red");
        sprPixelModalNavy = Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");

        if (bodyFont == null) bodyFont = Resources.Load<TMP_FontAsset>("PixelSkin/PixelifySans SDF");
        if (headFont == null) headFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (bodyFont == null) bodyFont = headFont;
    }

    void EnsureAudio()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        AudioMixerRouter.RouteAsSFX(audioSource);

        if (sliceClip == null) sliceClip = MakeSynthClip("ctw_slice", 0.14f, 920f, 180f, true);
        if (plugClip == null) plugClip = MakeSynthClip("ctw_plug", 0.10f, 340f, 760f, false);
        if (clearClip == null) clearClip = MakeChimeClip("ctw_clear");
        if (buzzClip == null) buzzClip = MakeSynthClip("ctw_buzz", 0.18f, 170f, 110f, true);
    }

    static AudioClip MakeSynthClip(string name, float dur, float startFreq, float endFreq, bool noisy)
    {
        int rate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(rate * dur));
        float[] data = new float[samples];
        float phase = 0f;
        var rng = new System.Random(name.GetHashCode());
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            float env = Mathf.Sin(Mathf.Clamp01(t * 14f) * Mathf.PI * 0.5f) * (1f - t);
            float freq = Mathf.Lerp(startFreq, endFreq, t);
            phase += 2f * Mathf.PI * freq / rate;
            float wave = Mathf.Sign(Mathf.Sin(phase)) * 0.45f;
            if (noisy) wave = Mathf.Lerp(wave, (float)(rng.NextDouble() * 2.0 - 1.0) * 0.5f, 0.35f);
            data[i] = wave * env * 0.45f;
        }
        var clip = AudioClip.Create(name, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip MakeChimeClip(string name)
    {
        int rate = 22050;
        float dur = 0.34f;
        int samples = Mathf.RoundToInt(rate * dur);
        float[] data = new float[samples];
        float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
        float phase = 0f;
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)samples;
            int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t * notes.Length));
            float localT = (t * notes.Length) - idx;
            float env = (1f - localT * 0.7f) * (1f - t * 0.5f);
            phase += 2f * Mathf.PI * notes[idx] / rate;
            data[i] = Mathf.Sin(phase) * env * 0.38f;
        }
        var clip = AudioClip.Create(name, samples, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void PlaySfx(AudioClip clip, float vol = 0.45f)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clip, vol * 0.72f);
    }

    void SetBackToMapVisible(bool visible)
    {
        var btm = FindFirstObjectByType<BackToMapButton>(FindObjectsInactive.Include);
        if (btm != null && btm.button != null) btm.button.SetActive(visible);
    }

    void PlayArchieDialogue(string[] lines, Action onDone, string skipSummary = null)
    {
        dialogueActive = true;
        SetBackToMapVisible(false);

        var dm = DialogueManager.Instance;
        if (dm == null) dm = FindFirstObjectByType<DialogueManager>(FindObjectsInactive.Include);

        if (dm != null)
        {
            var list = new List<DialogueLine>();
            foreach (var text in lines)
            {
                list.Add(new DialogueLine
                {
                    speakerName = "Denni",
                    sentence = text,
                    expression = "neutral",
                    displayMode = DialogueDisplayMode.Character
                });
            }
            dm.StartDialogue(list, () =>
            {
                dialogueActive = false;
                if (!finishedAllLevels) SetBackToMapVisible(true);
                onDone?.Invoke();
            }, skipSummary);
        }
        else
        {
            dialogueActive = false;
            if (!finishedAllLevels) SetBackToMapVisible(true);
            onDone?.Invoke();
        }
    }

    // build clean open grid ui sized generously for desktop and mobile
    void BuildUI()
    {
        var canvasGo = new GameObject("CutTheWiresCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // tiled grid background visible directly behind the nodes and wires
        var bgGo = new GameObject("TiledBg", typeof(RectTransform), typeof(RawImage));
        bgGo.transform.SetParent(canvasGo.transform, false);
        var bgRt = (RectTransform)bgGo.transform;
        Fill(bgRt, 0f, 0f, 0f, 0f);
        var bgRaw = bgGo.GetComponent<RawImage>();
        if (bgTile != null && bgTile.texture != null)
        {
            bgTile.texture.wrapMode = TextureWrapMode.Repeat;
            bgRaw.texture = bgTile.texture;
            bgRaw.uvRect = new Rect(0f, 0f, 22f, 13f);
            bgRaw.color = new Color32(185, 200, 235, 255);
        }
        else
        {
            bgRaw.color = Navy;
        }
        bgRaw.raycastTarget = false;

        // safe area container
        var safeGo = new GameObject("SafeArea", typeof(RectTransform));
        safeGo.transform.SetParent(canvasGo.transform, false);
        safeRoot = (RectTransform)safeGo.transform;
        Fill(safeRoot, 0f, 0f, 0f, 0f);
        ApplySafeArea();

        // sliding main container for bottom to center entrance animation
        var slideGo = new GameObject("MainSlidePanel", typeof(RectTransform));
        slideGo.transform.SetParent(safeRoot, false);
        slidePanel = (RectTransform)slideGo.transform;
        Fill(slidePanel, 0f, 0f, 0f, 0f);

        // level label and five dots anchored neatly on top left below persistent bar
        var lvRowGo = new GameObject("LevelDotsRow", typeof(RectTransform));
        lvRowGo.transform.SetParent(slidePanel, false);
        var lvRowRt = (RectTransform)lvRowGo.transform;
        lvRowRt.anchorMin = new Vector2(0f, 1f);
        lvRowRt.anchorMax = new Vector2(0f, 1f);
        lvRowRt.pivot = new Vector2(0f, 1f);
        lvRowRt.anchoredPosition = new Vector2(30f, -142f);
        lvRowRt.sizeDelta = new Vector2(390f, 44f);

        levelLabelText = CreateText("LevelLabel", lvRowRt, "LV 1/5", 24f, Cream, TextAlignmentOptions.Left, headFont);
        levelLabelText.rectTransform.anchorMin = new Vector2(0f, 0f);
        levelLabelText.rectTransform.anchorMax = new Vector2(0f, 1f);
        levelLabelText.rectTransform.pivot = new Vector2(0f, 0.5f);
        levelLabelText.rectTransform.anchoredPosition = Vector2.zero;
        levelLabelText.rectTransform.sizeDelta = new Vector2(150f, 44f);

        levelDots.Clear();
        for (int i = 0; i < 5; i++)
        {
            int lvIndex = i;
            var dotGo = new GameObject("Dot_" + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
            dotGo.transform.SetParent(lvRowRt, false);
            var dRt = (RectTransform)dotGo.transform;
            dRt.anchorMin = new Vector2(0f, 0.5f);
            dRt.anchorMax = new Vector2(0f, 0.5f);
            dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(174f + i * 38f, 0f);
            dRt.sizeDelta = new Vector2(26f, 26f);
            var dImg = dotGo.GetComponent<Image>();
            dImg.color = Muted;
            var dBtn = dotGo.GetComponent<Button>();
            dBtn.onClick.AddListener(() => OnLevelDotClicked(lvIndex));
            levelDots.Add(dImg);
        }

        // centered top counters spaced cleanly below the persistent top hud bar
        var topRowGo = new GameObject("TopCountersRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        topRowGo.transform.SetParent(slidePanel, false);
        var topRowRt = (RectTransform)topRowGo.transform;
        topRowRt.anchorMin = new Vector2(0.5f, 1f);
        topRowRt.anchorMax = new Vector2(0.5f, 1f);
        topRowRt.pivot = new Vector2(0.5f, 1f);
        topRowRt.anchoredPosition = new Vector2(0f, -132f);
        topRowRt.sizeDelta = new Vector2(820f, 74f);

        var hlg = topRowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 28f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        cutsChipObj = CreateCounterChip("CutsChip", topRowRt, sprIconCut, "CUTS: 2", Amber, out cutsCounterText);
        addsChipObj = CreateCounterChip("AddsChip", topRowRt, sprIconAdd, "ADDS: 1", Emerald, out addsCounterText);

        // open transparent network board directly over the tiled grid
        var boardGo = new GameObject("NetworkBoard", typeof(RectTransform));
        boardGo.transform.SetParent(slidePanel, false);
        boardRect = (RectTransform)boardGo.transform;
        boardRect.anchorMin = new Vector2(0f, 0f);
        boardRect.anchorMax = new Vector2(1f, 1f);
        boardRect.offsetMin = new Vector2(24f, 92f);
        boardRect.offsetMax = new Vector2(-24f, -218f);
        boardBasePos = boardRect.anchoredPosition;

        // layers inside board in exact draw order
        cutRopeLayer = CreateLayer("CutRopeLayer", boardRect);
        wireLayer = CreateLayer("WireLayer", boardRect);
        flowLayer = CreateLayer("FlowLayer", boardRect);
        nodeLayer = CreateLayer("NodeLayer", boardRect);
        tutorialLayer = CreateLayer("TutorialLayer", boardRect);
        fxLayer = CreateLayer("FxLayer", boardRect);

        // swipe trail graphic on top of fx layer
        var trailGo = new GameObject("SwipeTrail", typeof(RectTransform), typeof(CanvasRenderer), typeof(SwipeTrailGraphic));
        trailGo.transform.SetParent(boardRect, false);
        var trailRt = (RectTransform)trailGo.transform;
        Fill(trailRt, 0f, 0f, 0f, 0f);
        swipeTrail = trailGo.GetComponent<SwipeTrailGraphic>();
        swipeTrail.raycastTarget = false;

        // bottom centered nudge text keeping clear of back to map and reset buttons
        nudgeText = CreateText("NudgeText", slidePanel, "", 30f, Amber, TextAlignmentOptions.Center, bodyFont);
        nudgeText.rectTransform.anchorMin = new Vector2(0.28f, 0f);
        nudgeText.rectTransform.anchorMax = new Vector2(0.72f, 0f);
        nudgeText.rectTransform.pivot = new Vector2(0.5f, 0f);
        nudgeText.rectTransform.offsetMin = new Vector2(0f, 24f);
        nudgeText.rectTransform.offsetMax = new Vector2(0f, 84f);
        nudgeText.gameObject.SetActive(false);

        // bigger thumb friendly reset button hidden until player makes any change
        var resetGo = new GameObject("ResetButton", typeof(RectTransform), typeof(Image), typeof(Button));
        resetGo.transform.SetParent(slidePanel, false);
        resetButtonRect = (RectTransform)resetGo.transform;
        resetButtonRect.anchorMin = new Vector2(1f, 0f);
        resetButtonRect.anchorMax = new Vector2(1f, 0f);
        resetButtonRect.pivot = new Vector2(1f, 0f);
        resetButtonRect.anchoredPosition = new Vector2(-28f, 24f);
        resetButtonRect.sizeDelta = new Vector2(256f, 78f);
        resetButtonImg = resetGo.GetComponent<Image>();
        StyleButton(resetButtonImg, sprPixelBtnRed != null ? sprPixelBtnRed : buttonSprite, Red);
        var resetBtn = resetGo.GetComponent<Button>();
        resetBtn.onClick.AddListener(OnResetClicked);
        var resetLbl = CreateText("ResetLabel", resetButtonRect, "RESET", 30f, Cream, TextAlignmentOptions.Center, headFont);
        Fill(resetLbl.rectTransform, 8f, 4f, -8f, -4f);
        resetButtonObj = resetGo;
        resetButtonObj.SetActive(false);

        // sliding hint host starts off screen right and slides in after idle delay
        var hintHostGo = new GameObject("HintSlideHost", typeof(RectTransform));
        hintHostGo.transform.SetParent(safeRoot, false);
        hintSlideHost = (RectTransform)hintHostGo.transform;
        hintSlideHost.anchorMin = new Vector2(1f, 1f);
        hintSlideHost.anchorMax = new Vector2(1f, 1f);
        hintSlideHost.pivot = new Vector2(1f, 1f);
        hintSlideHost.anchoredPosition = new Vector2(280f, -132f);
        hintSlideHost.sizeDelta = new Vector2(220f, 68f);

        // huge idle seconds ensures hint never auto triggers and requires manual click
        hintWidget = MinigameHint.Create(safeRoot, new Vector2(1f, 1f), Vector2.zero,
            () => !InputLocked && !finishedAllLevels && !tutorialActive && hintSlidIn, ShowHint, 999999f)
            .Dock(hintSlideHost, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(214f, 66f));
    }

    GameObject CreateCounterChip(string name, Transform parent, Sprite icon, string initialText, Color tint, out TextMeshProUGUI labelOut)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(270f, 68f);
        StyleChip(go.GetComponent<Image>(), Navy);

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(rt, false);
        var iRt = (RectTransform)iconGo.transform;
        iRt.anchorMin = new Vector2(0f, 0.5f);
        iRt.anchorMax = new Vector2(0f, 0.5f);
        iRt.pivot = new Vector2(0f, 0.5f);
        iRt.anchoredPosition = new Vector2(16f, 0f);
        iRt.sizeDelta = new Vector2(42f, 42f);
        var iImg = iconGo.GetComponent<Image>();
        iImg.sprite = icon;
        iImg.preserveAspect = true;
        iImg.color = icon != null ? Color.white : tint;
        iImg.raycastTarget = false;

        labelOut = CreateText("Text", rt, initialText, 30f, tint, TextAlignmentOptions.Left, bodyFont);
        labelOut.fontStyle = FontStyles.Bold;
        labelOut.rectTransform.anchorMin = new Vector2(0f, 0f);
        labelOut.rectTransform.anchorMax = new Vector2(1f, 1f);
        labelOut.rectTransform.offsetMin = new Vector2(68f, 4f);
        labelOut.rectTransform.offsetMax = new Vector2(-10f, -4f);
        return go;
    }

    static RectTransform CreateLayer(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        Fill(rt, 0f, 0f, 0f, 0f);
        return rt;
    }

    void StyleChip(Image img, Color fallback)
    {
        if (chipSprite != null)
        {
            img.sprite = chipSprite;
            img.type = Image.Type.Sliced;
            img.color = fallback;
        }
        else
        {
            img.color = fallback;
        }
        img.raycastTarget = false;
    }

    void StyleButton(Image img, Sprite preferred, Color tint)
    {
        if (preferred != null)
        {
            img.sprite = preferred;
            img.type = Image.Type.Sliced;
            img.color = preferred == sprPixelBtnRed || preferred == sprPixelBtnAmber ? Color.white : tint;
        }
        else
        {
            img.color = tint;
        }
    }

    static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        t.text = text;
        return t;
    }

    static void Fill(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(r, t);
    }

    void ApplySafeArea()
    {
        if (safeRoot == null) return;
        Rect safe = Screen.safeArea;
        lastSafeArea = safe;
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        if (Screen.width <= 0 || Screen.height <= 0) return;
        safeRoot.anchorMin = new Vector2(safe.x / Screen.width, safe.y / Screen.height);
        safeRoot.anchorMax = new Vector2((safe.x + safe.width) / Screen.width, (safe.y + safe.height) / Screen.height);
        safeRoot.offsetMin = Vector2.zero;
        safeRoot.offsetMax = Vector2.zero;
    }

    // wait for scene wipe then gently slide only the network board in from bottom with subtle bounce
    IEnumerator EntranceAndIntroRoutine()
    {
        inputLockAnims++;
        SetBackToMapVisible(false);
        Canvas.ForceUpdateCanvases();
        RebuildBoardGeometry();

        // keep only the network board hidden below screen while top hud stays calmly in place
        Vector2 startPos = boardBasePos + new Vector2(0f, -1100f);
        boardRect.anchoredPosition = startPos;
        float waitWipe = 0f;
        while (ScreenFader.IsTransitioning && waitWipe < 5f)
        {
            waitWipe += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.20f);

        float dur = 0.72f;
        float t = 0f;
        const float overshoot = 0.65f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float u = Mathf.Clamp01(t / dur) - 1f;
            float k = 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
            boardRect.anchoredPosition = Vector2.LerpUnclamped(startPos, boardBasePos, k);
            yield return null;
        }
        boardRect.anchoredPosition = boardBasePos;

        yield return new WaitForSecondsRealtime(0.35f);
        inputLockAnims--;

        bool returning = hasEnteredBefore;
        hasEnteredBefore = true;
        string[] linesToPlay = returning ? ReturnLines : IntroLines;

        PlayArchieDialogue(linesToPlay, () =>
        {
            levelIdleTimer = 0f;
            if (currentLevel == 0)
            {
                ShowLevel1SliceTutorial();
            }
            if (hintWidget != null) hintWidget.Progress();
        }, "Denni asks you to slice every wire touching the red hacked PCs while keeping green PCs linked to the server.");
    }

    // builds the level 1 pointing hand and grey dotted slash guide across only one wire
    void ShowLevel1SliceTutorial()
    {
        ClearTutorial();
        if (!nodeMap.TryGetValue("B", out var nb) || !nodeMap.TryGetValue("C", out var nc))
            return;

        tutorialActive = true;
        tutorialTapMode = false;
        resetButtonObj.SetActive(false);

        // short diagonal slash guide crossing only wire b-c without touching any other wire
        Vector2 midTop = (nb.pos + nc.pos) * 0.5f;
        Vector2 wireDir = (nc.pos - nb.pos).normalized;
        Vector2 perp = new Vector2(-wireDir.y, wireDir.x);
        tutStartPos = midTop + perp * 72f + wireDir * 24f;
        tutEndPos = midTop - perp * 72f - wireDir * 24f;
        tutAnimTime = 0f;

        // low opacity grey dotted slash line visually distinct from active ghost wires
        var lineGo = new GameObject("TutSlashLine", typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        lineGo.transform.SetParent(tutorialLayer, false);
        Fill((RectTransform)lineGo.transform, 0f, 0f, 0f, 0f);
        var lg = lineGo.GetComponent<BezierWireGraphic>();
        lg.raycastTarget = false;
        lg.color = new Color32(185, 194, 214, 118);
        lg.SetPath(new[] { tutStartPos, tutEndPos }, 12f, sprWireDotted != null ? sprWireDotted.texture : null, 28f);

        // larger animated pointing index finger sprite
        var handGo = new GameObject("TutHand", typeof(RectTransform), typeof(Image));
        handGo.transform.SetParent(tutorialLayer, false);
        tutHandRect = (RectTransform)handGo.transform;
        tutHandRect.anchorMin = new Vector2(0.5f, 0.5f);
        tutHandRect.anchorMax = new Vector2(0.5f, 0.5f);
        tutHandRect.pivot = new Vector2(0.4f, 0.9f);
        tutHandRect.anchoredPosition = tutStartPos;
        tutHandRect.sizeDelta = new Vector2(96f, 96f);
        var hImg = handGo.GetComponent<Image>();
        hImg.sprite = sprHandPointer;
        hImg.preserveAspect = true;
        hImg.color = Color.white;
        hImg.raycastTarget = false;

        // compact callout textbox beside the slash guide with dynamic pc or touch copy
        bool isTouch = DeviceDetect.IsMobile || MobileControls.IsMobileUIActive;
        string prompt = isTouch
            ? "Swipe across the wires\nto slice them!"
            : "Hold left click & drag\nacross wires to slice!";

        var boxGo = new GameObject("TutCallout", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(tutorialLayer, false);
        var bRt = (RectTransform)boxGo.transform;
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.pivot = new Vector2(0f, 0.5f);
        bRt.anchoredPosition = tutStartPos + new Vector2(56f, 20f);
        bRt.sizeDelta = new Vector2(360f, 94f);
        var bImg = boxGo.GetComponent<Image>();
        Sprite s = sprPixelModalNavy != null ? sprPixelModalNavy : panelSprite;
        if (s != null) { bImg.sprite = s; bImg.type = Image.Type.Sliced; bImg.color = Color.white; }
        else bImg.color = new Color32(20, 27, 46, 235);
        bImg.raycastTarget = false;

        var txt = CreateText("TutText", bRt, prompt, 24f, Cream, TextAlignmentOptions.Center, bodyFont);
        Fill(txt.rectTransform, 16f, 10f, -16f, -10f);
        txt.ForceMeshUpdate(true, true);
    }

    // animated pointing hand showing how to tap the plus add button on level 3
    void ShowLevel3AddTutorial()
    {
        ClearTutorial();
        WireRuntime targetGhost = null;
        foreach (var w in wires)
        {
            if (w.isGhost && !w.isSolid && w.addBadge != null)
            {
                targetGhost = w;
                if (w.key == "B-E") break;
            }
        }
        if (targetGhost == null || targetGhost.addBadge == null) return;

        tutorialActive = true;
        tutorialTapMode = true;
        Vector2 badgePos = targetGhost.addBadge.anchoredPosition;
        tutStartPos = badgePos + new Vector2(12f, -68f);
        tutEndPos = badgePos + new Vector2(4f, -18f);
        tutAnimTime = 0f;

        var handGo = new GameObject("TutAddHand", typeof(RectTransform), typeof(Image));
        handGo.transform.SetParent(tutorialLayer, false);
        tutHandRect = (RectTransform)handGo.transform;
        tutHandRect.anchorMin = new Vector2(0.5f, 0.5f);
        tutHandRect.anchorMax = new Vector2(0.5f, 0.5f);
        tutHandRect.pivot = new Vector2(0.4f, 0.9f);
        tutHandRect.anchoredPosition = tutStartPos;
        tutHandRect.sizeDelta = new Vector2(96f, 96f);
        var hImg = handGo.GetComponent<Image>();
        hImg.sprite = sprHandPointer;
        hImg.preserveAspect = true;
        hImg.color = Color.white;
        hImg.raycastTarget = false;

        bool isTouch = DeviceDetect.IsMobile || MobileControls.IsMobileUIActive;
        string prompt = isTouch
            ? "Tap the + button to\nplug in a new cable!"
            : "Click the + button to\nplug in a new cable!";

        var boxGo = new GameObject("TutAddCallout", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(tutorialLayer, false);
        var bRt = (RectTransform)boxGo.transform;
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.pivot = new Vector2(0.5f, 0f);
        bRt.anchoredPosition = badgePos + new Vector2(0f, 46f);
        bRt.sizeDelta = new Vector2(360f, 94f);
        var bImg = boxGo.GetComponent<Image>();
        Sprite s = sprPixelModalNavy != null ? sprPixelModalNavy : panelSprite;
        if (s != null) { bImg.sprite = s; bImg.type = Image.Type.Sliced; bImg.color = Color.white; }
        else bImg.color = new Color32(20, 27, 46, 235);
        bImg.raycastTarget = false;

        var txt = CreateText("TutAddText", bRt, prompt, 24f, Cream, TextAlignmentOptions.Center, bodyFont);
        Fill(txt.rectTransform, 16f, 10f, -16f, -10f);
        txt.ForceMeshUpdate(true, true);
    }

    void ClearTutorial()
    {
        tutorialActive = false;
        tutorialTapMode = false;
        tutHandRect = null;
        DestroyChildren(tutorialLayer);
    }

    void UpdateTutorialAnimation()
    {
        if (!tutorialActive || tutHandRect == null) return;
        tutAnimTime += Time.unscaledDeltaTime;

        if (tutorialTapMode)
        {
            // gentle bob and press tap animation aimed at the plus button
            float tapCycle = (tutAnimTime % 0.95f) / 0.95f;
            float bob = Mathf.Sin(tapCycle * Mathf.PI);
            tutHandRect.anchoredPosition = Vector2.Lerp(tutStartPos, tutEndPos, bob);
            float sc = 1f - 0.12f * Mathf.Pow(bob, 3f);
            tutHandRect.localScale = new Vector3(sc, sc, 1f);
            return;
        }

        float cycle = (tutAnimTime % 1.45f) / 1.45f;
        float moveT = Mathf.Clamp01(cycle / 0.72f);
        float eased = 1f - Mathf.Pow(1f - moveT, 2.2f);
        tutHandRect.anchoredPosition = Vector2.Lerp(tutStartPos, tutEndPos, eased);

        // soft fade out before looping back to top
        var img = tutHandRect.GetComponent<Image>();
        if (img != null)
        {
            float alpha = cycle < 0.75f ? 1f : 1f - Mathf.Clamp01((cycle - 0.75f) / 0.22f);
            img.color = new Color(1f, 1f, 1f, alpha);
        }
    }

    // load and construct a level graph
    void LoadLevel(int index)
    {
        currentLevel = Mathf.Clamp(index, 0, levels.Length - 1);
        var lv = levels[currentLevel];

        ClearBoardObjects();
        ClearTutorial();
        cutsLeft = lv.maxCuts;
        addsLeft = lv.maxAdds;
        levelTouched = false;
        outOfMovesActive = false;
        hintActive = false;
        pendingWinCheck = false;
        levelCompleting = false;
        pointerDown = false;
        draggingSlice = false;
        levelIdleTimer = 0f;
        hintSlidIn = false;
        if (hintSlideHost != null) hintSlideHost.anchoredPosition = new Vector2(280f, -132f);
        if (swipeTrail != null) swipeTrail.ClearTrail();

        levelLabelText.text = lv.headerLabel;
        nudgeText.gameObject.SetActive(false);
        resetButtonObj.SetActive(false);

        UpdateMoveCounters();
        UpdateLevelDots();

        foreach (var nd in lv.nodes)
        {
            var nr = CreateNodeObject(nd);
            nodes.Add(nr);
            nodeMap[nd.id] = nr;
        }

        foreach (var wd in lv.solidWires)
        {
            var wr = CreateWireObject(wd, false);
            wires.Add(wr);
        }

        foreach (var wd in lv.ghostWires)
        {
            var wr = CreateWireObject(wd, true);
            wires.Add(wr);
        }

        RebuildBoardGeometry();
        EvaluateNetworkState(false);
        if (hintWidget != null) hintWidget.Progress();
    }

    void ClearBoardObjects()
    {
        nodes.Clear();
        nodeMap.Clear();
        wires.Clear();
        flowDots.Clear();
        danglingHalves.Clear();

        DestroyChildren(cutRopeLayer);
        DestroyChildren(wireLayer);
        DestroyChildren(flowLayer);
        DestroyChildren(nodeLayer);
        DestroyChildren(fxLayer);
    }

    static void DestroyChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    NodeRuntime CreateNodeObject(CutTheWiresLevels.NodeDef def)
    {
        var go = new GameObject("Node_" + def.id, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(nodeLayer, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        float circleSz = def.isServer ? 156f : 140f;
        rt.sizeDelta = new Vector2(circleSz, circleSz);

        var circleImg = go.GetComponent<Image>();
        circleImg.preserveAspect = true;
        circleImg.raycastTarget = false;
        circleImg.sprite = def.isServer ? sprCircleServer : (def.isHacked ? sprCircleHacked : sprCircleOnline);

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(rt, false);
        var iconRt = (RectTransform)iconGo.transform;
        iconRt.anchorMin = new Vector2(0.5f, 0.5f);
        iconRt.anchorMax = new Vector2(0.5f, 0.5f);
        iconRt.pivot = new Vector2(0.5f, 0.5f);
        iconRt.anchoredPosition = Vector2.zero;
        float iconSz = def.isServer ? 104f : 92f;
        iconRt.sizeDelta = new Vector2(iconSz, iconSz);

        var iconImg = iconGo.GetComponent<Image>();
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        iconImg.sprite = def.isServer ? sprServer : (def.isHacked ? sprPcHacked : sprPcOnline);

        // always visible label snapped automatically to clearest open side around circle
        string lblStr = def.isServer ? "SERVER" : (def.isHacked ? "HACKED " + def.id : "PC " + def.id);
        Color lblCol = def.isServer ? Amber : (def.isHacked ? Red : Cream);
        lblCol.a = 1f;
        var lbl = CreateText("Label", rt, lblStr, 22f, lblCol, TextAlignmentOptions.Center, bodyFont);
        lbl.fontStyle = FontStyles.Bold;
        lbl.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
        lbl.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        lbl.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        lbl.rectTransform.sizeDelta = new Vector2(170f, 34f);

        Image lockImg = null;
        if (def.isHacked)
        {
            var lkGo = new GameObject("LockStamp", typeof(RectTransform), typeof(Image));
            lkGo.transform.SetParent(rt, false);
            var lkRt = (RectTransform)lkGo.transform;
            lkRt.anchorMin = new Vector2(1f, 1f);
            lkRt.anchorMax = new Vector2(1f, 1f);
            lkRt.pivot = new Vector2(0.5f, 0.5f);
            lkRt.anchoredPosition = new Vector2(-12f, -12f);
            lkRt.sizeDelta = new Vector2(48f, 48f);
            lockImg = lkGo.GetComponent<Image>();
            lockImg.sprite = sprIconLock;
            lockImg.preserveAspect = true;
            lockImg.raycastTarget = false;
            lkGo.SetActive(false);
        }

        return new NodeRuntime
        {
            def = def,
            rect = rt,
            circleBg = circleImg,
            iconImg = iconImg,
            lockStamp = lockImg,
            label = lbl,
            labelAlpha = 1f,
            wasQuarantined = false
        };
    }

    WireRuntime CreateWireObject(CutTheWiresLevels.WireDef def, bool isGhost)
    {
        string key = def.a + "-" + def.b;
        var go = new GameObject((isGhost ? "Ghost_" : "Wire_") + key, typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        go.transform.SetParent(wireLayer, false);
        var rt = (RectTransform)go.transform;
        Fill(rt, 0f, 0f, 0f, 0f);

        var g = go.GetComponent<BezierWireGraphic>();
        g.raycastTarget = false;
        g.color = isGhost ? WireGhostTint : WireNeutral;

        RectTransform badgeRt = null;
        if (isGhost)
        {
            var bGo = new GameObject("AddBadge_" + key, typeof(RectTransform), typeof(Image));
            bGo.transform.SetParent(wireLayer, false);
            badgeRt = (RectTransform)bGo.transform;
            badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            badgeRt.sizeDelta = new Vector2(56f, 56f);
            var bImg = bGo.GetComponent<Image>();
            bImg.sprite = sprIconAdd;
            bImg.preserveAspect = true;
            bImg.color = Color.white;
            bImg.raycastTarget = false;
        }

        return new WireRuntime
        {
            key = key,
            a = def.a,
            b = def.b,
            elbowsNorm = def.elbows,
            badgeT = def.badgeT > 0f ? def.badgeT : 0.5f,
            isSolid = !isGhost,
            isGhost = isGhost,
            isCut = false,
            isDrawing = false,
            graphic = g,
            addBadge = badgeRt
        };
    }

    Vector2 NormToBoardPos(float nx, float ny, float usableW, float usableH)
    {
        return new Vector2((nx - 0.5f) * usableW, (0.5f - ny) * usableH);
    }

    void RebuildBoardGeometry()
    {
        if (boardRect == null) return;
        Rect r = boardRect.rect;
        float padX = 110f;
        float padY = 82f;
        float usableW = Mathf.Max(260f, r.width - padX * 2f);
        float usableH = Mathf.Max(180f, r.height - padY * 2f);

        foreach (var n in nodes)
        {
            n.pos = NormToBoardPos(n.def.x, n.def.y, usableW, usableH);
            n.rect.anchoredPosition = n.pos;
        }

        foreach (var w in wires)
        {
            if (!nodeMap.TryGetValue(w.a, out var na) || !nodeMap.TryGetValue(w.b, out var nb)) continue;

            Vector2[] elbowsLocal = null;
            if (w.elbowsNorm != null && w.elbowsNorm.Length > 0)
            {
                elbowsLocal = new Vector2[w.elbowsNorm.Length];
                for (int i = 0; i < w.elbowsNorm.Length; i++)
                    elbowsLocal[i] = NormToBoardPos(w.elbowsNorm[i].x, w.elbowsNorm[i].y, usableW, usableH);
            }

            // solid cables get a natural bridge gravity sag so they look suspended and cuttable
            w.pathPts = w.isGhost
                ? BezierWireGraphic.BuildRoutedPath(na.pos, elbowsLocal, nb.pos, 60f)
                : BezierWireGraphic.BuildSaggingPath(na.pos, elbowsLocal, nb.pos, 60f, 0.055f);

            if (w.graphic != null)
            {
                Texture tex = w.isGhost
                    ? (sprWireDotted != null ? sprWireDotted.texture : (sprWireStrip != null ? sprWireStrip.texture : null))
                    : (sprWireStrip != null ? sprWireStrip.texture : null);
                float width = w.isGhost ? 24f : 28f;
                float tile = w.isGhost ? 34f : 48f;
                w.graphic.SetPath(w.pathPts, width, tex, tile);
            }

            if (w.addBadge != null)
            {
                w.addBadge.anchoredPosition = BezierWireGraphic.EvalPath(w.pathPts, w.badgeT);
            }
        }

        SnapNodeLabelsToClearSpots();
    }

    // automatically places each node hover label in the clearest open spot around the circle
    void SnapNodeLabelsToClearSpots()
    {
        foreach (var n in nodes)
        {
            if (n.label == null) continue;
            float r = (n.def.isServer ? 156f : 140f) * 0.5f;
            Vector2[] candidates =
            {
                new Vector2(0f, -(r + 24f)),
                new Vector2(0f, r + 24f),
                new Vector2(-(r + 62f), 0f),
                new Vector2(r + 62f, 0f)
            };

            Vector2 bestOffset = candidates[0];
            float bestClearance = -1f;

            for (int c = 0; c < candidates.Length; c++)
            {
                Vector2 worldPt = n.pos + candidates[c];
                float minDist = float.MaxValue;
                foreach (var w in wires)
                {
                    if (w.isCut || w.pathPts == null) continue;
                    float d = BezierWireGraphic.DistanceToPath(worldPt, w.pathPts, out _, out _);
                    if (d < minDist) minDist = d;
                }
                // prefer bottom or top slightly when equally clear
                float bonus = (c == 0) ? 4f : (c == 1 ? 2f : 0f);
                if (minDist + bonus > bestClearance)
                {
                    bestClearance = minDist + bonus;
                    bestOffset = candidates[c];
                }
            }

            n.label.rectTransform.anchoredPosition = bestOffset;
        }
    }

    void Update()
    {
        if (Screen.width != lastScreenW || Screen.height != lastScreenH || Screen.safeArea != lastSafeArea)
        {
            ApplySafeArea();
            Canvas.ForceUpdateCanvases();
            RebuildBoardGeometry();
        }

        UpdateFlowDots();
        UpdateDanglingRopes();
        UpdateHintPulse();
        UpdateResetPulse();
        UpdateSlidingHintButton();
        UpdateTutorialAnimation();

        if (pendingWinCheck && visualFxAnims == 0 && inputLockAnims == 0 && !levelCompleting && !finishedAllLevels)
        {
            pendingWinCheck = false;
            CheckWinOrStuck();
        }

        if (InputLocked)
        {
            pointerDown = false;
            draggingSlice = false;
            return;
        }

        HandlePointerInput();
    }

    // keeps cut wire halves dropping fast and realistically at dimmed opacity throughout the level
    void UpdateDanglingRopes()
    {
        if (danglingHalves.Count == 0) return;
        float dt = Mathf.Min(0.033f, Time.unscaledDeltaTime);
        float subDt = dt * 0.5f;
        Texture wireTex = sprWireStrip != null ? sprWireStrip.texture : null;

        for (int i = 0; i < danglingHalves.Count; i++)
        {
            var dh = danglingHalves[i];
            if (dh.graphic == null) continue;
            dh.age += dt;
            StepVerletRope(dh.pts, dh.prev, dh.lens, dh.anchor, subDt, 5600f);
            StepVerletRope(dh.pts, dh.prev, dh.lens, dh.anchor, subDt, 5600f);

            // smoothly dim from full brightness to subtle dimmed opacity so active wires stand out
            float dimT = Mathf.Clamp01(dh.age / 0.28f);
            dh.graphic.color = Color.Lerp(WireNeutral, WireCutDimmed, dimT);
            dh.graphic.SetPath(dh.pts, 26f, wireTex, 48f);
        }
    }

    void UpdateNodeHoverLabels()
    {
        Vector2 screenPos = GetPointerScreenPos();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        float dt = Time.unscaledDeltaTime;

        foreach (var n in nodes)
        {
            if (n.label == null || n.rect == null) continue;
            bool hovered = !InputLocked && RectTransformUtility.RectangleContainsScreenPoint(n.rect, screenPos, cam);
            float target = hovered ? 1f : 0f;
            n.labelAlpha = Mathf.MoveTowards(n.labelAlpha, target, dt * 8f);
            Color c = n.label.color;
            c.a = n.labelAlpha;
            n.label.color = c;
        }
    }

    Vector2 GetPointerScreenPos()
    {
#if ENABLE_INPUT_SYSTEM
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.isPressed)
            return ts.primaryTouch.position.ReadValue();
        if (Mouse.current != null)
            return Mouse.current.position.ReadValue();
        return Vector2.zero;
#else
        if (Input.touchCount > 0) return Input.GetTouch(0).position;
        return Input.mousePosition;
#endif
    }

    void UpdateSlidingHintButton()
    {
        if (hintSlideHost == null) return;
        if (!InputLocked && !finishedAllLevels && !tutorialActive)
        {
            levelIdleTimer += Time.unscaledDeltaTime;
            if (!hintSlidIn && levelIdleTimer >= HintSlideDelay)
            {
                hintSlidIn = true;
                StartCoroutine(SlideHintRoutine(-24f, 0.34f));
            }
        }
    }

    IEnumerator SlideHintRoutine(float targetX, float dur)
    {
        float startX = hintSlideHost.anchoredPosition.x;
        float y = hintSlideHost.anchoredPosition.y;
        float t = 0f;
        while (t < dur && hintSlideHost != null)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            hintSlideHost.anchoredPosition = new Vector2(Mathf.Lerp(startX, targetX, k), y);
            yield return null;
        }
        if (hintSlideHost != null) hintSlideHost.anchoredPosition = new Vector2(targetX, y);
    }

    void HandlePointerInput()
    {
        bool pressedThisFrame = false;
        bool isHeld = false;
        bool releasedThisFrame = false;
        Vector2 screenPos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        var ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.isPressed)
        {
            screenPos = ts.primaryTouch.position.ReadValue();
            isHeld = true;
            pressedThisFrame = ts.primaryTouch.press.wasPressedThisFrame;
        }
        else if (ts != null && ts.primaryTouch.press.wasReleasedThisFrame)
        {
            screenPos = ts.primaryTouch.position.ReadValue();
            releasedThisFrame = true;
        }
        else if (Mouse.current != null)
        {
            screenPos = Mouse.current.position.ReadValue();
            pressedThisFrame = Mouse.current.leftButton.wasPressedThisFrame;
            isHeld = Mouse.current.leftButton.isPressed;
            releasedThisFrame = Mouse.current.leftButton.wasReleasedThisFrame;
        }
#else
        if (Input.touchCount > 0)
        {
            var touch = Input.GetTouch(0);
            screenPos = touch.position;
            pressedThisFrame = touch.phase == TouchPhase.Began;
            isHeld = touch.phase == TouchPhase.Moved || touch.phase == TouchPhase.Stationary;
            releasedThisFrame = touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled;
        }
        else
        {
            screenPos = Input.mousePosition;
            pressedThisFrame = Input.GetMouseButtonDown(0);
            isHeld = Input.GetMouseButton(0);
            releasedThisFrame = Input.GetMouseButtonUp(0);
        }
#endif

        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;

        if (pressedThisFrame)
        {
            if (IsPointerOverButton(screenPos)) return;
            if (!RectTransformUtility.RectangleContainsScreenPoint(boardRect, screenPos, cam)) return;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screenPos, cam, out Vector2 local))
            {
                pointerDown = true;
                draggingSlice = false;
                pointerDownBoardPos = local;
                prevPointerBoardPos = local;
            }
        }

        if (pointerDown && isHeld)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screenPos, cam, out Vector2 local))
            {
                if (!draggingSlice && Vector2.Distance(local, pointerDownBoardPos) > MinSliceDragPixels)
                {
                    draggingSlice = true;
                    if (swipeTrail != null) swipeTrail.AddPoint(pointerDownBoardPos);
                }

                if (draggingSlice)
                {
                    if (swipeTrail != null) swipeTrail.AddPoint(local);
                    Vector2 moveDelta = local - prevPointerBoardPos;
                    if (moveDelta.sqrMagnitude > 25f && Time.unscaledTime >= nextSlashParticleAt)
                    {
                        nextSlashParticleAt = Time.unscaledTime + 0.025f;
                        SpawnKnifeSlashParticle(local, moveDelta.normalized);
                    }
                    TrySliceAlongSegment(prevPointerBoardPos, local);
                }
                prevPointerBoardPos = local;
            }
        }

        if (pointerDown && releasedThisFrame)
        {
            if (!draggingSlice)
            {
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(boardRect, screenPos, cam, out Vector2 local))
                {
                    TryTapGhostWire(local);
                }
            }
            pointerDown = false;
            draggingSlice = false;
        }
    }

    void SpawnKnifeSlashParticle(Vector2 pos, Vector2 moveDir)
    {
        var go = new GameObject("SlashGlint", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(fxLayer, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos + UnityEngine.Random.insideUnitCircle * 6f;
        float sz = UnityEngine.Random.Range(14f, 22f);
        rt.sizeDelta = new Vector2(sz, sz);
        float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);

        var img = go.GetComponent<Image>();
        img.sprite = sprSlashSpark != null ? sprSlashSpark : sprSpark;
        img.preserveAspect = true;
        img.color = UnityEngine.Random.value > 0.4f ? Color.white : new Color32(110, 245, 255, 255);
        img.raycastTarget = false;

        Vector2 perp = new Vector2(-moveDir.y, moveDir.x) * UnityEngine.Random.Range(-70f, 70f);
        Vector2 vel = moveDir * 40f + perp;
        StartCoroutine(SparkParticleRoutine(rt, img, vel, 0.18f, 180f));
    }

    bool IsPointerOverButton(Vector2 screenPos)
    {
        if (EventSystem.current == null) return false;
        var ped = new PointerEventData(EventSystem.current) { position = screenPos };
        var results = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, results);
        foreach (var r in results)
        {
            if (r.gameObject.GetComponentInParent<Button>() != null) return true;
        }
        return false;
    }

    void TrySliceAlongSegment(Vector2 segA, Vector2 segB)
    {
        if (InputLocked) return;
        if ((segB - segA).sqrMagnitude < 1f) return;

        for (int i = 0; i < wires.Count; i++)
        {
            var w = wires[i];
            if (!w.isSolid || w.isCut || w.isDrawing || w.isAddedByPlayer) continue;

            if (BezierWireGraphic.SegmentIntersectsPath(segA, segB, w.pathPts, out float hitT, out Vector2 hitPt))
            {
                // ignore slice attempts cleanly on levels that have zero cut budget like level 3
                if (levels[currentLevel].maxCuts <= 0) return;

                if (cutsLeft <= 0)
                {
                    PlaySfx(buzzClip, 0.55f);
                    if (addsLeft <= 0) TriggerOutOfMovesNudge();
                    return;
                }

                if (tutorialActive) ClearTutorial();

                w.isCut = true;
                w.isSolid = false;
                cutsLeft--;
                if (w.graphic != null) w.graphic.gameObject.SetActive(false);

                PlaySfx(sliceClip, 0.7f);
                UpdateMoveCounters();
                EvaluateNetworkState(true);
                SnapNodeLabelsToClearSpots();
                if (hintWidget != null) hintWidget.Progress();

                // hide reset immediately the exact moment the level registers solved
                if (IsLevelSolved())
                {
                    if (resetButtonObj != null) resetButtonObj.SetActive(false);
                }
                else
                {
                    MarkLevelTouched();
                }

                SpawnPersistentDanglingHalves(w, hitT, hitPt);
                pendingWinCheck = true;
                return;
            }
        }
    }

    void TryTapGhostWire(Vector2 localPos)
    {
        if (InputLocked) return;

        WireRuntime best = null;
        float bestDist = GhostTapRadius;
        for (int i = 0; i < wires.Count; i++)
        {
            var w = wires[i];
            if (!w.isGhost || w.isSolid || w.isDrawing) continue;

            float d = BezierWireGraphic.DistanceToPath(localPos, w.pathPts, out _, out _);
            if (w.addBadge != null)
            {
                float bd = Vector2.Distance(localPos, w.addBadge.anchoredPosition);
                if (bd < d) d = bd;
            }
            if (d < bestDist)
            {
                bestDist = d;
                best = w;
            }
        }

        if (best == null) return;

        if (addsLeft <= 0)
        {
            PlaySfx(buzzClip, 0.55f);
            TriggerOutOfMovesNudge();
            return;
        }

        addsLeft--;
        best.isDrawing = true;
        UpdateMoveCounters();
        PlaySfx(plugClip, 0.7f);
        if (hintWidget != null) hintWidget.Progress();
        StartCoroutine(AnimateAddWireRoutine(best));
    }

    void MarkLevelTouched()
    {
        if (tutorialActive || levelTouched) return;
        levelTouched = true;
        if (resetButtonObj != null && !resetButtonObj.activeSelf)
        {
            resetButtonObj.SetActive(true);
            StartCoroutine(PopScaleRoutine(resetButtonRect, 0.18f));
        }
    }

    // creates two pinned dangling rope halves that stay hanging at dimmed opacity for the whole level
    void SpawnPersistentDanglingHalves(WireRuntime w, float hitT, Vector2 hitPt)
    {
        float clampedT = Mathf.Clamp(hitT, 0.12f, 0.88f);
        const int ropePts = 8;

        Vector2[] ptsA = SamplePathSegment(w.pathPts, 0f, clampedT, ropePts);
        Vector2[] prevA = (Vector2[])ptsA.Clone();
        float[] lenA = ComputeSegmentLengths(ptsA);
        prevA[ropePts - 1] += new Vector2(10f, -6f);

        Vector2[] ptsB = SamplePathSegment(w.pathPts, 1f, clampedT, ropePts);
        Vector2[] prevB = (Vector2[])ptsB.Clone();
        float[] lenB = ComputeSegmentLengths(ptsB);
        prevB[ropePts - 1] += new Vector2(-10f, -6f);

        var halfA = new DanglingHalf
        {
            graphic = CreateCutRopeGraphic("DanglingA_" + w.key),
            pts = ptsA,
            prev = prevA,
            lens = lenA,
            anchor = ptsA[0],
            age = 0f
        };
        var halfB = new DanglingHalf
        {
            graphic = CreateCutRopeGraphic("DanglingB_" + w.key),
            pts = ptsB,
            prev = prevB,
            lens = lenB,
            anchor = ptsB[0],
            age = 0f
        };

        danglingHalves.Add(halfA);
        danglingHalves.Add(halfB);

        StartCoroutine(CutImpactFxRoutine(halfA, halfB, hitPt));
    }

    // short electric crackle burst at cut tips while dangling halves keep hanging in background
    IEnumerator CutImpactFxRoutine(DanglingHalf halfA, DanglingHalf halfB, Vector2 hitPt)
    {
        visualFxAnims++;
        SpawnElectricBurst(hitPt, 14);
        StartCoroutine(MicroShakeRoutine(0.10f, 7f));

        var arcA = CreateTipArc("CutArcA", hitPt);
        var arcB = CreateTipArc("CutArcB", hitPt);

        float dur = 0.36f;
        float t = 0f;
        float nextTipSpark = 0.08f;

        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float alpha = 1f - Mathf.Clamp01(t / dur);
            int frameIdx = Mathf.FloorToInt(t * 24f) % 3;
            Sprite arcSpr = sprElectricFrames[frameIdx] != null ? sprElectricFrames[frameIdx] : sprSpark;

            Vector2 tipA = halfA.pts[halfA.pts.Length - 1];
            Vector2 tipB = halfB.pts[halfB.pts.Length - 1];
            UpdateTipArc(arcA, tipA, arcSpr, alpha);
            UpdateTipArc(arcB, tipB, arcSpr, alpha);

            if (t >= nextTipSpark)
            {
                nextTipSpark += 0.10f;
                SpawnElectricBurst(tipA, 2);
                SpawnElectricBurst(tipB, 2);
            }
            yield return null;
        }

        if (arcA != null) Destroy(arcA.gameObject);
        if (arcB != null) Destroy(arcB.gameObject);
        visualFxAnims--;
    }

    static Vector2[] SamplePathSegment(Vector2[] path, float tFrom, float tTo, int count)
    {
        var arr = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Lerp(tFrom, tTo, i / (float)(count - 1));
            arr[i] = BezierWireGraphic.EvalPath(path, t);
        }
        return arr;
    }

    static float[] ComputeSegmentLengths(Vector2[] pts)
    {
        var lens = new float[pts.Length - 1];
        for (int i = 0; i < lens.Length; i++)
            lens[i] = Mathf.Max(4f, Vector2.Distance(pts[i], pts[i + 1]));
        return lens;
    }

    static void StepVerletRope(Vector2[] pts, Vector2[] prev, float[] lens, Vector2 anchor, float dt, float gravity)
    {
        float dtSq = dt * dt;
        pts[0] = anchor;
        prev[0] = anchor;
        for (int i = 1; i < pts.Length; i++)
        {
            Vector2 vel = (pts[i] - prev[i]) * 0.94f;
            prev[i] = pts[i];
            pts[i] += vel + new Vector2(0f, -gravity * dtSq);
        }
        for (int iter = 0; iter < 5; iter++)
        {
            pts[0] = anchor;
            for (int i = 0; i < lens.Length; i++)
            {
                Vector2 delta = pts[i + 1] - pts[i];
                float d = delta.magnitude;
                if (d < 0.0001f) continue;
                float diff = (d - lens[i]) / d;
                if (i == 0)
                {
                    pts[i + 1] -= delta * diff;
                }
                else
                {
                    pts[i] += delta * (diff * 0.5f);
                    pts[i + 1] -= delta * (diff * 0.5f);
                }
            }
        }
    }

    BezierWireGraphic CreateCutRopeGraphic(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        go.transform.SetParent(cutRopeLayer, false);
        Fill((RectTransform)go.transform, 0f, 0f, 0f, 0f);
        var g = go.GetComponent<BezierWireGraphic>();
        g.raycastTarget = false;
        g.color = WireNeutral;
        return g;
    }

    Image CreateTipArc(string name, Vector2 pos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(fxLayer, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(38f, 38f);
        var img = go.GetComponent<Image>();
        img.sprite = sprElectricFrames[0] != null ? sprElectricFrames[0] : sprSpark;
        img.preserveAspect = true;
        img.color = Color.white;
        img.raycastTarget = false;
        return img;
    }

    static void UpdateTipArc(Image img, Vector2 pos, Sprite spr, float alpha)
    {
        if (img == null) return;
        img.rectTransform.anchoredPosition = pos;
        img.sprite = spr;
        img.color = new Color(1f, 1f, 1f, alpha);
    }

    void SpawnElectricBurst(Vector2 pos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("ElectricSpark", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(fxLayer, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            float sz = UnityEngine.Random.Range(14f, 26f);
            rt.sizeDelta = new Vector2(sz, sz);

            var img = go.GetComponent<Image>();
            Sprite s = sprElectricFrames[i % 3];
            img.sprite = (i % 3 == 0 && sprSpark != null) ? sprSpark : (s != null ? s : sprSpark);
            img.preserveAspect = true;
            img.color = (i % 2 == 0) ? Amber : new Color32(110, 245, 255, 255);
            img.raycastTarget = false;

            float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float spd = UnityEngine.Random.Range(130f, 340f);
            Vector2 vel = new Vector2(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd + 45f);
            StartCoroutine(SparkParticleRoutine(rt, img, vel, UnityEngine.Random.Range(0.20f, 0.36f), 780f));
        }
    }

    IEnumerator SparkParticleRoutine(RectTransform rt, Image img, Vector2 vel, float life, float gravity)
    {
        float t = 0f;
        Color baseCol = img.color;
        while (t < life && rt != null)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            vel.y -= gravity * dt;
            rt.anchoredPosition += vel * dt;
            float k = 1f - Mathf.Clamp01(t / life);
            rt.localScale = Vector3.one * k;
            baseCol.a = k;
            img.color = baseCol;
            yield return null;
        }
        if (rt != null) Destroy(rt.gameObject);
    }

    IEnumerator MicroShakeRoutine(float dur, float mag)
    {
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / dur);
            Vector2 off = UnityEngine.Random.insideUnitCircle * (mag * k);
            boardRect.anchoredPosition = boardBasePos + off;
            yield return null;
        }
        boardRect.anchoredPosition = boardBasePos;
    }

    IEnumerator AnimateAddWireRoutine(WireRuntime w)
    {
        visualFxAnims++;

        if (w.addBadge != null) w.addBadge.gameObject.SetActive(false);
        if (tutorialActive) ClearTutorial();

        // pre check if this add finishes the level so reset disappears immediately
        bool willSolve = WillSolveAfterAdding(w);
        if (willSolve)
        {
            if (resetButtonObj != null) resetButtonObj.SetActive(false);
        }
        else
        {
            MarkLevelTouched();
        }

        var drawGo = new GameObject("DrawingWire", typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        drawGo.transform.SetParent(wireLayer, false);
        Fill((RectTransform)drawGo.transform, 0f, 0f, 0f, 0f);

        var dg = drawGo.GetComponent<BezierWireGraphic>();
        dg.raycastTarget = false;
        dg.color = Emerald;
        dg.SetPath(w.pathPts, 28f, sprWireStrip != null ? sprWireStrip.texture : null, 48f);
        dg.SetRange(0f, 0.01f);

        float dur = 0.26f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 2f);
            dg.SetRange(0f, Mathf.Max(0.02f, k));
            yield return null;
        }

        Destroy(drawGo);

        w.isGhost = false;
        w.isSolid = true;
        w.isDrawing = false;
        w.isAddedByPlayer = true;
        w.graphic.color = WireNeutral;
        w.graphic.SetPath(w.pathPts, 28f, sprWireStrip != null ? sprWireStrip.texture : null, 48f);
        w.graphic.SetRange(0f, 1f);
        SpawnElectricBurst(w.pathPts[w.pathPts.Length - 1], 7);

        EvaluateNetworkState(true);
        if (IsLevelSolved() && resetButtonObj != null) resetButtonObj.SetActive(false);
        pendingWinCheck = true;
        visualFxAnims--;
    }

    bool WillSolveAfterAdding(WireRuntime candidate)
    {
        bool prevSolid = candidate.isSolid;
        candidate.isSolid = true;
        bool solved = IsLevelSolved();
        candidate.isSolid = prevSolid;
        return solved;
    }

    // bfs from server over solid wires to update node circles icons lock stamps and visible flow packets
    void EvaluateNetworkState(bool allowLockPop)
    {
        var reachable = ComputeReachableFromServer();
        var degrees = ComputeSolidDegrees();

        foreach (var n in nodes)
        {
            if (n.def.isServer)
            {
                n.iconImg.sprite = sprServer;
                if (n.circleBg != null) n.circleBg.sprite = sprCircleServer;
                continue;
            }

            if (n.def.isHacked)
            {
                bool quarantined = degrees.TryGetValue(n.def.id, out int deg) ? deg == 0 : true;
                n.iconImg.sprite = quarantined ? sprPcQuarantined : sprPcHacked;
                if (n.circleBg != null) n.circleBg.sprite = quarantined ? sprCircleQuarantined : sprCircleHacked;
                if (n.label != null)
                {
                    n.label.text = quarantined ? "LOCKED " + n.def.id : "HACKED " + n.def.id;
                    Color lc = quarantined ? Amber : Red;
                    lc.a = n.labelAlpha;
                    n.label.color = lc;
                }
                if (n.lockStamp != null)
                {
                    n.lockStamp.gameObject.SetActive(quarantined);
                    if (quarantined && !n.wasQuarantined && allowLockPop)
                        StartCoroutine(PopScaleRoutine(n.lockStamp.rectTransform, 0.22f));
                }
                n.wasQuarantined = quarantined;
            }
            else
            {
                bool online = reachable.Contains(n.def.id);
                n.iconImg.sprite = online ? sprPcOnline : sprPcOffline;
                if (n.circleBg != null) n.circleBg.sprite = online ? sprCircleOnline : sprCircleOffline;
                if (n.label != null)
                {
                    Color lc = online ? Emerald : Muted;
                    lc.a = n.labelAlpha;
                    n.label.color = lc;
                }
            }
        }

        RebuildFlowDots(reachable);
    }

    HashSet<string> ComputeReachableFromServer()
    {
        var visited = new HashSet<string>();
        var queue = new Queue<string>();

        foreach (var n in nodes)
        {
            if (n.def.isServer)
            {
                visited.Add(n.def.id);
                queue.Enqueue(n.def.id);
            }
        }

        while (queue.Count > 0)
        {
            string curr = queue.Dequeue();
            foreach (var w in wires)
            {
                if (!w.isSolid || w.isCut) continue;
                string next = null;
                if (w.a == curr) next = w.b;
                else if (w.b == curr) next = w.a;
                if (next != null && !visited.Contains(next))
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    Dictionary<string, int> ComputeSolidDegrees()
    {
        var deg = new Dictionary<string, int>();
        foreach (var n in nodes) deg[n.def.id] = 0;
        foreach (var w in wires)
        {
            if (!w.isSolid || w.isCut) continue;
            if (deg.ContainsKey(w.a)) deg[w.a]++;
            if (deg.ContainsKey(w.b)) deg[w.b]++;
        }
        return deg;
    }

    bool IsLevelSolved()
    {
        var reachable = ComputeReachableFromServer();
        var degrees = ComputeSolidDegrees();

        foreach (var n in nodes)
        {
            if (n.def.isHacked)
            {
                if (degrees.TryGetValue(n.def.id, out int d) && d > 0) return false;
            }
            else
            {
                if (!reachable.Contains(n.def.id)) return false;
            }
        }
        return true;
    }

    void CheckWinOrStuck()
    {
        if (IsLevelSolved())
        {
            if (resetButtonObj != null) resetButtonObj.SetActive(false);
            StartCoroutine(LevelClearRoutine());
            return;
        }

        bool canCutAny = cutsLeft > 0 && HasAnySolidWire();
        bool canAddAny = addsLeft > 0 && HasAnyGhostWire();
        if (!canCutAny && !canAddAny)
        {
            TriggerOutOfMovesNudge();
            PlaySfx(buzzClip, 0.55f);
        }
    }

    bool HasAnySolidWire()
    {
        foreach (var w in wires) if (w.isSolid && !w.isCut) return true;
        return false;
    }

    bool HasAnyGhostWire()
    {
        foreach (var w in wires) if (w.isGhost && !w.isSolid) return true;
        return false;
    }

    void TriggerOutOfMovesNudge()
    {
        outOfMovesActive = true;
        if (nudgeText != null)
        {
            nudgeText.text = "Out of moves \u2014 tap Reset to retry";
            nudgeText.gameObject.SetActive(true);
        }
        if (resetButtonObj != null && !resetButtonObj.activeSelf)
        {
            resetButtonObj.SetActive(true);
        }
    }

    // slides completed level off left then brings next level in from right to center
    IEnumerator LevelClearRoutine()
    {
        levelCompleting = true;
        inputLockAnims++;
        if (resetButtonObj != null) resetButtonObj.SetActive(false);
        levelCleared[currentLevel] = true;
        UpdateLevelDots();
        nudgeText.gameObject.SetActive(false);
        PlaySfx(clearClip, 0.7f);

        foreach (var n in nodes)
        {
            if (!n.def.isHacked) StartCoroutine(PopScaleRoutine(n.rect, 0.24f));
        }

        yield return new WaitForSecondsRealtime(0.45f);

        if (currentLevel < levels.Length - 1)
        {
            float outDur = 0.30f;
            float t = 0f;
            while (t < outDur)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Pow(Mathf.Clamp01(t / outDur), 2f);
                boardRect.anchoredPosition = boardBasePos + new Vector2(Mathf.Lerp(0f, -2100f, k), 0f);
                yield return null;
            }

            int nextLv = currentLevel + 1;
            LoadLevel(nextLv);
            boardRect.anchoredPosition = boardBasePos + new Vector2(2100f, 0f);

            float inDur = 0.36f;
            t = 0f;
            while (t < inDur)
            {
                t += Time.unscaledDeltaTime;
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / inDur), 3f);
                boardRect.anchoredPosition = boardBasePos + new Vector2(Mathf.Lerp(2100f, 0f, k), 0f);
                yield return null;
            }
            boardRect.anchoredPosition = boardBasePos;

            inputLockAnims--;
            levelCompleting = false;

            // brief denni dialogue introducing the add cable mechanic when entering level 3
            if (nextLv == 2 && !playedLevel3AddIntro)
            {
                playedLevel3AddIntro = true;
                yield return new WaitForSecondsRealtime(0.15f);
                PlayArchieDialogue(Level3AddLines, () =>
                {
                    levelIdleTimer = 0f;
                    ShowLevel3AddTutorial();
                    if (hintWidget != null) hintWidget.Progress();
                }, "Denni explains that you can tap a dotted wire to plug in a new cable and reconnect a cut off PC.");
            }
        }
        else
        {
            inputLockAnims--;
            levelCompleting = false;
            finishedAllLevels = true;
            hasEnteredBefore = false;
            playedLevel3AddIntro = false;
            PlayArchieDialogue(OutroLines, () =>
            {
                QuestNavigator.FinishQuest(questName);
            }, "Denni thanks you for isolating the hacked PCs and saving the Open House upload.");
        }
    }

    // one clearly visible glowing energy packet per powered wire
    void RebuildFlowDots(HashSet<string> reachable)
    {
        flowDots.Clear();
        DestroyChildren(flowLayer);

        int idx = 0;
        foreach (var w in wires)
        {
            if (!w.isSolid || w.isCut) continue;
            if (!reachable.Contains(w.a) || !reachable.Contains(w.b)) continue;

            var go = new GameObject("FlowPacket", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(flowLayer, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(20f, 20f);

            var img = go.GetComponent<Image>();
            img.sprite = sprFlowPacket != null ? sprFlowPacket : sprSpark;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;

            flowDots.Add(new FlowDot
            {
                wire = w,
                rect = rt,
                img = img,
                t = (idx * 0.31f) % 1f,
                speed = 0.28f
            });
            idx++;
        }
    }

    void UpdateFlowDots()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < flowDots.Count; i++)
        {
            var fd = flowDots[i];
            if (fd.rect == null || fd.wire == null || !fd.wire.isSolid || fd.wire.isCut) continue;
            fd.t = (fd.t + fd.speed * dt) % 1f;
            fd.rect.anchoredPosition = BezierWireGraphic.EvalPath(fd.wire.pathPts, fd.t);
            float a = Mathf.Clamp01(Mathf.Sin(fd.t * Mathf.PI) * 1.4f);
            fd.img.color = new Color(1f, 1f, 1f, a);
        }
    }

    void ShowHint()
    {
        if (InputLocked || tutorialActive) return;
        hintActive = true;
        var lv = levels[currentLevel];

        var hintCutSet = new HashSet<string>(lv.hintCuts ?? Array.Empty<string>());
        var hintAddSet = new HashSet<string>(lv.hintAdds ?? Array.Empty<string>());

        foreach (var w in wires)
        {
            w.isHintTarget = (w.isSolid && !w.isCut && hintCutSet.Contains(w.key))
                || (w.isGhost && !w.isSolid && hintAddSet.Contains(w.key));
        }

        if (nudgeText != null && !outOfMovesActive)
        {
            nudgeText.text = lv.maxCuts > 0 && lv.maxAdds > 0
                ? "Slice the glowing amber wires, then tap the green dotted wire."
                : (lv.maxAdds > 0 ? "Tap the glowing green dotted wire to reconnect the PC." : "Swipe across the glowing amber wires touching the hacked PC.");
            nudgeText.gameObject.SetActive(true);
        }
    }

    void UpdateHintPulse()
    {
        if (!hintActive) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 7f);
        foreach (var w in wires)
        {
            if (w.graphic == null || w.isCut || w.isDrawing) continue;
            if (!w.isHintTarget) continue;
            if (w.isSolid)
            {
                w.graphic.color = Color.Lerp(WireNeutral, HintGlow, 0.55f + pulse * 0.45f);
            }
            else if (w.isGhost)
            {
                w.graphic.color = Color.Lerp(WireGhostTint, HintAddGlow, 0.55f + pulse * 0.45f);
            }
        }
    }

    void UpdateResetPulse()
    {
        if (!outOfMovesActive || resetButtonRect == null || !resetButtonObj.activeSelf) return;
        float s = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 8f);
        resetButtonRect.localScale = new Vector3(s, s, 1f);
    }

    void UpdateMoveCounters()
    {
        var lv = levels[currentLevel];
        if (cutsChipObj != null) cutsChipObj.SetActive(lv.maxCuts > 0);
        if (addsChipObj != null) addsChipObj.SetActive(lv.maxAdds > 0);
        if (cutsCounterText != null)
        {
            cutsCounterText.text = "CUTS: " + cutsLeft;
            cutsCounterText.color = cutsLeft > 0 ? Amber : Muted;
        }
        if (addsCounterText != null)
        {
            addsCounterText.text = "ADDS: " + addsLeft;
            addsCounterText.color = addsLeft > 0 ? Emerald : Muted;
        }
    }

    void UpdateLevelDots()
    {
        for (int i = 0; i < levelDots.Count; i++)
        {
            if (i == currentLevel) levelDots[i].color = Amber;
            else if (levelCleared[i]) levelDots[i].color = Emerald;
            else levelDots[i].color = new Color32(60, 72, 108, 255);
        }
    }

    void OnResetClicked()
    {
        if (InputLocked) return;
        PlaySfx(plugClip, 0.5f);
        resetButtonRect.localScale = Vector3.one;
        LoadLevel(currentLevel);
    }

    void OnLevelDotClicked(int lvIndex)
    {
        if (InputLocked) return;
        if (lvIndex != currentLevel && !levelCleared[lvIndex]) return;
        PlaySfx(plugClip, 0.5f);
        LoadLevel(lvIndex);
    }

    IEnumerator PopScaleRoutine(RectTransform rt, float dur)
    {
        if (rt == null) yield break;
        float t = 0f;
        while (t < dur && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            float s = 1f + Mathf.Sin(k * Mathf.PI) * 0.25f;
            rt.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
    }

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }
}
