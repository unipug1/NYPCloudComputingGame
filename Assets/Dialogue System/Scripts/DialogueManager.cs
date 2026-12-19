using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Events;
using TMPro;

using Image = UnityEngine.UI.Image;

public class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [System.Serializable]
    public class CharacterPortraitSlot
    {
        public string speakerKey = "";
        public Sprite neutral;
        public Sprite convinced;
        public Sprite sus;
        public Sprite thinking;
    }

    [Header("Cinematic Box and Root")]
    [SerializeField] private GameObject cinematicRoot;
    [SerializeField] private CanvasGroup cinematicCanvasGroup;
    [SerializeField] private RectTransform cinematicRootRect;
    [SerializeField] private RectTransform dialogueBoxRect;
    [SerializeField] private float cinematicSlideOffsetY = 80f;
    [SerializeField] private float cinematicTransitionDuration = 0.2f;
    [SerializeField] private AnimationCurve cinematicSlideCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Text References")]
    [SerializeField] private TMP_Text cinematicNameText;
    [SerializeField] private TMP_Text cinematicSentenceText;

    [Header("Portrait Registry")]
    [SerializeField] private Sprite mrTanNeutral;
    [SerializeField] private Sprite mrTanConvinced;
    [SerializeField] private Sprite mrTanSus;
    [SerializeField] private Sprite mrTanThinking;
    [SerializeField] private Sprite placeholderMale;
    [SerializeField] private Sprite placeholderFemale;
    [SerializeField] private Sprite continueArrowSprite;
    [SerializeField] private List<CharacterPortraitSlot> extraPortraits = new List<CharacterPortraitSlot>();

    [Header("Portrait UI")]
    [SerializeField] private Image cinematicPortraitImage;
    [SerializeField] private RectTransform cinematicPortraitRect;
    [SerializeField] private Image portraitDarkImage;
    [SerializeField] private float targetDarkAlpha = 0.65f;
    [SerializeField] private float portraitSlideDistance = 28f;
    [SerializeField] private float portraitAnimDuration = 0.18f;
    [SerializeField] private float portraitDarkFadeDuration = 0.18f;
    [SerializeField] private AnimationCurve portraitSlideCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [SerializeField] private AnimationCurve portraitDarkCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Portrait Shadow")]
    [SerializeField] private Shadow portraitShadow;
    [SerializeField] private Vector2 targetShadowDistance = new Vector2(-14f, -14f);
    [SerializeField] private float shadowAnimDuration = 0.14f;
    [SerializeField] private AnimationCurve shadowCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Continue Prompt")]
    [SerializeField] private GameObject cinematicContinuePrompt;
    [SerializeField] private RectTransform continuePromptRect;
    [SerializeField] private float promptBobDistanceX = 8f;
    [SerializeField] private float promptBobSpeed = 3.2f;
    [SerializeField] private AnimationCurve promptBobCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    // kept hidden so scene fields remain compatible while choices stay unused
    [HideInInspector] [SerializeField] private GameObject choiceContainer;
    [HideInInspector] [SerializeField] private Button[] choiceButtons;
    [HideInInspector] [SerializeField] private TMP_Text[] choiceButtonTexts;
    [HideInInspector] [SerializeField] private float choiceSlideDistanceX = 60f;
    [HideInInspector] [SerializeField] private float choiceAnimDuration = 0.22f;
    [HideInInspector] [SerializeField] private float choiceStaggerDelay = 0.08f;
    [HideInInspector] [SerializeField] private AnimationCurve choiceEntranceCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("HUD Elements to Hide")]
    [SerializeField] private List<GameObject> hudElementsToHide = new List<GameObject>();

    [Header("Player Lock Event")]
    public UnityEvent<bool> onDialogueStateChanged = new UnityEvent<bool>();

    [SerializeField] private bool pointerInputHandledByButtons;

    private List<DialogueLine> currentLines = new List<DialogueLine>();
    private int currentLineIndex = 0;
    private bool isDialogueRunning = false;
    private bool isDialogueClosing = false;
    private int dialogueStartedFrame = -1;
    private int lastAdvanceFrame = -1;
    private bool isTyping = false;
    private bool isRunningCutsceneEvent = false;
    private bool isSkipping = false;
    private bool activeEventsWaitForExit = false;
    private Action onCompleteCallback;
    private string customSkipSummary = null;

    private Coroutine lineSequenceRoutine;
    private Coroutine typingRoutine;
    private Coroutine entryRoutine;
    private Coroutine portraitAnimRoutine;
    private Coroutine portraitBlinkRoutine;
    private Coroutine promptBobRoutine;
    private Coroutine boxMorphRoutine;
    private readonly List<Coroutine> parallelEventRoutines = new List<Coroutine>();
    private readonly Dictionary<string, GameObject> cutsceneActors = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Sprite[]> portraitBlinkCache = new Dictionary<string, Sprite[]>(StringComparer.OrdinalIgnoreCase);
    private Sprite[] activeBlinkFrames;

    private RectTransform portraitContainerRect;
    private CanvasGroup portraitContainerGroup;
    private Image portraitPixelShadowImage;
    private RectTransform portraitPixelShadowRect;
    private Image portraitEyesImage;
    private Image portraitMouthImage;
    private GameObject skipButtonObject;
    private RectTransform nameTextRect;
    private RectTransform sentenceTextRect;

    private Sprite lastDisplayedPortrait = null;
    private bool currentCharacterMode = false;
    private bool isBoxVisible = false;
    private float currentBoxLeftInset = 0f;
    private bool cameraWasOverridden = false;

    private Vector2 cinematicRestingPos;
    private Vector2 dialogueBoxBaseOffsetMin;
    private Vector2 dialogueBoxBaseOffsetMax;
    private Vector2 portraitRestingPos;
    private Vector2 promptRestingPos;
    private Vector2 nameBasePos;
    private Vector2 sentenceBaseOffsetMin;
    private Vector2 sentenceBaseOffsetMax;
    private bool hasSavedPositions = false;
    private bool uiPrepared = false;
    private Rect lastSafeArea = Rect.zero;
    private Vector2Int lastScreenSize = Vector2Int.zero;

    public bool IsDialogueRunning => isDialogueRunning || isDialogueClosing || isSkipping;
    public bool IsCutsceneEventRunning => isRunningCutsceneEvent;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        PrepareUI();
        SaveRestingPositions();
    }

    private void PrepareUI()
    {
        if (uiPrepared) return;
        uiPrepared = true;

        if (choiceContainer != null) choiceContainer.SetActive(false);

        if (dialogueBoxRect != null)
        {
            var boxImg = dialogueBoxRect.GetComponent<Image>();
            if (boxImg != null)
            {
                if (boxImg.sprite == null)
                    boxImg.sprite = Resources.Load<Sprite>("PixelHUD/hud_dialogue_box");
                boxImg.type = Image.Type.Sliced;
                boxImg.pixelsPerUnitMultiplier = 0.25f;
            }
        }

        // build frameless bottom left persona style portrait slot when missing in scene
        if (cinematicRootRect != null && portraitContainerRect == null)
        {
            Transform existing = cinematicRootRect.Find("PortraitFrame");
            if (existing != null)
            {
                portraitContainerRect = existing as RectTransform;
                portraitContainerGroup = existing.GetComponent<CanvasGroup>();
                var strayFrameImg = existing.GetComponent<Image>();
                if (strayFrameImg != null) strayFrameImg.enabled = false;
            }
            else
            {
                var frameGo = new GameObject("PortraitFrame", typeof(RectTransform), typeof(CanvasGroup));
                frameGo.transform.SetParent(cinematicRootRect, false);
                frameGo.transform.SetAsLastSibling();
                portraitContainerRect = frameGo.GetComponent<RectTransform>();
                portraitContainerGroup = frameGo.GetComponent<CanvasGroup>();

                var portGo = new GameObject("PortraitImage", typeof(RectTransform), typeof(Image));
                portGo.transform.SetParent(portraitContainerRect, false);
                cinematicPortraitRect = portGo.GetComponent<RectTransform>();
                cinematicPortraitRect.anchorMin = Vector2.zero;
                cinematicPortraitRect.anchorMax = Vector2.one;
                cinematicPortraitRect.offsetMin = Vector2.zero;
                cinematicPortraitRect.offsetMax = Vector2.zero;

                cinematicPortraitImage = portGo.GetComponent<Image>();
                cinematicPortraitImage.preserveAspect = true;
                cinematicPortraitImage.raycastTarget = false;
            }

            // disable unity blurry shadow and build crisp dark grey pixel silhouette behind portrait
            if (portraitShadow != null) portraitShadow.enabled = false;
            EnsurePortraitPixelShadow();
            EnsurePortraitFaceOverlays();

            if (portraitContainerGroup == null)
                portraitContainerGroup = portraitContainerRect.gameObject.AddComponent<CanvasGroup>();

            portraitContainerRect.anchorMin = new Vector2(0f, 0f);
            portraitContainerRect.anchorMax = new Vector2(0f, 0f);
            portraitContainerRect.pivot = new Vector2(0f, 0f);
            portraitContainerRect.sizeDelta = new Vector2(260f, 260f);
            portraitContainerRect.anchoredPosition = Vector2.zero;
            portraitContainerGroup.alpha = 0f;
            portraitContainerGroup.blocksRaycasts = false;
            portraitContainerGroup.interactable = false;
            portraitContainerRect.gameObject.SetActive(false);
        }

        // replace any text continue prompt with the bobbing pixel continue arrow
        if (cinematicContinuePrompt != null)
        {
            var oldTmp = cinematicContinuePrompt.GetComponent<TMP_Text>();
            if (oldTmp != null)
            {
                oldTmp.text = "";
                oldTmp.enabled = false;
            }

            Image arrowImg = cinematicContinuePrompt.GetComponent<Image>();
            if (arrowImg == null)
            {
                Transform childArrow = cinematicContinuePrompt.transform.Find("ArrowIcon");
                if (childArrow != null) arrowImg = childArrow.GetComponent<Image>();
                if (arrowImg == null)
                {
                    var ago = new GameObject("ArrowIcon", typeof(RectTransform), typeof(Image));
                    ago.transform.SetParent(cinematicContinuePrompt.transform, false);
                    var art = ago.GetComponent<RectTransform>();
                    art.anchorMin = new Vector2(1f, 0f);
                    art.anchorMax = new Vector2(1f, 0f);
                    art.pivot = new Vector2(1f, 0f);
                    art.anchoredPosition = Vector2.zero;
                    art.sizeDelta = new Vector2(36f, 36f);
                    arrowImg = ago.GetComponent<Image>();
                }
            }

            if (continueArrowSprite == null)
                continueArrowSprite = Resources.Load<Sprite>("PixelHUD/hud_continue_arrow");
            if (continueArrowSprite == null && arrowImg != null && arrowImg.sprite != null)
                continueArrowSprite = arrowImg.sprite;
            if (continueArrowSprite == null)
                continueArrowSprite = BuildFallbackContinueArrow();

            if (arrowImg != null)
            {
                if (continueArrowSprite != null) arrowImg.sprite = continueArrowSprite;
                arrowImg.type = Image.Type.Simple;
                arrowImg.preserveAspect = true;
                arrowImg.color = Color.white;
                arrowImg.raycastTarget = false;
            }

            if (continuePromptRect != null)
            {
                continuePromptRect.anchorMin = new Vector2(1f, 0f);
                continuePromptRect.anchorMax = new Vector2(1f, 0f);
                continuePromptRect.pivot = new Vector2(1f, 0f);
                continuePromptRect.anchoredPosition = new Vector2(-34f, 22f);
                continuePromptRect.sizeDelta = new Vector2(36f, 36f);
            }
        }

        if (cinematicNameText != null)
            nameTextRect = cinematicNameText.rectTransform;

        if (cinematicSentenceText != null)
        {
            sentenceTextRect = cinematicSentenceText.rectTransform;
            cinematicSentenceText.enableAutoSizing = true;
            cinematicSentenceText.fontSizeMin = 24f;
            cinematicSentenceText.fontSizeMax = 34f;
        }
    }

    private static Sprite BuildFallbackContinueArrow()
    {
        Texture2D tex = new Texture2D(14, 10, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color gold = new Color32(245, 192, 74, 255);
        Color dark = new Color32(20, 27, 46, 255);
        for (int y = 0; y < 10; y++)
        {
            for (int x = 0; x < 14; x++)
            {
                tex.SetPixel(x, y, clear);
            }
        }
        for (int row = 0; row < 7; row++)
        {
            int inset = row;
            int minX = inset;
            int maxX = 13 - inset;
            int py = 9 - row;
            for (int x = minX; x <= maxX; x++)
            {
                bool edge = (row == 0 || x == minX || x == maxX);
                tex.SetPixel(x, py, edge ? dark : gold);
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, 14, 10), new Vector2(0.5f, 0.5f), 16f);
    }

    private void SaveRestingPositions()
    {
        if (hasSavedPositions) return;

        ApplyResponsiveBounds(force: true);

        if (cinematicRootRect != null) cinematicRestingPos = cinematicRootRect.anchoredPosition;
        if (dialogueBoxRect != null)
        {
            dialogueBoxBaseOffsetMin = dialogueBoxRect.offsetMin;
            dialogueBoxBaseOffsetMax = dialogueBoxRect.offsetMax;
        }
        if (cinematicPortraitRect != null) portraitRestingPos = cinematicPortraitRect.anchoredPosition;
        if (continuePromptRect != null) promptRestingPos = continuePromptRect.anchoredPosition;
        if (nameTextRect != null) nameBasePos = nameTextRect.anchoredPosition;
        if (sentenceTextRect != null)
        {
            sentenceBaseOffsetMin = sentenceTextRect.offsetMin;
            sentenceBaseOffsetMax = sentenceTextRect.offsetMax;
        }

        hasSavedPositions = true;
    }

    private void ApplyResponsiveBounds(bool force = false)
    {
        if (cinematicRootRect == null) return;
        Rect safe = Screen.safeArea;
        Vector2Int scr = new Vector2Int(Screen.width, Screen.height);
        if (!force && safe == lastSafeArea && scr == lastScreenSize) return;
        lastSafeArea = safe;
        lastScreenSize = scr;

        float refW = 1920f;
        float refH = 1080f;
        float sw = Mathf.Max(1f, Screen.width);
        float sh = Mathf.Max(1f, Screen.height);
        float scaleX = refW / sw;
        float scaleY = refH / sh;

        float leftSafe = safe.xMin * scaleX;
        float rightSafe = (sw - safe.xMax) * scaleX;
        float bottomSafe = safe.yMin * scaleY;

        float sidePad = Mathf.Max(42f, Mathf.Max(leftSafe, rightSafe) + 24f);
        float bottomY = Mathf.Max(22f, bottomSafe + 14f);
        float boxHeight = (sw <= 800f || sh <= 450f) ? 248f : 264f;

        cinematicRootRect.anchorMin = new Vector2(0f, 0f);
        cinematicRootRect.anchorMax = new Vector2(1f, 0f);
        cinematicRootRect.pivot = new Vector2(0.5f, 0f);
        cinematicRootRect.anchoredPosition = new Vector2(0f, bottomY);
        cinematicRootRect.sizeDelta = new Vector2(-sidePad * 2f, boxHeight);
        cinematicRestingPos = cinematicRootRect.anchoredPosition;

        // make portrait large frameless and flush to bottom left of screen with zero gap underneath
        if (portraitContainerRect != null)
        {
            float pSize = (sw <= 800f || sh <= 450f) ? 430f : 490f;
            portraitContainerRect.anchorMin = new Vector2(0f, 0f);
            portraitContainerRect.anchorMax = new Vector2(0f, 0f);
            portraitContainerRect.pivot = new Vector2(0f, 0f);
            portraitContainerRect.sizeDelta = new Vector2(pSize, pSize);
            portraitContainerRect.anchoredPosition = new Vector2(-sidePad + leftSafe + 6f, -bottomY);
            if (cinematicPortraitImage != null)
            {
                cinematicPortraitImage.preserveAspect = true;
                cinematicPortraitImage.type = Image.Type.Simple;
            }
        }
    }

    private void EnsurePortraitPixelShadow()
    {
        if (portraitContainerRect == null || portraitPixelShadowImage != null) return;
        Transform existing = portraitContainerRect.Find("PortraitPixelShadow");
        if (existing != null)
        {
            portraitPixelShadowImage = existing.GetComponent<Image>();
        }
        else
        {
            var shGo = new GameObject("PortraitPixelShadow", typeof(RectTransform), typeof(Image));
            shGo.transform.SetParent(portraitContainerRect, false);
            shGo.transform.SetAsFirstSibling();
            var srt = shGo.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = new Vector2(-14f, -10f);
            srt.offsetMax = new Vector2(-14f, -10f);
            portraitPixelShadowImage = shGo.GetComponent<Image>();
        }

        if (portraitPixelShadowImage != null)
        {
            // visible dark grey silhouette so it stands out over dark walls and bars
            portraitPixelShadowRect = portraitPixelShadowImage.rectTransform;
            portraitPixelShadowImage.color = new Color32(72, 82, 108, 225);
            portraitPixelShadowImage.preserveAspect = true;
            portraitPixelShadowImage.type = Image.Type.Simple;
            portraitPixelShadowImage.raycastTarget = false;
            portraitPixelShadowImage.gameObject.SetActive(false);
        }
    }

    private void SyncPortraitSprite(Sprite sp)
    {
        if (cinematicPortraitImage != null)
            cinematicPortraitImage.sprite = sp;
        if (portraitPixelShadowImage != null)
        {
            portraitPixelShadowImage.sprite = sp;
            portraitPixelShadowImage.gameObject.SetActive(sp != null);
        }
    }

    private void HideBoxForCutsceneEvent()
    {
        // hide box and portrait and clear old text while cutscene events run
        if (entryRoutine != null) { StopCoroutine(entryRoutine); entryRoutine = null; }
        if (boxMorphRoutine != null) { StopCoroutine(boxMorphRoutine); boxMorphRoutine = null; }
        if (portraitBlinkRoutine != null) { StopCoroutine(portraitBlinkRoutine); portraitBlinkRoutine = null; }
        activeBlinkFrames = null;
        lastDisplayedPortrait = null;
        isBoxVisible = false;

        if (cinematicSentenceText != null) cinematicSentenceText.text = "";
        if (cinematicNameText != null) cinematicNameText.text = "";
        if (cinematicRoot != null) cinematicRoot.SetActive(false);
        if (portraitContainerRect != null) portraitContainerRect.gameObject.SetActive(false);
        if (portraitPixelShadowImage != null) portraitPixelShadowImage.gameObject.SetActive(false);
        SetContinuePromptActive(false);
    }

    private void Start()
    {
        HideAllDialogueUI();
    }

    private void HideAllDialogueUI()
    {
        if (portraitBlinkRoutine != null)
        {
            StopCoroutine(portraitBlinkRoutine);
            portraitBlinkRoutine = null;
        }
        activeBlinkFrames = null;
        isBoxVisible = false;
        if (cinematicSentenceText != null) cinematicSentenceText.text = "";
        if (cinematicNameText != null) cinematicNameText.text = "";
        if (cinematicRoot != null) cinematicRoot.SetActive(false);
        if (portraitContainerRect != null) portraitContainerRect.gameObject.SetActive(false);
        if (cinematicPortraitImage != null) cinematicPortraitImage.gameObject.SetActive(false);
        if (portraitPixelShadowImage != null) portraitPixelShadowImage.gameObject.SetActive(false);
        if (portraitDarkImage != null) portraitDarkImage.gameObject.SetActive(false);
        if (choiceContainer != null) choiceContainer.SetActive(false);
        if (portraitShadow != null) portraitShadow.effectDistance = Vector2.zero;
        SetContinuePromptActive(false);
        SetSkipButtonVisible(false);
    }

    private void Update()
    {
        if (isDialogueRunning)
            ApplyResponsiveBounds(force: false);

        // ignore advance input while skip confirmation popup is open or timed cutscene event runs
        if (!isDialogueRunning || isRunningCutsceneEvent || OHPopup.IsOpen) return;

        bool advancePressed = false;
        if (Keyboard.current != null)
        {
            advancePressed = !TypingGuard.IsTyping && (
                Keyboard.current.eKey.wasPressedThisFrame ||
                Keyboard.current.fKey.wasPressedThisFrame ||
                Keyboard.current.spaceKey.wasPressedThisFrame);
        }

        if (!advancePressed && !pointerInputHandledByButtons && Mouse.current != null)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame && !IsPointerOverSkipButton(Mouse.current.position.ReadValue()))
                advancePressed = true;
        }

        if (!advancePressed && !pointerInputHandledByButtons && Touchscreen.current != null)
        {
            if (Touchscreen.current.primaryTouch.press.wasPressedThisFrame && !IsPointerOverSkipButton(Touchscreen.current.position.ReadValue()))
                advancePressed = true;
        }

        if (advancePressed)
            AdvanceDialogue();
    }

    public void AdvanceDialogue()
    {
        if (!isDialogueRunning || isRunningCutsceneEvent
            || Time.frameCount == dialogueStartedFrame || Time.frameCount == lastAdvanceFrame)
            return;

        lastAdvanceFrame = Time.frameCount;
        if (isTyping)
            CompleteSentenceInstantly();
        else
            AdvanceToNextLine();
    }

    public void StartDialogue(List<DialogueLine> lines, Action onComplete = null, string skipSummary = null)
    {
        if (IsDialogueRunning || lines == null || lines.Count == 0) return;

        PrepareUI();
        SaveRestingPositions();
        ApplyResponsiveBounds(force: true);

        isDialogueRunning = true;
        isRunningCutsceneEvent = false;
        isSkipping = false;
        dialogueStartedFrame = Time.frameCount;
        currentLines = lines;
        currentLineIndex = 0;
        onCompleteCallback = onComplete;
        customSkipSummary = skipSummary;
        lastDisplayedPortrait = null;
        currentCharacterMode = false;
        currentBoxLeftInset = 0f;
        cameraWasOverridden = false;

        if (dialogueBoxRect != null)
        {
            dialogueBoxRect.offsetMin = dialogueBoxBaseOffsetMin;
            dialogueBoxRect.offsetMax = dialogueBoxBaseOffsetMax;
        }

        onDialogueStateChanged?.Invoke(true);
        SetHUDVisibility(false);
        EnsureSkipButton();
        SetSkipButtonVisible(true);

        if (choiceContainer != null) choiceContainer.SetActive(false);
        // keep box hidden until before line cutscene events finish and first line starts
        HideBoxForCutsceneEvent();
        DisplayLine(currentLineIndex);
    }

    public void RegisterCutsceneActor(string actorName, GameObject actor)
    {
        if (string.IsNullOrEmpty(actorName) || actor == null) return;
        cutsceneActors[actorName] = actor;
    }

    public void UnregisterCutsceneActor(string actorName)
    {
        if (string.IsNullOrEmpty(actorName)) return;
        cutsceneActors.Remove(actorName);
    }

    public Sprite ResolvePortrait(string speakerName, string expression = "neutral")
    {
        if (string.IsNullOrWhiteSpace(speakerName)) return null;
        string s = speakerName.Trim().ToLowerInvariant();
        if (s == "narrator") return null;

        string exp = string.IsNullOrWhiteSpace(expression) ? "neutral" : expression.Trim().ToLowerInvariant();

        // check custom character portrait slots first
        for (int i = 0; i < extraPortraits.Count; i++)
        {
            var slot = extraPortraits[i];
            if (slot == null || string.IsNullOrEmpty(slot.speakerKey)) continue;
            if (s.Contains(slot.speakerKey.ToLowerInvariant()))
                return PickExpression(slot.neutral, slot.convinced, slot.sus, slot.thinking, exp);
        }

        // mr tan uses his four expression portraits
        if (s.Contains("mr. tan") || s.Contains("mr tan") || s == "tan")
            return PickExpression(mrTanNeutral, mrTanConvinced, mrTanSus, mrTanThinking, exp);

        // female placeholder for pixel
        if (s == "pixel" || s.StartsWith("pixel ") || s.Contains("harness"))
            return placeholderFemale != null ? placeholderFemale : placeholderMale;

        // male placeholder default only for the named main characters
        if (s == "nimbus" || s.StartsWith("nimbus ") ||
            s == "ray" || s.StartsWith("ray ") || s.Contains("server admin") ||
            s == "archie" || s.StartsWith("archie ") || s.Contains("file transfer") ||
            s.Contains("network technician") || s.Contains("wire game") ||
            s == "byte" || s.StartsWith("byte ") || s.Contains("ai assistant"))
            return placeholderMale != null ? placeholderMale : mrTanNeutral;

        // return null for hall of fame students and other npcs so they use full width dialogue box
        return null;
    }

    private static Sprite PickExpression(Sprite neutral, Sprite convinced, Sprite sus, Sprite thinking, string exp)
    {
        if (exp.Contains("convinced") || exp.Contains("happy") || exp.Contains("smile"))
            return convinced != null ? convinced : neutral;
        if (exp.Contains("sus") || exp.Contains("stern") || exp.Contains("angry") || exp.Contains("warn"))
            return sus != null ? sus : neutral;
        if (exp.Contains("think") || exp.Contains("hmm") || exp.Contains("curious"))
            return thinking != null ? thinking : neutral;
        return neutral != null ? neutral : (thinking ?? sus ?? convinced);
    }

    private void DisplayLine(int index)
    {
        if (index < 0 || index >= currentLines.Count)
        {
            EndDialogue();
            return;
        }

        if (lineSequenceRoutine != null) StopCoroutine(lineSequenceRoutine);
        if (typingRoutine != null) StopCoroutine(typingRoutine);
        lineSequenceRoutine = StartCoroutine(RunLineSequence(currentLines[index]));
    }

    private IEnumerator RunLineSequence(DialogueLine line)
    {
        SetContinuePromptActive(false);

        // hide dialogue box and clear text while before line cutscene events run
        if (HasEventsForTiming(line, CutsceneEventTiming.BeforeLine))
        {
            HideBoxForCutsceneEvent();
            yield return RunEventsForTiming(line, CutsceneEventTiming.BeforeLine);
        }

        if (!isDialogueRunning) yield break;

        // map speaker to three frame blinking portrait files in resources
        Sprite[] blinkFrames = ResolveBlinkingFrames(line.speakerName);
        Sprite resolvedPortrait = line.speakerPortrait != null
            ? line.speakerPortrait
            : (blinkFrames != null && blinkFrames.Length > 0 && blinkFrames[0] != null
                ? blinkFrames[0]
                : ResolvePortrait(line.speakerName, line.expression));

        bool wantsCharacterMode = resolvedPortrait != null && line.displayMode != DialogueDisplayMode.Narrator;

        if (!wantsCharacterMode)
        {
            resolvedPortrait = null;
            blinkFrames = null;
        }

        bool isNarratorName = string.IsNullOrWhiteSpace(line.speakerName)
            || line.speakerName.Trim().Equals("Narrator", StringComparison.OrdinalIgnoreCase);

        if (cinematicNameText != null)
        {
            cinematicNameText.gameObject.SetActive(!isNarratorName);
            cinematicNameText.text = isNarratorName ? "" : line.speakerName;
        }

        UpdateSentenceLayoutForSpeaker(isNarratorName);

        bool openingFresh = !isBoxVisible;
        if (openingFresh)
        {
            // pre size box to portrait width immediately when first line has a character portrait
            float leftShift = portraitContainerRect != null
                ? Mathf.Max(0f, portraitContainerRect.anchoredPosition.x + portraitContainerRect.sizeDelta.x + 18f)
                : 0f;
            float startInset = wantsCharacterMode ? leftShift : 0f;
            currentCharacterMode = wantsCharacterMode;
            currentBoxLeftInset = startInset;
            if (dialogueBoxRect != null)
                dialogueBoxRect.offsetMin = new Vector2(dialogueBoxBaseOffsetMin.x + startInset, dialogueBoxBaseOffsetMin.y);

            if (portraitContainerRect != null)
            {
                portraitContainerRect.gameObject.SetActive(wantsCharacterMode);
                if (portraitContainerGroup != null) portraitContainerGroup.alpha = wantsCharacterMode ? 1f : 0f;
            }

            if (cinematicRoot != null) cinematicRoot.SetActive(true);
            if (cinematicCanvasGroup != null) cinematicCanvasGroup.alpha = 1f;
            isBoxVisible = true;

            UpdateCinematicPortrait(wantsCharacterMode ? resolvedPortrait : null, wantsCharacterMode ? blinkFrames : null, animateStandalone: false);

            if (entryRoutine != null) StopCoroutine(entryRoutine);
            entryRoutine = StartCoroutine(AnimateDialogueBoxEnter());
        }
        else
        {
            ApplyVisualModeTransition(wantsCharacterMode, resolvedPortrait, blinkFrames);
        }

        typingRoutine = StartCoroutine(TypeSentenceRoutine(line));
        yield return typingRoutine;
    }

    private void UpdateSentenceLayoutForSpeaker(bool narratorNoHeader)
    {
        if (sentenceTextRect == null) return;
        if (narratorNoHeader)
        {
            sentenceTextRect.offsetMin = new Vector2(sentenceBaseOffsetMin.x, sentenceBaseOffsetMin.y);
            sentenceTextRect.offsetMax = new Vector2(sentenceBaseOffsetMax.x, -30f);
        }
        else
        {
            sentenceTextRect.offsetMin = sentenceBaseOffsetMin;
            sentenceTextRect.offsetMax = sentenceBaseOffsetMax;
        }
    }

    private Sprite[] ResolveBlinkingFrames(string speakerName)
    {
        if (string.IsNullOrWhiteSpace(speakerName)) return null;
        string raw = speakerName.Trim();
        string s = raw.ToLowerInvariant();
        if (s == "narrator" || s == "system") return null;

        string key = null;
        // distinguish all caps WEI LI ai bot from Wei Li server admin student
        if (raw == "WEI LI" || s == "byte" || s.StartsWith("byte ") || s.Contains("ai assistant")) key = "byte";
        else if (s == "wei li" || s.StartsWith("wei li ") || s == "ray" || s.StartsWith("ray ") || s.Contains("server admin")) key = "ray";
        else if (s == "bez" || s.StartsWith("bez ") || s == "nimbus" || s.StartsWith("nimbus ")) key = "nimbus";
        else if (s.Contains("mr. tan") || s.Contains("mr tan") || s == "tan") key = "mr_tan";
        else if (s == "denni" || s.StartsWith("denni ") || s == "archie" || s.StartsWith("archie ") || s.Contains("file transfer") || s.Contains("vpc firewall")) key = "file_transfer";
        else if (s == "ada" || s.StartsWith("ada ") || s.Contains("course advisor") || s.Contains("network technician") || s.Contains("wire game")) key = "wire_game_girl";
        else if (s == "pixel" || s.StartsWith("pixel ") || s.Contains("harness")) key = "harness_game_girl";

        if (string.IsNullOrEmpty(key)) return null;

        if (portraitBlinkCache.TryGetValue(key, out Sprite[] cached))
            return cached;

        // prefer layered base eyes and mouth sprites so blinking and talking run together
        Sprite lBase = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_base");
        Sprite lEye0 = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_eyes_0");
        Sprite lEye1 = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_eyes_1");
        Sprite lEye2 = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_eyes_2");
        Sprite lMouth0 = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_mouth_0");
        Sprite lMouth1 = Resources.Load<Sprite>("DialoguePortraits/Layered/" + key + "_mouth_1");
        if (lBase != null && lEye0 != null && lMouth0 != null)
        {
            Sprite[] layered = new Sprite[]
            {
                lBase,
                lEye0,
                lEye1 != null ? lEye1 : lEye0,
                lEye2 != null ? lEye2 : lEye0,
                lMouth0,
                lMouth1 != null ? lMouth1 : lMouth0
            };
            portraitBlinkCache[key] = layered;
            return layered;
        }

        Sprite f0 = Resources.Load<Sprite>("DialoguePortraits/" + key + "_0");
        Sprite f1 = Resources.Load<Sprite>("DialoguePortraits/" + key + "_1");
        Sprite f2 = Resources.Load<Sprite>("DialoguePortraits/" + key + "_2");
        Sprite fTalk = Resources.Load<Sprite>("DialoguePortraits/" + key + "_talk");
        if (f0 == null)
        {
            portraitBlinkCache[key] = null;
            return null;
        }

        Sprite[] frames = new Sprite[] { f0, f1 != null ? f1 : f0, f2 != null ? f2 : f0, fTalk != null ? fTalk : f0 };
        portraitBlinkCache[key] = frames;
        return frames;
    }

    private void EnsurePortraitFaceOverlays()
    {
        if (cinematicPortraitImage == null) return;
        if (portraitEyesImage == null)
        {
            Transform existing = cinematicPortraitImage.transform.Find("PortraitEyesOverlay");
            if (existing != null) portraitEyesImage = existing.GetComponent<Image>();
            else
            {
                var go = new GameObject("PortraitEyesOverlay", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(cinematicPortraitImage.transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                portraitEyesImage = go.GetComponent<Image>();
                portraitEyesImage.preserveAspect = true;
                portraitEyesImage.raycastTarget = false;
            }
        }
        if (portraitMouthImage == null)
        {
            Transform existing = cinematicPortraitImage.transform.Find("PortraitMouthOverlay");
            if (existing != null) portraitMouthImage = existing.GetComponent<Image>();
            else
            {
                var go = new GameObject("PortraitMouthOverlay", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(cinematicPortraitImage.transform, false);
                var rt = go.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                portraitMouthImage = go.GetComponent<Image>();
                portraitMouthImage.preserveAspect = true;
                portraitMouthImage.raycastTarget = false;
            }
        }
    }

    private bool IsLayeredPortrait => activeBlinkFrames != null && activeBlinkFrames.Length == 6;

    private void SyncLayeredOverlays(Sprite eyes, Sprite mouth)
    {
        EnsurePortraitFaceOverlays();
        bool on = IsLayeredPortrait && cinematicPortraitImage != null && cinematicPortraitImage.sprite != null;
        if (portraitEyesImage != null)
        {
            portraitEyesImage.enabled = on && eyes != null;
            if (on && eyes != null) portraitEyesImage.sprite = eyes;
        }
        if (portraitMouthImage != null)
        {
            portraitMouthImage.enabled = on && mouth != null;
            if (on && mouth != null) portraitMouthImage.sprite = mouth;
        }
    }

    private void ApplyVisualModeTransition(bool characterMode, Sprite portraitSprite, Sprite[] blinkFrames)
    {
        float leftShift = portraitContainerRect != null
            ? Mathf.Max(0f, portraitContainerRect.anchoredPosition.x + portraitContainerRect.sizeDelta.x + 18f)
            : 0f;
        float targetInset = characterMode ? leftShift : 0f;

        if (characterMode != currentCharacterMode || !Mathf.Approximately(currentBoxLeftInset, targetInset))
        {
            currentCharacterMode = characterMode;
            if (boxMorphRoutine != null) StopCoroutine(boxMorphRoutine);
            boxMorphRoutine = StartCoroutine(MorphDialogueBoxRoutine(targetInset, characterMode));
        }

        UpdateCinematicPortrait(characterMode ? portraitSprite : null, characterMode ? blinkFrames : null);
    }

    private IEnumerator MorphDialogueBoxRoutine(float targetInset, bool showFrame)
    {
        float startInset = currentBoxLeftInset;
        float startAlpha = portraitContainerGroup != null ? portraitContainerGroup.alpha : 0f;
        float endAlpha = showFrame ? 1f : 0f;

        if (showFrame && portraitContainerRect != null)
            portraitContainerRect.gameObject.SetActive(true);

        float dur = 0.18f;
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float ease = Mathf.SmoothStep(0f, 1f, t);
            currentBoxLeftInset = Mathf.Lerp(startInset, targetInset, ease);

            if (dialogueBoxRect != null)
                dialogueBoxRect.offsetMin = new Vector2(dialogueBoxBaseOffsetMin.x + currentBoxLeftInset, dialogueBoxBaseOffsetMin.y);

            if (portraitContainerGroup != null)
                portraitContainerGroup.alpha = Mathf.Lerp(startAlpha, endAlpha, ease);

            yield return null;
        }

        currentBoxLeftInset = targetInset;
        if (dialogueBoxRect != null)
            dialogueBoxRect.offsetMin = new Vector2(dialogueBoxBaseOffsetMin.x + targetInset, dialogueBoxBaseOffsetMin.y);

        if (portraitContainerGroup != null)
            portraitContainerGroup.alpha = endAlpha;

        if (!showFrame && portraitContainerRect != null)
            portraitContainerRect.gameObject.SetActive(false);

        boxMorphRoutine = null;
    }

    private IEnumerator AnimateDialogueBoxEnter()
    {
        RectTransform targetRect = cinematicRootRect;
        if (targetRect == null) yield break;

        Vector2 startPos = cinematicRestingPos + new Vector2(0f, -cinematicSlideOffsetY);
        Vector2 targetPos = cinematicRestingPos;

        targetRect.anchoredPosition = startPos;
        float elapsed = 0f;

        while (elapsed < cinematicTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = cinematicSlideCurve.Evaluate(Mathf.Clamp01(elapsed / cinematicTransitionDuration));
            targetRect.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, progress);
            yield return null;
        }

        targetRect.anchoredPosition = targetPos;
    }

    private IEnumerator AnimateCinematicExit(Action onFinished)
    {
        if (cinematicRootRect == null)
        {
            onFinished?.Invoke();
            yield break;
        }

        Vector2 startPos = cinematicRestingPos;
        Vector2 targetPos = cinematicRestingPos + new Vector2(0f, -cinematicSlideOffsetY);

        float elapsed = 0f;
        while (elapsed < cinematicTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = cinematicSlideCurve.Evaluate(Mathf.Clamp01(elapsed / cinematicTransitionDuration));

            cinematicRootRect.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, progress);
            if (cinematicCanvasGroup != null) cinematicCanvasGroup.alpha = Mathf.Lerp(1f, 0f, progress);

            yield return null;
        }

        cinematicRootRect.anchoredPosition = cinematicRestingPos;
        if (dialogueBoxRect != null)
        {
            dialogueBoxRect.offsetMin = dialogueBoxBaseOffsetMin;
            dialogueBoxRect.offsetMax = dialogueBoxBaseOffsetMax;
        }
        if (cinematicCanvasGroup != null) cinematicCanvasGroup.alpha = 0f;

        onFinished?.Invoke();
    }

    private void UpdateCinematicPortrait(Sprite newPortrait, Sprite[] blinkFrames = null, bool animateStandalone = true)
    {
        if (cinematicPortraitImage == null) return;
        EnsurePortraitPixelShadow();

        if (portraitBlinkRoutine != null)
        {
            StopCoroutine(portraitBlinkRoutine);
            portraitBlinkRoutine = null;
        }
        activeBlinkFrames = blinkFrames;

        if (newPortrait == null)
        {
            cinematicPortraitImage.gameObject.SetActive(false);
            if (portraitPixelShadowImage != null) portraitPixelShadowImage.gameObject.SetActive(false);
            if (portraitDarkImage != null) portraitDarkImage.gameObject.SetActive(false);
            lastDisplayedPortrait = null;
            return;
        }

        cinematicPortraitImage.gameObject.SetActive(true);
        cinematicPortraitImage.preserveAspect = true;
        Color solid = cinematicPortraitImage.color;
        solid.a = 1f;
        cinematicPortraitImage.color = solid;

        if (newPortrait != lastDisplayedPortrait)
        {
            SyncPortraitSprite(newPortrait);
            lastDisplayedPortrait = newPortrait;

            if (portraitAnimRoutine != null) StopCoroutine(portraitAnimRoutine);
            if (animateStandalone)
            {
                portraitAnimRoutine = StartCoroutine(AnimatePortraitChangeAndShadow());
            }
            else
            {
                if (cinematicPortraitRect != null) cinematicPortraitRect.anchoredPosition = portraitRestingPos;
                if (portraitPixelShadowRect != null)
                {
                    portraitPixelShadowRect.offsetMin = new Vector2(-14f, -10f);
                    portraitPixelShadowRect.offsetMax = new Vector2(-14f, -10f);
                }
            }
        }
        else
        {
            SyncPortraitSprite(newPortrait);
        }

        if (IsLayeredPortrait)
        {
            SyncLayeredOverlays(activeBlinkFrames[1], activeBlinkFrames[4]);
            ResumeIdlePortraitBlink();
        }
        else
        {
            SyncLayeredOverlays(null, null);
            if (!isTyping) ResumeIdlePortraitBlink();
        }
    }

    private void PausePortraitBlink()
    {
        // layered portraits blink independently while talking so never pause their blink loop during typing
        if (IsLayeredPortrait && isDialogueRunning) return;
        if (portraitBlinkRoutine != null)
        {
            StopCoroutine(portraitBlinkRoutine);
            portraitBlinkRoutine = null;
        }
    }

    private void ResumeIdlePortraitBlink()
    {
        if (IsLayeredPortrait)
        {
            SyncLayeredOverlays(activeBlinkFrames[1], activeBlinkFrames[4]);
            if (portraitBlinkRoutine == null && isDialogueRunning && cinematicPortraitImage != null && cinematicPortraitImage.gameObject.activeInHierarchy)
                portraitBlinkRoutine = StartCoroutine(BlinkPortraitRoutine());
            return;
        }

        if (portraitBlinkRoutine != null) { StopCoroutine(portraitBlinkRoutine); portraitBlinkRoutine = null; }
        if (activeBlinkFrames != null && activeBlinkFrames.Length >= 3 && activeBlinkFrames[0] != null)
        {
            SyncPortraitSprite(activeBlinkFrames[0]);
            if (isDialogueRunning && cinematicPortraitImage != null && cinematicPortraitImage.gameObject.activeInHierarchy)
                portraitBlinkRoutine = StartCoroutine(BlinkPortraitRoutine());
        }
    }

    private void UpdateTalkingMouth(char c, ref int letterStep, ref bool mouthOpen)
    {
        if (activeBlinkFrames == null || activeBlinkFrames.Length < 4 || activeBlinkFrames[0] == null) return;
        bool isSpaceOrPunct = char.IsWhiteSpace(c) || c == ',' || c == '.' || c == '!' || c == '?' || !char.IsLetterOrDigit(c);

        if (IsLayeredPortrait)
        {
            if (isSpaceOrPunct)
            {
                mouthOpen = false;
                if (portraitMouthImage != null) portraitMouthImage.sprite = activeBlinkFrames[4];
                return;
            }
            letterStep++;
            if (letterStep % 2 == 1)
            {
                mouthOpen = !mouthOpen;
                if (portraitMouthImage != null) portraitMouthImage.sprite = mouthOpen ? activeBlinkFrames[5] : activeBlinkFrames[4];
            }
            return;
        }

        if (isSpaceOrPunct)
        {
            mouthOpen = false;
            SyncPortraitSprite(activeBlinkFrames[0]);
            return;
        }

        letterStep++;
        if (letterStep % 2 == 1)
        {
            mouthOpen = !mouthOpen;
            SyncPortraitSprite(mouthOpen ? activeBlinkFrames[3] : activeBlinkFrames[0]);
        }
    }

    private IEnumerator BlinkPortraitRoutine()
    {
        // frequent natural blinking that runs simultaneously with talking when layered portraits are active
        while (isDialogueRunning && cinematicPortraitImage != null && cinematicPortraitImage.gameObject.activeInHierarchy && activeBlinkFrames != null && activeBlinkFrames.Length >= 3)
        {
            bool layered = IsLayeredPortrait;
            if (!layered && isTyping) { yield return null; continue; }

            if (layered && portraitEyesImage != null) portraitEyesImage.sprite = activeBlinkFrames[1];
            else if (!layered) SyncPortraitSprite(activeBlinkFrames[0]);

            float wait = layered ? UnityEngine.Random.Range(1.4f, 3.0f) : UnityEngine.Random.Range(2.2f, 4.2f);
            yield return new WaitForSecondsRealtime(wait);
            if (!isDialogueRunning || activeBlinkFrames == null || cinematicPortraitImage == null) yield break;
            if (!IsLayeredPortrait && isTyping) continue;

            yield return PlaySingleBlink();

            if (UnityEngine.Random.value < 0.35f)
            {
                yield return new WaitForSecondsRealtime(0.11f);
                if (!isDialogueRunning || activeBlinkFrames == null || cinematicPortraitImage == null) yield break;
                if (!IsLayeredPortrait && isTyping) continue;
                yield return PlaySingleBlink();
            }
        }
        portraitBlinkRoutine = null;
    }

    private IEnumerator PlaySingleBlink()
    {
        if (cinematicPortraitImage == null || activeBlinkFrames == null || activeBlinkFrames.Length < 3) yield break;
        if (IsLayeredPortrait)
        {
            if (portraitEyesImage != null) portraitEyesImage.sprite = activeBlinkFrames[2];
            yield return new WaitForSecondsRealtime(0.04f);
            if (portraitEyesImage != null && IsLayeredPortrait) portraitEyesImage.sprite = activeBlinkFrames[3];
            yield return new WaitForSecondsRealtime(0.07f);
            if (portraitEyesImage != null && IsLayeredPortrait) portraitEyesImage.sprite = activeBlinkFrames[2];
            yield return new WaitForSecondsRealtime(0.04f);
            if (portraitEyesImage != null && IsLayeredPortrait) portraitEyesImage.sprite = activeBlinkFrames[1];
            yield break;
        }

        SyncPortraitSprite(activeBlinkFrames[1]);
        yield return new WaitForSecondsRealtime(0.04f);
        if (cinematicPortraitImage == null || activeBlinkFrames == null) yield break;
        SyncPortraitSprite(activeBlinkFrames[2]);
        yield return new WaitForSecondsRealtime(0.07f);
        if (cinematicPortraitImage == null || activeBlinkFrames == null) yield break;
        SyncPortraitSprite(activeBlinkFrames[1]);
        yield return new WaitForSecondsRealtime(0.04f);
        if (cinematicPortraitImage == null || activeBlinkFrames == null) yield break;
        SyncPortraitSprite(activeBlinkFrames[0]);
    }

    private IEnumerator AnimatePortraitChangeAndShadow()
    {
        // slide new portrait left to right then slide dark grey shadow out to offset
        if (cinematicPortraitRect == null) yield break;
        Vector2 startPos = portraitRestingPos + new Vector2(-portraitSlideDistance, 0f);
        Vector2 targetPos = portraitRestingPos;
        cinematicPortraitRect.anchoredPosition = startPos;

        if (portraitPixelShadowRect != null)
        {
            portraitPixelShadowRect.offsetMin = Vector2.zero;
            portraitPixelShadowRect.offsetMax = Vector2.zero;
        }

        float elapsed = 0f;
        while (elapsed < portraitAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = portraitSlideCurve.Evaluate(Mathf.Clamp01(elapsed / portraitAnimDuration));
            cinematicPortraitRect.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, progress);
            yield return null;
        }
        cinematicPortraitRect.anchoredPosition = targetPos;

        if (portraitPixelShadowRect != null)
        {
            Vector2 targetOff = new Vector2(-14f, -10f);
            float shElapsed = 0f;
            while (shElapsed < shadowAnimDuration)
            {
                shElapsed += Time.unscaledDeltaTime;
                float p = shadowCurve.Evaluate(Mathf.Clamp01(shElapsed / shadowAnimDuration));
                Vector2 cur = Vector2.LerpUnclamped(Vector2.zero, targetOff, p);
                portraitPixelShadowRect.offsetMin = cur;
                portraitPixelShadowRect.offsetMax = cur;
                yield return null;
            }
            portraitPixelShadowRect.offsetMin = targetOff;
            portraitPixelShadowRect.offsetMax = targetOff;
        }

        portraitAnimRoutine = null;
    }

    private IEnumerator AnimatePortraitAndShadowEntry()
    {
        if (cinematicPortraitRect == null || cinematicPortraitImage == null) yield break;

        if (portraitShadow != null)
            portraitShadow.effectDistance = Vector2.zero;

        Vector2 startPos = portraitRestingPos + new Vector2(-portraitSlideDistance, 0f);
        Vector2 targetPos = portraitRestingPos;

        cinematicPortraitRect.anchoredPosition = startPos;
        Color c = cinematicPortraitImage.color;
        c.a = 0f;
        cinematicPortraitImage.color = c;

        float elapsed = 0f;
        while (elapsed < portraitAnimDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = portraitSlideCurve.Evaluate(Mathf.Clamp01(elapsed / portraitAnimDuration));

            cinematicPortraitRect.anchoredPosition = Vector2.LerpUnclamped(startPos, targetPos, progress);
            c.a = Mathf.Lerp(0f, 1f, progress);
            cinematicPortraitImage.color = c;

            yield return null;
        }

        cinematicPortraitRect.anchoredPosition = targetPos;
        c.a = 1f;
        cinematicPortraitImage.color = c;

        if (portraitShadow != null)
        {
            float shadowElapsed = 0f;
            while (shadowElapsed < shadowAnimDuration)
            {
                shadowElapsed += Time.unscaledDeltaTime;
                float progress = shadowCurve.Evaluate(Mathf.Clamp01(shadowElapsed / shadowAnimDuration));
                portraitShadow.effectDistance = Vector2.LerpUnclamped(Vector2.zero, targetShadowDistance, progress);
                yield return null;
            }
            portraitShadow.effectDistance = targetShadowDistance;
        }

        portraitAnimRoutine = null;
    }

    private IEnumerator TypeSentenceRoutine(DialogueLine line)
    {
        isTyping = true;
        PausePortraitBlink();
        cinematicSentenceText.text = line.sentence;
        cinematicSentenceText.maxVisibleCharacters = 0;

        cinematicSentenceText.ForceMeshUpdate();
        int totalVisibleCharacters = cinematicSentenceText.textInfo.characterCount;

        float speed = line.typingSpeed > 0f ? line.typingSpeed : 0.028f;
        int currentVisible = 0;
        int letterStep = 0;
        bool mouthOpen = false;

        while (currentVisible < totalVisibleCharacters)
        {
            currentVisible++;
            cinematicSentenceText.maxVisibleCharacters = currentVisible;

            char c = cinematicSentenceText.textInfo.characterInfo[currentVisible - 1].character;
            int rawIdx = cinematicSentenceText.textInfo.characterInfo[currentVisible - 1].index;
            TypeSound.Tick(c, currentVisible, line.speakerName);
            UpdateTalkingMouth(c, ref letterStep, ref mouthOpen);

            float extraPause = currentVisible < totalVisibleCharacters
                ? TypeSound.PauseAfter(line.sentence, rawIdx)
                : 0f;

            float waitTime = speed + extraPause;
            float elapsed = 0f;
            while (elapsed < waitTime)
            {
                if (!isDialogueRunning) yield break;
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        isTyping = false;
        typingRoutine = null;
        ResumeIdlePortraitBlink();

        line.onLineEndEvent?.Invoke();
        SetContinuePromptActive(true);
    }

    private void CompleteSentenceInstantly()
    {
        if (typingRoutine != null)
        {
            StopCoroutine(typingRoutine);
            typingRoutine = null;
        }

        DialogueLine line = currentLines[currentLineIndex];
        cinematicSentenceText.text = line.sentence;
        cinematicSentenceText.ForceMeshUpdate();
        cinematicSentenceText.maxVisibleCharacters = cinematicSentenceText.textInfo.characterCount;

        isTyping = false;
        ResumeIdlePortraitBlink();
        line.onLineEndEvent?.Invoke();
        SetContinuePromptActive(true);
    }

    private void AdvanceToNextLine()
    {
        if (currentLineIndex >= 0 && currentLineIndex < currentLines.Count)
        {
            DialogueLine finishedLine = currentLines[currentLineIndex];
            if (HasEventsForTiming(finishedLine, CutsceneEventTiming.AfterLine))
            {
                if (lineSequenceRoutine != null) StopCoroutine(lineSequenceRoutine);
                lineSequenceRoutine = StartCoroutine(RunAfterEventsThenAdvance(finishedLine));
                return;
            }
        }

        SetContinuePromptActive(false);
        currentLineIndex++;
        DisplayLine(currentLineIndex);
    }

    private IEnumerator RunAfterEventsThenAdvance(DialogueLine finishedLine)
    {
        // hide dialogue box and portrait while after line cutscene events play
        HideBoxForCutsceneEvent();
        yield return RunEventsForTiming(finishedLine, CutsceneEventTiming.AfterLine);
        if (!isDialogueRunning) yield break;
        currentLineIndex++;
        DisplayLine(currentLineIndex);
    }

    private static bool HasEventsForTiming(DialogueLine line, CutsceneEventTiming timing)
    {
        if (line == null || line.cutsceneEvents == null || line.cutsceneEvents.Count == 0) return false;
        for (int i = 0; i < line.cutsceneEvents.Count; i++)
        {
            var ev = line.cutsceneEvents[i];
            if (ev != null && ev.type != CutsceneEventType.None && ev.timing == timing)
                return true;
        }
        return false;
    }

    private IEnumerator RunEventsForTiming(DialogueLine line, CutsceneEventTiming timing)
    {
        isRunningCutsceneEvent = true;
        SetContinuePromptActive(false);
        parallelEventRoutines.Clear();

        for (int i = 0; i < line.cutsceneEvents.Count; i++)
        {
            var ev = line.cutsceneEvents[i];
            if (ev == null || ev.type == CutsceneEventType.None || ev.timing != timing) continue;

            if (ev.waitForCompletion)
            {
                yield return ExecuteSingleEvent(ev);
            }
            else
            {
                var r = StartCoroutine(ExecuteSingleEvent(ev));
                parallelEventRoutines.Add(r);
            }
        }

        isRunningCutsceneEvent = false;
    }

    private IEnumerator ExecuteSingleEvent(DialogueCutsceneEvent ev)
    {
        switch (ev.type)
        {
            case CutsceneEventType.Wait:
            {
                float d = Mathf.Max(0f, ev.duration);
                float e = 0f;
                while (e < d) { e += Time.unscaledDeltaTime; yield return null; }
                break;
            }
            case CutsceneEventType.FaceNpc:
            {
                var actor = ResolveActor(ev.targetName);
                if (actor != null) SetActorFacing(actor, ev.lookDirection);
                break;
            }
            case CutsceneEventType.SetObjectActive:
            {
                // toggle cutscene actor visibility cleanly after walking off screen
                var actor = ResolveActor(ev.targetName);
                if (actor != null) actor.SetActive(ev.boolValue);
                break;
            }
            case CutsceneEventType.MoveNpc:
            {
                var actor = ResolveActor(ev.targetName);
                if (actor != null)
                {
                    Vector3 start = actor.transform.position;
                    Vector3 end = new Vector3(ev.targetPosition.x, ev.targetPosition.y, start.z);
                    Vector2 moveDir = new Vector2(end.x - start.x, end.y - start.y);
                    var pm = actor.GetComponent<PlayerMovement>();
                    if (pm != null) pm.SetCutsceneWalk(moveDir);
                    else SetActorFacing(actor, moveDir);

                    float dur = Mathf.Max(0.05f, ev.duration);
                    float e = 0f;
                    while (e < dur)
                    {
                        e += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(e / dur);
                        Vector3 pos = Vector3.Lerp(start, end, t);
                        actor.transform.position = pos;
                        var rb = actor.GetComponent<Rigidbody2D>();
                        if (rb != null) rb.position = pos;
                        yield return null;
                    }
                    actor.transform.position = end;
                    var endRb = actor.GetComponent<Rigidbody2D>();
                    if (endRb != null) endRb.position = end;
                    if (pm != null) pm.ClearCutsceneWalk();
                }
                break;
            }
            case CutsceneEventType.CameraPan:
            {
                var cam = Camera.main;
                var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                if (follow != null && cam != null)
                {
                    follow.BeginCutsceneOverride(true);
                    cameraWasOverridden = true;
                    Vector3 start = cam.transform.position;
                    Vector3 end = new Vector3(ev.targetPosition.x, ev.targetPosition.y, start.z);
                    float dur = Mathf.Max(0.05f, ev.duration);
                    float e = 0f;
                    while (e < dur)
                    {
                        e += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(e / dur);
                        follow.SetCutscenePosition(Vector3.Lerp(start, end, t));
                        yield return null;
                    }
                    follow.SetCutscenePosition(end);
                }
                break;
            }
            case CutsceneEventType.CameraReturnToPlayer:
            {
                var cam = Camera.main;
                var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                if (follow != null)
                {
                    follow.EndCutsceneOverride(Mathf.Max(0.05f, ev.duration));
                    cameraWasOverridden = false;
                    float dur = Mathf.Max(0.05f, ev.duration);
                    float e = 0f;
                    while (e < dur) { e += Time.unscaledDeltaTime; yield return null; }
                }
                break;
            }
            case CutsceneEventType.CameraZoom:
            {
                var cam = Camera.main;
                var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                if (cam != null)
                {
                    if (follow != null)
                    {
                        follow.BeginCutsceneOverride(true);
                        cameraWasOverridden = true;
                    }
                    float startSize = cam.orthographicSize;
                    float targetSize = Mathf.Max(1.5f, ev.value);
                    float dur = Mathf.Max(0.05f, ev.duration);
                    float e = 0f;
                    while (e < dur)
                    {
                        e += Time.unscaledDeltaTime;
                        float t = Mathf.Clamp01(e / dur);
                        float sz = Mathf.Lerp(startSize, targetSize, t);
                        if (follow != null) follow.SetCutsceneZoom(sz);
                        else cam.orthographicSize = sz;
                        yield return null;
                    }
                }
                break;
            }
            case CutsceneEventType.CameraShake:
            {
                var cam = Camera.main;
                var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                if (follow != null)
                {
                    float dur = Mathf.Max(0.05f, ev.duration);
                    float intensity = Mathf.Max(0.02f, ev.value);
                    float e = 0f;
                    while (e < dur)
                    {
                        e += Time.unscaledDeltaTime;
                        float fade = 1f - Mathf.Clamp01(e / dur);
                        Vector2 off = UnityEngine.Random.insideUnitCircle * (intensity * fade);
                        follow.SetShakeOffset(off);
                        yield return null;
                    }
                    follow.SetShakeOffset(Vector2.zero);
                }
                break;
            }
            case CutsceneEventType.LaunchMinigame:
            {
                if (!string.IsNullOrEmpty(ev.stringArg) && QuestNavigator.Instance != null)
                    QuestNavigator.Instance.OpenMinigame(ev.stringArg);
                break;
            }
        }
    }

    private GameObject ResolveActor(string actorName)
    {
        if (string.IsNullOrEmpty(actorName)) return null;
        if (cutsceneActors.TryGetValue(actorName, out var cached) && cached != null) return cached;
        var found = GameObject.Find(actorName);
        if (found != null) cutsceneActors[actorName] = found;
        return found;
    }

    private static void SetActorFacing(GameObject actor, Vector2 dir)
    {
        if (actor == null) return;
        var pm = actor.GetComponent<PlayerMovement>();
        if (pm != null)
        {
            pm.SetCutsceneFacing(dir);
            return;
        }
        if (Mathf.Abs(dir.x) < 0.01f) return;
        Transform body = actor.transform.Find("Body");
        SpriteRenderer sr = body != null ? body.GetComponent<SpriteRenderer>() : actor.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) sr.flipX = dir.x < 0f;
    }

    private void SetContinuePromptActive(bool active)
    {
        if (cinematicContinuePrompt == null) return;

        if (promptBobRoutine != null)
        {
            StopCoroutine(promptBobRoutine);
            promptBobRoutine = null;
        }

        bool show = active && !isRunningCutsceneEvent;
        cinematicContinuePrompt.SetActive(show);

        if (show && continuePromptRect != null)
        {
            promptBobRoutine = StartCoroutine(ContinuePromptBobRoutine());
        }
        else if (continuePromptRect != null)
        {
            continuePromptRect.anchoredPosition = promptRestingPos;
        }
    }

    private IEnumerator ContinuePromptBobRoutine()
    {
        // bob downward pointing continue arrow up and down smoothly
        float timer = 0f;

        while (true)
        {
            timer += Time.unscaledDeltaTime * promptBobSpeed;
            float pingPong = Mathf.PingPong(timer, 1f);
            float progress = promptBobCurve.Evaluate(pingPong);
            float offsetY = Mathf.Lerp(-5f, 5f, progress);
            continuePromptRect.anchoredPosition = new Vector2(promptRestingPos.x, promptRestingPos.y + offsetY);
            yield return null;
        }
    }

    public void EndDialogue()
    {
        if (!isDialogueRunning) return;

        isDialogueRunning = false;
        isDialogueClosing = true;
        isTyping = false;
        isRunningCutsceneEvent = false;

        if (lineSequenceRoutine != null) { StopCoroutine(lineSequenceRoutine); lineSequenceRoutine = null; }
        if (typingRoutine != null) { StopCoroutine(typingRoutine); typingRoutine = null; }
        if (entryRoutine != null) { StopCoroutine(entryRoutine); entryRoutine = null; }
        if (boxMorphRoutine != null) { StopCoroutine(boxMorphRoutine); boxMorphRoutine = null; }
        for (int i = 0; i < parallelEventRoutines.Count; i++)
            if (parallelEventRoutines[i] != null) StopCoroutine(parallelEventRoutines[i]);
        parallelEventRoutines.Clear();

        SetContinuePromptActive(false);
        SetSkipButtonVisible(false);
        if (portraitBlinkRoutine != null) { StopCoroutine(portraitBlinkRoutine); portraitBlinkRoutine = null; }

        var endCam = Camera.main;
        var endFollow = endCam != null ? endCam.GetComponent<CameraFollow>() : null;
        if (cameraWasOverridden || (endFollow != null && endFollow.IsCutsceneControlled))
        {
            if (endFollow != null) endFollow.EndCutsceneOverride(0.45f);
            cameraWasOverridden = false;
        }

        StartCoroutine(AnimateCinematicExit(() =>
        {
            HideAllDialogueUI();
            isDialogueClosing = false;
            onDialogueStateChanged?.Invoke(false);
            SetHUDVisibility(true);
            var cb = onCompleteCallback;
            onCompleteCallback = null;
            cb?.Invoke();
        }));
    }

    private void EnsureSkipButton()
    {
        if (skipButtonObject != null) return;
        Transform host = cinematicRootRect != null && cinematicRootRect.parent != null ? cinematicRootRect.parent : transform;
        var go = new GameObject("SkipDialogueButton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(host, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-26f, -24f);
        rt.sizeDelta = new Vector2(176f, 60f);

        var img = go.GetComponent<Image>();
        Sprite skipSpr = Resources.Load<Sprite>("PixelHUD/hud_btn_skip");
        if (skipSpr != null)
        {
            img.sprite = skipSpr;
            img.preserveAspect = true;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color32(24, 33, 58, 240);
        }

        var btn = go.GetComponent<Button>();
        btn.onClick.AddListener(OnSkipButtonClicked);

        var lblGo = new GameObject("SkipLabel", typeof(RectTransform));
        lblGo.transform.SetParent(rt, false);
        var lbl = lblGo.AddComponent<TextMeshProUGUI>();
        lbl.text = "SKIP";
        lbl.fontSize = 24f;
        lbl.color = new Color32(251, 246, 233, 255);
        lbl.alignment = TextAlignmentOptions.Left;
        lbl.raycastTarget = false;
        var ohFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (ohFont != null) lbl.font = ohFont;
        var lrt = lbl.rectTransform;
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(22f, 4f); lrt.offsetMax = new Vector2(-56f, -4f);

        skipButtonObject = go;
        skipButtonObject.SetActive(false);
    }

    private void SetSkipButtonVisible(bool on)
    {
        if (skipButtonObject == null) return;
        skipButtonObject.SetActive(on);
        if (on) skipButtonObject.transform.SetAsLastSibling();
    }

    private bool IsPointerOverSkipButton(Vector2 screenPos)
    {
        if (skipButtonObject == null || !skipButtonObject.activeInHierarchy) return false;
        var rt = skipButtonObject.GetComponent<RectTransform>();
        if (rt == null) return false;
        var canvas = rt.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam);
    }

    private void OnSkipButtonClicked()
    {
        if (!isDialogueRunning || isSkipping || OHPopup.IsOpen) return;
        string summary = BuildConversationSummary();
        OHPopup.Ask(
            "SKIP CONVERSATION?",
            "Are you sure you want to skip?\n\n<size=26><color=#FBF6E9>" + summary + "</color></size>",
            "Yes, skip",
            "Keep reading",
            ExecuteSkipDialogue,
            null);
    }

    private string BuildConversationSummary()
    {
        if (!string.IsNullOrWhiteSpace(customSkipSummary))
            return "Summary: " + customSkipSummary.Trim();

        if (currentLines == null || currentLines.Count == 0)
            return "You will jump straight to the end of this chat.";

        var speakers = new List<string>();
        string launchTarget = null;
        string lastCharacterLine = "";
        string lastAnyLine = "";
        for (int i = 0; i < currentLines.Count; i++)
        {
            var l = currentLines[i];
            if (l == null) continue;
            bool isNarrator = string.IsNullOrWhiteSpace(l.speakerName) || l.speakerName.Equals("Narrator", StringComparison.OrdinalIgnoreCase);
            if (!isNarrator && !speakers.Contains(l.speakerName))
                speakers.Add(l.speakerName);
            if (!string.IsNullOrWhiteSpace(l.sentence))
            {
                lastAnyLine = l.sentence.Trim();
                if (!isNarrator) lastCharacterLine = lastAnyLine;
            }
            if (l.cutsceneEvents != null)
            {
                foreach (var ev in l.cutsceneEvents)
                    if (ev != null && ev.type == CutsceneEventType.LaunchMinigame && !string.IsNullOrEmpty(ev.stringArg))
                        launchTarget = QuestManager.Shown(ev.stringArg);
            }
        }

        string who = speakers.Count > 0 ? string.Join(" and ", speakers) : "the guide";
        if (!string.IsNullOrEmpty(launchTarget))
            return "Summary: You talk with " + who + " and head straight into " + launchTarget + ".";

        string chosen = !string.IsNullOrEmpty(lastCharacterLine) ? lastCharacterLine : lastAnyLine;
        if (chosen.Length > 110) chosen = chosen.Substring(0, 107).TrimEnd() + "...";
        if (!string.IsNullOrEmpty(chosen))
            return "Summary: " + who + " says: \"" + chosen + "\"";

        return "Summary: You finish talking with " + who + " and continue exploring.";
    }

    private void ExecuteSkipDialogue()
    {
        if (!isDialogueRunning || isSkipping) return;
        isSkipping = true;

        // stop any running dialogue typing or cutscene movement routines right away
        if (lineSequenceRoutine != null) { StopCoroutine(lineSequenceRoutine); lineSequenceRoutine = null; }
        if (typingRoutine != null) { StopCoroutine(typingRoutine); typingRoutine = null; }
        if (entryRoutine != null) { StopCoroutine(entryRoutine); entryRoutine = null; }
        if (boxMorphRoutine != null) { StopCoroutine(boxMorphRoutine); boxMorphRoutine = null; }
        if (portraitAnimRoutine != null) { StopCoroutine(portraitAnimRoutine); portraitAnimRoutine = null; }
        if (portraitBlinkRoutine != null) { StopCoroutine(portraitBlinkRoutine); portraitBlinkRoutine = null; }
        for (int i = 0; i < parallelEventRoutines.Count; i++)
            if (parallelEventRoutines[i] != null) StopCoroutine(parallelEventRoutines[i]);
        parallelEventRoutines.Clear();

        SetContinuePromptActive(false);
        SetSkipButtonVisible(false);
        isRunningCutsceneEvent = true;

        // collect remaining cutscene events line end callbacks and any minigame launch in exact order
        string pendingMinigame = null;
        var pendingCutsceneEvents = new List<DialogueCutsceneEvent>();
        var pendingLineEndEvents = new List<UnityEngine.Events.UnityEvent>();
        int startLine = Mathf.Max(0, currentLineIndex);
        bool currentLineAlreadyFinishedTyping = !isTyping;

        if (currentLines != null)
        {
            for (int i = startLine; i < currentLines.Count; i++)
            {
                var l = currentLines[i];
                if (l == null) continue;

                if (l.cutsceneEvents != null)
                {
                    for (int e = 0; e < l.cutsceneEvents.Count; e++)
                    {
                        var ev = l.cutsceneEvents[e];
                        if (ev == null || ev.type == CutsceneEventType.None) continue;
                        if (ev.timing == CutsceneEventTiming.BeforeLine)
                            pendingCutsceneEvents.Add(ev);
                    }
                }

                if (l.onLineEndEvent != null && (i > startLine || !currentLineAlreadyFinishedTyping))
                    pendingLineEndEvents.Add(l.onLineEndEvent);

                if (l.cutsceneEvents != null)
                {
                    for (int e = 0; e < l.cutsceneEvents.Count; e++)
                    {
                        var ev = l.cutsceneEvents[e];
                        if (ev == null || ev.type == CutsceneEventType.None) continue;
                        if (ev.type == CutsceneEventType.LaunchMinigame && !string.IsNullOrEmpty(ev.stringArg))
                            pendingMinigame = ev.stringArg;
                        else if (ev.timing == CutsceneEventTiming.AfterLine)
                            pendingCutsceneEvents.Add(ev);
                    }
                }
            }
        }

        Action prevCb = onCompleteCallback;
        onCompleteCallback = null;
        customSkipSummary = null;

        Action finishSkip = () =>
        {
            FastForwardCutsceneEvents(pendingCutsceneEvents);

            isDialogueRunning = false;
            isDialogueClosing = false;
            isTyping = false;
            isRunningCutsceneEvent = false;
            isSkipping = false;
            cameraWasOverridden = false;

            HideAllDialogueUI();
            onDialogueStateChanged?.Invoke(false);
            SetHUDVisibility(true);

            for (int i = 0; i < pendingLineEndEvents.Count; i++)
                pendingLineEndEvents[i]?.Invoke();

            prevCb?.Invoke();

            if (!string.IsNullOrEmpty(pendingMinigame) && QuestNavigator.Instance != null)
                QuestNavigator.Instance.OpenMinigame(pendingMinigame);
        };

        // if skipping directly into a minigame let the scene loader run its own screen wipe
        if (!string.IsNullOrEmpty(pendingMinigame))
        {
            finishSkip();
            return;
        }

        // use screen transition wipe so npcs and camera snap cleanly out of sight
        if (ScreenFader.Instance != null && !ScreenFader.Instance.Busy)
        {
            ScreenFader.Instance.Cover(finishSkip);
        }
        else
        {
            finishSkip();
        }
    }

    private void FastForwardCutsceneEvents(List<DialogueCutsceneEvent> events)
    {
        // apply final actor positions visibility facing and camera state instantly behind the transition
        for (int i = 0; i < events.Count; i++)
        {
            var ev = events[i];
            if (ev == null) continue;
            switch (ev.type)
            {
                case CutsceneEventType.MoveNpc:
                {
                    var actor = ResolveActor(ev.targetName);
                    if (actor != null)
                    {
                        Vector3 start = actor.transform.position;
                        Vector3 end = new Vector3(ev.targetPosition.x, ev.targetPosition.y, start.z);
                        Vector2 moveDir = new Vector2(end.x - start.x, end.y - start.y);
                        actor.transform.position = end;
                        var rb = actor.GetComponent<Rigidbody2D>();
                        if (rb != null)
                        {
                            rb.linearVelocity = Vector2.zero;
                            rb.position = end;
                        }
                        var pm = actor.GetComponent<PlayerMovement>();
                        if (pm != null) pm.ClearCutsceneWalk();
                        if (moveDir.sqrMagnitude > 0.0001f) SetActorFacing(actor, moveDir);
                    }
                    break;
                }
                case CutsceneEventType.FaceNpc:
                {
                    var actor = ResolveActor(ev.targetName);
                    if (actor != null) SetActorFacing(actor, ev.lookDirection);
                    break;
                }
                case CutsceneEventType.SetObjectActive:
                {
                    var actor = ResolveActor(ev.targetName);
                    if (actor != null) actor.SetActive(ev.boolValue);
                    break;
                }
                case CutsceneEventType.CameraPan:
                {
                    var cam = Camera.main;
                    var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                    if (follow != null && cam != null)
                    {
                        follow.BeginCutsceneOverride(true);
                        follow.SetCutscenePosition(new Vector3(ev.targetPosition.x, ev.targetPosition.y, cam.transform.position.z));
                    }
                    break;
                }
                case CutsceneEventType.CameraZoom:
                {
                    var cam = Camera.main;
                    var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                    if (follow != null) follow.SetCutsceneZoom(Mathf.Max(1.5f, ev.value));
                    else if (cam != null) cam.orthographicSize = Mathf.Max(1.5f, ev.value);
                    break;
                }
                case CutsceneEventType.CameraShake:
                {
                    var cam = Camera.main;
                    var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                    if (follow != null) follow.SetShakeOffset(Vector2.zero);
                    break;
                }
                case CutsceneEventType.CameraReturnToPlayer:
                {
                    var cam = Camera.main;
                    var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
                    if (follow != null) follow.EndCutsceneOverride(0f);
                    break;
                }
            }
        }

        // make sure player walk lock is cleared and camera always snaps back to normal follow
        var playerObj = ResolveActor("Player");
        if (playerObj == null) playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            var pm = playerObj.GetComponent<PlayerMovement>();
            if (pm != null) pm.ClearCutsceneWalk();
        }

        var mainCam = Camera.main;
        var camFollow = mainCam != null ? mainCam.GetComponent<CameraFollow>() : null;
        if (camFollow != null && (cameraWasOverridden || camFollow.IsCutsceneControlled))
        {
            camFollow.EndCutsceneOverride(0f);
        }
    }

    private void SetHUDVisibility(bool visible)
    {
        for (int i = 0; i < hudElementsToHide.Count; i++)
        {
            if (hudElementsToHide[i] != null)
                hudElementsToHide[i].SetActive(visible);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            onDialogueStateChanged?.Invoke(false);
            Instance = null;
        }
    }
}
