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
    public AudioClip voiceBlipClip;

    // color palette matching the pixel ui theme
    static readonly Color Navy = Hex("#141B2E");
    static readonly Color Ink = Hex("#0B0F1C");
    static readonly Color Cream = Hex("#FBF6E9");
    static readonly Color Amber = Hex("#F5C04A");
    static readonly Color Emerald = Hex("#3DDC97");
    static readonly Color Red = Hex("#E8505B");
    static readonly Color Muted = Hex("#AEB8DA");
    static readonly Color WireSteel = Hex("#7389C2");
    static readonly Color WireGhostTint = new Color32(168, 192, 240, 215);
    static readonly Color HintGlow = Hex("#F5C04A");
    static readonly Color HintAddGlow = Hex("#3DDC97");

    static readonly string[] IntroLines =
    {
        "Hold on \u2014 my Open House video was halfway to the cloud when a few lab PCs got hacked.",
        "Slice every wire touching the red hacked PCs so it can't spread, but keep every green PC linked to the server."
    };

    static readonly string[] OutroLines =
    {
        "All green PCs online, hacked ones locked out. My video's safely in the NYP Cloud \u2014 thanks for saving the demo!"
    };

    const float MinSliceDragPixels = 15f;
    const float GhostTapRadius = 40f;
    const int WireSegments = 22;
    const float HintSlideDelay = 6f;

    // sprites loaded from resources
    Sprite sprServer, sprPcOnline, sprPcOffline, sprPcHacked, sprPcQuarantined;
    Sprite sprWireStrip, sprWireDotted;
    Sprite sprIconCut, sprIconAdd, sprIconLock, sprSpark;
    Sprite[] sprElectricFrames = new Sprite[3];
    Sprite sprPixelBtnAmber, sprPixelBtnRed, sprPixelModalNavy;

    // runtime graph classes
    class NodeRuntime
    {
        public CutTheWiresLevels.NodeDef def;
        public RectTransform rect;
        public Image image;
        public Image lockStamp;
        public TextMeshProUGUI label;
        public Vector2 pos;
        public bool wasQuarantined;
    }

    class WireRuntime
    {
        public string key;
        public string a;
        public string b;
        public float bend;
        public bool isSolid;
        public bool isGhost;
        public bool isCut;
        public bool isDrawing;
        public Vector2 p0;
        public Vector2 p1;
        public Vector2 p2;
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

    // ui references
    Canvas canvas;
    RectTransform safeRoot;
    RectTransform slidePanel;
    RectTransform boardRect;
    RectTransform wireLayer;
    RectTransform flowLayer;
    RectTransform fxLayer;
    RectTransform nodeLayer;
    RectTransform hintSlideHost;
    SwipeTrailGraphic swipeTrail;
    ArchieDialogueBox dialogueBox;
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
    float levelIdleTimer;
    bool hintSlidIn;

    // animation lock counter blocks input and level transitions while nonzero
    int activeAnimations;
    bool InputLocked => activeAnimations > 0 || (dialogueBox != null && dialogueBox.IsOpen) || levelCompleting || finishedAllLevels;

    readonly Dictionary<string, NodeRuntime> nodeMap = new Dictionary<string, NodeRuntime>();
    readonly List<NodeRuntime> nodes = new List<NodeRuntime>();
    readonly List<WireRuntime> wires = new List<WireRuntime>();
    readonly List<FlowDot> flowDots = new List<FlowDot>();

    // pointer drag state
    bool pointerDown;
    bool draggingSlice;
    Vector2 pointerDownBoardPos;
    Vector2 prevPointerBoardPos;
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
        sprWireStrip = Resources.Load<Sprite>("CutTheWires/wire_strip");
        sprWireDotted = Resources.Load<Sprite>("CutTheWires/wire_dotted");
        sprIconCut = Resources.Load<Sprite>("CutTheWires/icon_cut");
        sprIconAdd = Resources.Load<Sprite>("CutTheWires/icon_add");
        sprIconLock = Resources.Load<Sprite>("CutTheWires/icon_lock");
        sprSpark = Resources.Load<Sprite>("CutTheWires/fx_spark");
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

        // create clean retro fallback clips when no external clip is wired
        if (sliceClip == null) sliceClip = MakeSynthClip("ctw_slice", 0.14f, 920f, 180f, true);
        if (plugClip == null) plugClip = MakeSynthClip("ctw_plug", 0.10f, 340f, 760f, false);
        if (clearClip == null) clearClip = MakeChimeClip("ctw_clear");
        if (buzzClip == null) buzzClip = MakeSynthClip("ctw_buzz", 0.18f, 170f, 110f, true);
        if (voiceBlipClip == null) voiceBlipClip = MakeSynthClip("ctw_blip", 0.045f, 440f, 520f, false);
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

    void PlaySfx(AudioClip clip, float vol = 0.65f)
    {
        if (audioSource == null || clip == null) return;
        audioSource.pitch = 1f;
        audioSource.PlayOneShot(clip, vol);
    }

    // build clean open grid ui with centered move counters and sliding hint button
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
            bgRaw.uvRect = new Rect(0f, 0f, 24f, 14f);
            bgRaw.color = new Color32(195, 210, 240, 255);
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

        // sliding main container for scene entrance animation
        var slideGo = new GameObject("MainSlidePanel", typeof(RectTransform));
        slideGo.transform.SetParent(safeRoot, false);
        slidePanel = (RectTransform)slideGo.transform;
        Fill(slidePanel, 0f, 0f, 0f, 0f);

        // centered top counters below the persistent nyp cloud network bar
        var topRowGo = new GameObject("TopCountersRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        topRowGo.transform.SetParent(slidePanel, false);
        var topRowRt = (RectTransform)topRowGo.transform;
        topRowRt.anchorMin = new Vector2(0.5f, 1f);
        topRowRt.anchorMax = new Vector2(0.5f, 1f);
        topRowRt.pivot = new Vector2(0.5f, 1f);
        topRowRt.anchoredPosition = new Vector2(0f, -104f);
        topRowRt.sizeDelta = new Vector2(760f, 64f);

        var hlg = topRowGo.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.spacing = 24f;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        cutsChipObj = CreateCounterChip("CutsChip", topRowRt, sprIconCut, "CUTS: 2", Amber, out cutsCounterText);
        addsChipObj = CreateCounterChip("AddsChip", topRowRt, sprIconAdd, "ADDS: 1", Emerald, out addsCounterText);

        // compact level label and five dots centered neatly under the counters
        var lvRowGo = new GameObject("LevelDotsRow", typeof(RectTransform));
        lvRowGo.transform.SetParent(slidePanel, false);
        var lvRowRt = (RectTransform)lvRowGo.transform;
        lvRowRt.anchorMin = new Vector2(0.5f, 1f);
        lvRowRt.anchorMax = new Vector2(0.5f, 1f);
        lvRowRt.pivot = new Vector2(0.5f, 1f);
        lvRowRt.anchoredPosition = new Vector2(0f, -176f);
        lvRowRt.sizeDelta = new Vector2(520f, 34f);

        levelLabelText = CreateText("LevelLabel", lvRowRt, "LV 1/5", 20f, Muted, TextAlignmentOptions.Right, headFont);
        levelLabelText.rectTransform.anchorMin = new Vector2(0f, 0f);
        levelLabelText.rectTransform.anchorMax = new Vector2(0.46f, 1f);
        levelLabelText.rectTransform.offsetMin = Vector2.zero;
        levelLabelText.rectTransform.offsetMax = new Vector2(-12f, 0f);

        levelDots.Clear();
        for (int i = 0; i < 5; i++)
        {
            int lvIndex = i;
            var dotGo = new GameObject("Dot_" + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
            dotGo.transform.SetParent(lvRowRt, false);
            var dRt = (RectTransform)dotGo.transform;
            dRt.anchorMin = new Vector2(0.5f, 0.5f);
            dRt.anchorMax = new Vector2(0.5f, 0.5f);
            dRt.pivot = new Vector2(0.5f, 0.5f);
            dRt.anchoredPosition = new Vector2(18f + i * 36f, 0f);
            dRt.sizeDelta = new Vector2(22f, 22f);
            var dImg = dotGo.GetComponent<Image>();
            dImg.color = Muted;
            var dBtn = dotGo.GetComponent<Button>();
            dBtn.onClick.AddListener(() => OnLevelDotClicked(lvIndex));
            levelDots.Add(dImg);
        }

        // open transparent network board directly over the tiled grid
        var boardGo = new GameObject("NetworkBoard", typeof(RectTransform));
        boardGo.transform.SetParent(slidePanel, false);
        boardRect = (RectTransform)boardGo.transform;
        boardRect.anchorMin = new Vector2(0f, 0f);
        boardRect.anchorMax = new Vector2(1f, 1f);
        boardRect.offsetMin = new Vector2(36f, 92f);
        boardRect.offsetMax = new Vector2(-36f, -212f);
        boardBasePos = boardRect.anchoredPosition;

        // layers inside board in exact draw order
        wireLayer = CreateLayer("WireLayer", boardRect);
        flowLayer = CreateLayer("FlowLayer", boardRect);
        nodeLayer = CreateLayer("NodeLayer", boardRect);
        fxLayer = CreateLayer("FxLayer", boardRect);

        // swipe trail graphic on top of fx layer
        var trailGo = new GameObject("SwipeTrail", typeof(RectTransform), typeof(SwipeTrailGraphic));
        trailGo.transform.SetParent(boardRect, false);
        var trailRt = (RectTransform)trailGo.transform;
        Fill(trailRt, 0f, 0f, 0f, 0f);
        swipeTrail = trailGo.GetComponent<SwipeTrailGraphic>();
        swipeTrail.raycastTarget = false;

        // bottom centered nudge text keeping clear of back to map and reset buttons
        nudgeText = CreateText("NudgeText", slidePanel, "", 28f, Amber, TextAlignmentOptions.Center, bodyFont);
        nudgeText.rectTransform.anchorMin = new Vector2(0.28f, 0f);
        nudgeText.rectTransform.anchorMax = new Vector2(0.72f, 0f);
        nudgeText.rectTransform.pivot = new Vector2(0.5f, 0f);
        nudgeText.rectTransform.offsetMin = new Vector2(0f, 22f);
        nudgeText.rectTransform.offsetMax = new Vector2(0f, 76f);
        nudgeText.gameObject.SetActive(false);

        // reset button hidden until player makes any change on the level
        var resetGo = new GameObject("ResetButton", typeof(RectTransform), typeof(Image), typeof(Button));
        resetGo.transform.SetParent(slidePanel, false);
        resetButtonRect = (RectTransform)resetGo.transform;
        resetButtonRect.anchorMin = new Vector2(1f, 0f);
        resetButtonRect.anchorMax = new Vector2(1f, 0f);
        resetButtonRect.pivot = new Vector2(1f, 0f);
        resetButtonRect.anchoredPosition = new Vector2(-28f, 24f);
        resetButtonRect.sizeDelta = new Vector2(210f, 64f);
        resetButtonImg = resetGo.GetComponent<Image>();
        StyleButton(resetButtonImg, sprPixelBtnRed != null ? sprPixelBtnRed : buttonSprite, Red);
        var resetBtn = resetGo.GetComponent<Button>();
        resetBtn.onClick.AddListener(OnResetClicked);
        var resetLbl = CreateText("ResetLabel", resetButtonRect, "RESET", 26f, Cream, TextAlignmentOptions.Center, headFont);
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
        hintSlideHost.anchoredPosition = new Vector2(260f, -108f);
        hintSlideHost.sizeDelta = new Vector2(190f, 58f);

        hintWidget = MinigameHint.Create(safeRoot, new Vector2(1f, 1f), Vector2.zero,
            () => !InputLocked && !finishedAllLevels && hintSlidIn, ShowHint, 22f)
            .Dock(hintSlideHost, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(180f, 54f));

        // persona style dialogue overlay for archie intro and outro
        dialogueBox = ArchieDialogueBox.Create(safeRoot, headFont, bodyFont, audioSource, voiceBlipClip);
    }

    GameObject CreateCounterChip(string name, Transform parent, Sprite icon, string initialText, Color tint, out TextMeshProUGUI labelOut)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(236f, 58f);
        StyleChip(go.GetComponent<Image>(), Navy);

        var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(rt, false);
        var iRt = (RectTransform)iconGo.transform;
        iRt.anchorMin = new Vector2(0f, 0.5f);
        iRt.anchorMax = new Vector2(0f, 0.5f);
        iRt.pivot = new Vector2(0f, 0.5f);
        iRt.anchoredPosition = new Vector2(14f, 0f);
        iRt.sizeDelta = new Vector2(36f, 36f);
        var iImg = iconGo.GetComponent<Image>();
        iImg.sprite = icon;
        iImg.preserveAspect = true;
        iImg.color = icon != null ? Color.white : tint;
        iImg.raycastTarget = false;

        labelOut = CreateText("Text", rt, initialText, 26f, tint, TextAlignmentOptions.Left, bodyFont);
        labelOut.fontStyle = FontStyles.Bold;
        labelOut.rectTransform.anchorMin = new Vector2(0f, 0f);
        labelOut.rectTransform.anchorMax = new Vector2(1f, 1f);
        labelOut.rectTransform.offsetMin = new Vector2(58f, 4f);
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
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        if (font != null) t.font = font;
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

    // entrance animation slides main panel in from top to bottom then plays archie intro
    IEnumerator EntranceAndIntroRoutine()
    {
        activeAnimations++;
        Canvas.ForceUpdateCanvases();
        RebuildBoardGeometry();

        float startY = 1100f;
        float dur = 0.42f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            float y = Mathf.Lerp(startY, 0f, k);
            slidePanel.anchoredPosition = new Vector2(0f, y);
            yield return null;
        }
        slidePanel.anchoredPosition = Vector2.zero;
        activeAnimations--;

        dialogueBox.Show(IntroLines, () =>
        {
            levelIdleTimer = 0f;
            if (hintWidget != null) hintWidget.Progress();
        });
    }

    // load and construct a level graph
    void LoadLevel(int index)
    {
        currentLevel = Mathf.Clamp(index, 0, levels.Length - 1);
        var lv = levels[currentLevel];

        ClearBoardObjects();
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
        if (hintSlideHost != null) hintSlideHost.anchoredPosition = new Vector2(260f, -108f);
        if (swipeTrail != null) swipeTrail.ClearTrail();

        levelLabelText.text = "LV " + (currentLevel + 1) + "/5";
        nudgeText.gameObject.SetActive(false);
        resetButtonObj.SetActive(false);

        UpdateMoveCounters();
        UpdateLevelDots();

        // create nodes
        foreach (var nd in lv.nodes)
        {
            var nr = CreateNodeObject(nd);
            nodes.Add(nr);
            nodeMap[nd.id] = nr;
        }

        // create solid wires
        foreach (var wd in lv.solidWires)
        {
            var wr = CreateWireObject(wd, false);
            wires.Add(wr);
        }

        // create ghost wires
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
        float sz = def.isServer ? 128f : 110f;
        rt.sizeDelta = new Vector2(sz, sz);

        var img = go.GetComponent<Image>();
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.sprite = def.isServer ? sprServer : (def.isHacked ? sprPcHacked : sprPcOnline);

        // node label underneath
        string lblStr = def.isServer ? "SERVER" : (def.isHacked ? "HACKED " + def.id : "PC " + def.id);
        Color lblCol = def.isServer ? Amber : (def.isHacked ? Red : Cream);
        var lbl = CreateText("Label", rt, lblStr, 20f, lblCol, TextAlignmentOptions.Center, bodyFont);
        lbl.fontStyle = FontStyles.Bold;
        lbl.rectTransform.anchorMin = new Vector2(0.5f, 0f);
        lbl.rectTransform.anchorMax = new Vector2(0.5f, 0f);
        lbl.rectTransform.pivot = new Vector2(0.5f, 1f);
        lbl.rectTransform.anchoredPosition = new Vector2(0f, -2f);
        lbl.rectTransform.sizeDelta = new Vector2(150f, 30f);

        // lock stamp for quarantined hacked pcs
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
            lkRt.sizeDelta = new Vector2(44f, 44f);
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
            image = img,
            lockStamp = lockImg,
            label = lbl,
            wasQuarantined = false
        };
    }

    WireRuntime CreateWireObject(CutTheWiresLevels.WireDef def, bool isGhost)
    {
        string key = def.a + "-" + def.b;
        var go = new GameObject((isGhost ? "Ghost_" : "Wire_") + key, typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        go.transform.SetParent(wireLayer, false);
        var rt = (RectTransform)go.transform;
        // stretch rect to cover full wire layer so unity ui never culls custom mesh
        Fill(rt, 0f, 0f, 0f, 0f);

        var g = go.GetComponent<BezierWireGraphic>();
        g.raycastTarget = false;
        g.segments = WireSegments;
        // all uncut solid wires use neutral steel blue with no red spoilers
        g.color = isGhost ? WireGhostTint : WireSteel;

        RectTransform badgeRt = null;
        if (isGhost)
        {
            var bGo = new GameObject("AddBadge_" + key, typeof(RectTransform), typeof(Image));
            bGo.transform.SetParent(wireLayer, false);
            badgeRt = (RectTransform)bGo.transform;
            badgeRt.anchorMin = new Vector2(0.5f, 0.5f);
            badgeRt.anchorMax = new Vector2(0.5f, 0.5f);
            badgeRt.pivot = new Vector2(0.5f, 0.5f);
            badgeRt.sizeDelta = new Vector2(46f, 46f);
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
            bend = def.bend,
            isSolid = !isGhost,
            isGhost = isGhost,
            isCut = false,
            isDrawing = false,
            graphic = g,
            addBadge = badgeRt
        };
    }

    void RebuildBoardGeometry()
    {
        if (boardRect == null) return;
        Rect r = boardRect.rect;
        float padX = 110f;
        float padY = 74f;
        float usableW = Mathf.Max(220f, r.width - padX * 2f);
        float usableH = Mathf.Max(160f, r.height - padY * 2f);
        float scaleRef = Mathf.Min(usableW, usableH * 1.45f);

        foreach (var n in nodes)
        {
            float px = (n.def.x - 0.5f) * usableW;
            // flip y so 0 is top and 1 is bottom matching level data
            float py = (0.5f - n.def.y) * usableH;
            n.pos = new Vector2(px, py);
            n.rect.anchoredPosition = n.pos;
        }

        float halfW = r.width * 0.5f - 28f;
        float halfH = r.height * 0.5f - 28f;

        foreach (var w in wires)
        {
            if (!nodeMap.TryGetValue(w.a, out var na) || !nodeMap.TryGetValue(w.b, out var nb)) continue;
            w.p0 = na.pos;
            w.p2 = nb.pos;
            Vector2 ctrl = BezierWireGraphic.ComputeControl(w.p0, w.p2, w.bend, scaleRef);
            ctrl.x = Mathf.Clamp(ctrl.x, -halfW, halfW);
            ctrl.y = Mathf.Clamp(ctrl.y, -halfH, halfH);
            w.p1 = ctrl;

            if (w.graphic != null)
            {
                Texture tex = w.isGhost
                    ? (sprWireDotted != null ? sprWireDotted.texture : (sprWireStrip != null ? sprWireStrip.texture : null))
                    : (sprWireStrip != null ? sprWireStrip.texture : null);
                float width = w.isGhost ? 20f : 24f;
                float tile = w.isGhost ? 30f : 44f;
                w.graphic.SetCurve(w.p0, w.p1, w.p2, width, tex, tile);
            }

            if (w.addBadge != null)
            {
                w.addBadge.anchoredPosition = BezierWireGraphic.Eval(w.p0, w.p1, w.p2, 0.5f);
            }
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
        UpdateHintPulse();
        UpdateResetPulse();
        UpdateSlidingHintButton();

        // check win only after all active animations finish
        if (pendingWinCheck && activeAnimations == 0 && !levelCompleting && !finishedAllLevels)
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

    void UpdateSlidingHintButton()
    {
        if (hintSlideHost == null) return;
        if (!InputLocked && !finishedAllLevels)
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
            // ignore presses starting on ui buttons like reset or hint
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
            if (!w.isSolid || w.isCut || w.isDrawing) continue;

            if (BezierWireGraphic.SegmentIntersectsCurve(segA, segB, w.p0, w.p1, w.p2, WireSegments, out float hitT, out Vector2 hitPt))
            {
                if (cutsLeft <= 0)
                {
                    PlaySfx(buzzClip, 0.55f);
                    TriggerOutOfMovesNudge();
                    return;
                }

                // disable wire hit detection immediately
                w.isCut = true;
                w.isSolid = false;
                cutsLeft--;
                MarkLevelTouched();
                if (w.graphic != null) w.graphic.gameObject.SetActive(false);

                PlaySfx(sliceClip, 0.7f);
                UpdateMoveCounters();
                EvaluateNetworkState(true);
                if (hintWidget != null) hintWidget.Progress();

                // spawn floppy physics wire halves and animated electric sparks
                StartCoroutine(AnimateCutWireRopeRoutine(w, hitT, hitPt));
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

            float d = BezierWireGraphic.DistanceToCurve(localPos, w.p0, w.p1, w.p2, WireSegments, out _, out _);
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
        MarkLevelTouched();
        UpdateMoveCounters();
        PlaySfx(plugClip, 0.7f);
        if (hintWidget != null) hintWidget.Progress();
        StartCoroutine(AnimateAddWireRoutine(best));
    }

    void MarkLevelTouched()
    {
        if (levelTouched) return;
        levelTouched = true;
        if (resetButtonObj != null && !resetButtonObj.activeSelf)
        {
            resetButtonObj.SetActive(true);
            StartCoroutine(PopScaleRoutine(resetButtonRect, 0.18f));
        }
    }

    // simulates two floppy verlet rope halves pinned to each pc node with electric arcs at both cut ends
    IEnumerator AnimateCutWireRopeRoutine(WireRuntime w, float hitT, Vector2 hitPt)
    {
        activeAnimations++;

        SpawnElectricBurst(hitPt, 14);

        float clampedT = Mathf.Clamp(hitT, 0.12f, 0.88f);
        const int ropePts = 8;

        Vector2[] ptsA = SampleCurveSegment(w.p0, w.p1, w.p2, 0f, clampedT, ropePts);
        Vector2[] prevA = (Vector2[])ptsA.Clone();
        float[] lenA = ComputeSegmentLengths(ptsA);

        Vector2[] ptsB = SampleCurveSegment(w.p0, w.p1, w.p2, 1f, clampedT, ropePts);
        Vector2[] prevB = (Vector2[])ptsB.Clone();
        float[] lenB = ComputeSegmentLengths(ptsB);

        // small outward kick at cut tips so the two halves snap apart
        prevA[ropePts - 1] += new Vector2(12f, -8f);
        prevB[ropePts - 1] += new Vector2(-12f, -8f);

        Texture wireTex = sprWireStrip != null ? sprWireStrip.texture : null;
        var ropeGraphicA = CreateRopeGraphic("CutHalfA");
        var ropeGraphicB = CreateRopeGraphic("CutHalfB");
        ropeGraphicA.SetPolyline(ptsA, 24f, wireTex, 44f);
        ropeGraphicB.SetPolyline(ptsB, 24f, wireTex, 44f);

        // animated electric arc sprites attached to both dangling cut ends
        var arcA = CreateTipArc("CutArcA", ptsA[ropePts - 1]);
        var arcB = CreateTipArc("CutArcB", ptsB[ropePts - 1]);

        // brief hit stop and micro shake
        yield return new WaitForSecondsRealtime(0.028f);
        StartCoroutine(MicroShakeRoutine(0.12f, 8f));

        float dur = 0.68f;
        float t = 0f;
        float nextTipSpark = 0.08f;

        while (t < dur)
        {
            float dt = Mathf.Min(0.033f, Time.unscaledDeltaTime);
            t += dt;

            StepVerletRope(ptsA, prevA, lenA, w.p0, dt, 1550f);
            StepVerletRope(ptsB, prevB, lenB, w.p2, dt, 1550f);

            float fadeStart = 0.42f;
            float alpha = t < fadeStart ? 1f : 1f - Mathf.Clamp01((t - fadeStart) / (dur - fadeStart));
            Color c = WireSteel;
            c.a = alpha;

            if (ropeGraphicA != null)
            {
                ropeGraphicA.color = c;
                ropeGraphicA.SetPolyline(ptsA, 24f, wireTex, 44f);
            }
            if (ropeGraphicB != null)
            {
                ropeGraphicB.color = c;
                ropeGraphicB.SetPolyline(ptsB, 24f, wireTex, 44f);
            }

            // update flickering pixel electric arcs at both cut tips
            int frameIdx = Mathf.FloorToInt(t * 24f) % 3;
            Sprite arcSpr = sprElectricFrames[frameIdx] != null ? sprElectricFrames[frameIdx] : sprSpark;
            UpdateTipArc(arcA, ptsA[ropePts - 1], arcSpr, alpha);
            UpdateTipArc(arcB, ptsB[ropePts - 1], arcSpr, alpha);

            if (t >= nextTipSpark && t < fadeStart)
            {
                nextTipSpark += 0.11f;
                SpawnElectricBurst(ptsA[ropePts - 1], 3);
                SpawnElectricBurst(ptsB[ropePts - 1], 3);
            }

            yield return null;
        }

        if (ropeGraphicA != null) Destroy(ropeGraphicA.gameObject);
        if (ropeGraphicB != null) Destroy(ropeGraphicB.gameObject);
        if (arcA != null) Destroy(arcA.gameObject);
        if (arcB != null) Destroy(arcB.gameObject);

        activeAnimations--;
    }

    static Vector2[] SampleCurveSegment(Vector2 p0, Vector2 p1, Vector2 p2, float tFrom, float tTo, int count)
    {
        var arr = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float t = Mathf.Lerp(tFrom, tTo, i / (float)(count - 1));
            arr[i] = BezierWireGraphic.Eval(p0, p1, p2, t);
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
            Vector2 vel = (pts[i] - prev[i]) * 0.96f;
            prev[i] = pts[i];
            pts[i] += vel + new Vector2(0f, -gravity * dtSq);
        }
        // satisfy distance constraints so cable keeps its real length while bending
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

    BezierWireGraphic CreateRopeGraphic(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        go.transform.SetParent(fxLayer, false);
        var rt = (RectTransform)go.transform;
        Fill(rt, 0f, 0f, 0f, 0f);
        var g = go.GetComponent<BezierWireGraphic>();
        g.raycastTarget = false;
        g.color = WireSteel;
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
        rt.sizeDelta = new Vector2(36f, 36f);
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
            StartCoroutine(SparkParticleRoutine(rt, img, vel, UnityEngine.Random.Range(0.20f, 0.36f)));
        }
    }

    IEnumerator SparkParticleRoutine(RectTransform rt, Image img, Vector2 vel, float life)
    {
        float t = 0f;
        Color baseCol = img.color;
        while (t < life && rt != null)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            vel.y -= 780f * dt;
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
        activeAnimations++;

        if (w.addBadge != null) w.addBadge.gameObject.SetActive(false);

        // create temporary animated solid wire drawing from start node to end node
        var drawGo = new GameObject("DrawingWire", typeof(RectTransform), typeof(CanvasRenderer), typeof(BezierWireGraphic));
        drawGo.transform.SetParent(wireLayer, false);
        var dRt = (RectTransform)drawGo.transform;
        Fill(dRt, 0f, 0f, 0f, 0f);

        var dg = drawGo.GetComponent<BezierWireGraphic>();
        dg.raycastTarget = false;
        dg.segments = WireSegments;
        dg.color = Emerald;
        dg.SetCurve(w.p0, w.p1, w.p2, 24f, sprWireStrip != null ? sprWireStrip.texture : null, 44f);
        dg.SetRange(0f, 0.01f);

        float dur = 0.28f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 2f);
            dg.SetRange(0f, Mathf.Max(0.02f, k));
            yield return null;
        }

        Destroy(drawGo);

        // convert ghost wire into solid steel blue wire
        w.isGhost = false;
        w.isSolid = true;
        w.isDrawing = false;
        w.graphic.color = WireSteel;
        w.graphic.SetCurve(w.p0, w.p1, w.p2, 24f, sprWireStrip != null ? sprWireStrip.texture : null, 44f);
        w.graphic.SetRange(0f, 1f);
        SpawnElectricBurst(w.p2, 7);

        EvaluateNetworkState(true);
        pendingWinCheck = true;
        activeAnimations--;
    }

    // bfs from server over solid wires to update online offline quarantined states and subtle flow dots
    void EvaluateNetworkState(bool allowLockPop)
    {
        var reachable = ComputeReachableFromServer();
        var degrees = ComputeSolidDegrees();

        foreach (var n in nodes)
        {
            if (n.def.isServer)
            {
                n.image.sprite = sprServer;
                continue;
            }

            if (n.def.isHacked)
            {
                bool quarantined = degrees.TryGetValue(n.def.id, out int deg) ? deg == 0 : true;
                n.image.sprite = quarantined ? sprPcQuarantined : sprPcHacked;
                if (n.label != null)
                {
                    n.label.text = quarantined ? "LOCKED " + n.def.id : "HACKED " + n.def.id;
                    n.label.color = quarantined ? Amber : Red;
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
                n.image.sprite = online ? sprPcOnline : sprPcOffline;
                if (n.label != null)
                {
                    n.label.color = online ? Emerald : Muted;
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
                // hacked pc must have zero solid wires attached
                if (degrees.TryGetValue(n.def.id, out int d) && d > 0) return false;
            }
            else
            {
                // every healthy pc must be reachable from server
                if (!reachable.Contains(n.def.id)) return false;
            }
        }
        return true;
    }

    void CheckWinOrStuck()
    {
        if (IsLevelSolved())
        {
            StartCoroutine(LevelClearRoutine());
            return;
        }

        // check if player ran out of moves without solving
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

    IEnumerator LevelClearRoutine()
    {
        levelCompleting = true;
        activeAnimations++;
        levelCleared[currentLevel] = true;
        UpdateLevelDots();
        nudgeText.gameObject.SetActive(false);
        PlaySfx(clearClip, 0.7f);

        // celebratory green pop on healthy nodes
        foreach (var n in nodes)
        {
            if (!n.def.isHacked) StartCoroutine(PopScaleRoutine(n.rect, 0.24f));
        }

        yield return new WaitForSecondsRealtime(0.75f);

        activeAnimations--;
        levelCompleting = false;

        if (currentLevel < levels.Length - 1)
        {
            LoadLevel(currentLevel + 1);
        }
        else
        {
            finishedAllLevels = true;
            dialogueBox.Show(OutroLines, () =>
            {
                QuestNavigator.FinishQuest(questName);
            });
        }
    }

    // one subtle slow moving pulse dot per powered wire
    void RebuildFlowDots(HashSet<string> reachable)
    {
        flowDots.Clear();
        DestroyChildren(flowLayer);

        int idx = 0;
        foreach (var w in wires)
        {
            if (!w.isSolid || w.isCut) continue;
            if (!reachable.Contains(w.a) || !reachable.Contains(w.b)) continue;

            var go = new GameObject("FlowDot", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(flowLayer, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(9f, 9f);

            var img = go.GetComponent<Image>();
            img.sprite = sprSpark;
            img.color = new Color(Emerald.r, Emerald.g, Emerald.b, 0.55f);
            img.raycastTarget = false;

            flowDots.Add(new FlowDot
            {
                wire = w,
                rect = rt,
                img = img,
                t = (idx * 0.31f) % 1f,
                speed = 0.24f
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
            fd.rect.anchoredPosition = BezierWireGraphic.Eval(fd.wire.p0, fd.wire.p1, fd.wire.p2, fd.t);
            // gentle fade at wire ends so pulse feels short and subtle
            float a = Mathf.Sin(fd.t * Mathf.PI) * 0.62f;
            fd.img.color = new Color(Emerald.r, Emerald.g, Emerald.b, a);
        }
    }

    void ShowHint()
    {
        if (InputLocked) return;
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
                w.graphic.color = Color.Lerp(WireSteel, HintGlow, 0.45f + pulse * 0.55f);
            }
            else if (w.isGhost)
            {
                w.graphic.color = Color.Lerp(WireGhostTint, HintAddGlow, 0.45f + pulse * 0.55f);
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
        // allow revisiting cleared levels or current level only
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
