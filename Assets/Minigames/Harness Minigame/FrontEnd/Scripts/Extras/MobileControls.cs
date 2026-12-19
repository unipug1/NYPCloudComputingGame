using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// pixel dpad and interact button overlay for mobile and editor preview
public class MobileControls : MonoBehaviour
{
    public static Vector2 Move { get; private set; }
    public static bool IsMobileActive { get; private set; }
    public static bool IsMobileUIActive => IsMobileActive;
    public static MobileControls Instance { get; private set; }

    static bool editorForce;

    Canvas rootCanvas;
    RectTransform canvasRect;
    GameObject container;
    RectTransform dpadRect;
    RectTransform interactRect;
    Image dpadUpImg;
    Image dpadDownImg;
    Image dpadLeftImg;
    Image dpadRightImg;
    Image interactImg;
    Button interactButton;

    PlayerMovement cachedPlayer;
    QuestPanelUI cachedQuestPanel;
    float nextQuestPanelLookup;
    PlayerInteraction cachedInteraction;
    Rect lastSafeArea = Rect.zero;
    int lastScreenW;
    int lastScreenH;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[MobileControls]");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileControls>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Build();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (Instance == this)
        {
            Move = Vector2.zero;
            IsMobileActive = false;
            Instance = null;
        }
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        cachedPlayer = null;
        cachedInteraction = null;
        Move = Vector2.zero;
    }

    void Build()
    {
        rootCanvas = gameObject.AddComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.sortingOrder = 300;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        canvasRect = GetComponent<RectTransform>();

        container = new GameObject("ControlsContainer", typeof(RectTransform));
        container.transform.SetParent(transform, false);
        var crt = (RectTransform)container.transform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = Vector2.zero;
        crt.offsetMax = Vector2.zero;

        // bottom left pixel four way dpad large and moved inward for comfortable thumb reach
        dpadRect = OHPopup.Rect("PixelDPad", crt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(116f, 84f), new Vector2(456f, 456f));
        dpadRect.pivot = new Vector2(0f, 0f);
        var dpadHit = dpadRect.gameObject.AddComponent<Image>();
        dpadHit.color = new Color(0f, 0f, 0f, 0.01f);
        dpadHit.raycastTarget = true;
        var padHandler = dpadRect.gameObject.AddComponent<DPadTouchPad>();
        padHandler.Owner = this;

        // subtle dark center cap joining the four arrow pieces
        var hub = OHPopup.Rect("DPadCenter", dpadRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(126f, 126f));
        var hubImg = hub.gameObject.AddComponent<Image>();
        hubImg.color = new Color32(16, 22, 36, 180);
        hubImg.raycastTarget = false;

        dpadUpImg = CreateDpadArrow(dpadRect, "DPadUp", new Vector2(0f, 142f), "PixelHUD/mobile_dpad_up");
        dpadDownImg = CreateDpadArrow(dpadRect, "DPadDown", new Vector2(0f, -142f), "PixelHUD/mobile_dpad_down");
        dpadLeftImg = CreateDpadArrow(dpadRect, "DPadLeft", new Vector2(-142f, 0f), "PixelHUD/mobile_dpad_left");
        dpadRightImg = CreateDpadArrow(dpadRect, "DPadRight", new Vector2(142f, 0f), "PixelHUD/mobile_dpad_right");

        // bottom right chunky interact icon large and moved inward with no e text
        interactRect = OHPopup.Rect("InteractIconButton", crt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-116f, 86f), new Vector2(268f, 268f));
        interactRect.pivot = new Vector2(1f, 0f);
        interactImg = interactRect.gameObject.AddComponent<Image>();
        var interactSprite = Resources.Load<Sprite>("PixelHUD/mobile_btn_interact");
        if (interactSprite != null)
        {
            interactImg.sprite = interactSprite;
            interactImg.preserveAspect = true;
            interactImg.color = Color.white;
        }
        else
        {
            interactImg.color = new Color32(245, 192, 74, 230);
        }
        interactButton = interactRect.gameObject.AddComponent<Button>();
        interactButton.targetGraphic = interactImg;
        interactButton.transition = Selectable.Transition.None;
        interactButton.onClick.AddListener(OnInteractPressed);

        ApplySafeArea();
        container.SetActive(false);
    }

    Image CreateDpadArrow(RectTransform parent, string objName, Vector2 pos, string resourcePath)
    {
        var rt = OHPopup.Rect(objName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(152f, 152f));
        var img = rt.gameObject.AddComponent<Image>();
        var sp = Resources.Load<Sprite>(resourcePath);
        if (sp != null)
        {
            img.sprite = sp;
            img.preserveAspect = true;
            img.color = new Color(1f, 1f, 1f, 0.86f);
        }
        else
        {
            img.color = new Color32(180, 196, 224, 200);
        }
        img.raycastTarget = false;
        return img;
    }

    void Update()
    {
#if UNITY_EDITOR
        var kb = Keyboard.current;
        if (kb != null && kb.f11Key.wasPressedThisFrame) editorForce = !editorForce;
#endif
        bool mobileMode = Application.isMobilePlatform || BuildFlavor.PhoneControls || editorForce;
        IsMobileActive = mobileMode;

        if (!mobileMode)
        {
            SetContainerActive(false);
            return;
        }

        if (cachedPlayer == null) cachedPlayer = FindFirstObjectByType<PlayerMovement>();
        if (cachedInteraction == null) cachedInteraction = FindFirstObjectByType<PlayerInteraction>();

        if (cachedPlayer == null)
        {
            SetContainerActive(false);
            return;
        }

        var fe = FrontEndUI.Instance;
        bool onHome = fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy;
        bool inDialogue = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        bool blocked = onHome
            || inDialogue
            || ScreenFader.IsTransitioning
            || PauseMenu.IsPaused
            || PauseMenu.MapOpen
            || OHPopup.IsOpen
            || SumoEmbed.IsOpen
            || TypingGuard.IsTyping;

        if (blocked)
        {
            SetContainerActive(false);
            return;
        }

        SetContainerActive(true);

        // the d-pad covers the lower left of the screen: while the quest list is open, hide it so the quest
        // buttons can be tapped (you don't walk while picking a quest anyway)
        if (cachedQuestPanel == null && Time.unscaledTime >= nextQuestPanelLookup)
        {
            cachedQuestPanel = FindFirstObjectByType<QuestPanelUI>();
            nextQuestPanelLookup = Time.unscaledTime + 1f;
        }
        bool questListOpen = cachedQuestPanel != null && cachedQuestPanel.isActiveAndEnabled && !cachedQuestPanel.IsCollapsed;
        if (dpadRect != null && dpadRect.gameObject.activeSelf == questListOpen)
        {
            dpadRect.gameObject.SetActive(!questListOpen);
            if (questListOpen) Move = Vector2.zero;
        }

        if (lastSafeArea != Screen.safeArea || lastScreenW != Screen.width || lastScreenH != Screen.height)
        {
            ApplySafeArea();
        }

        UpdateVisuals();
    }

    void SetContainerActive(bool active)
    {
        if (container != null && container.activeSelf != active)
        {
            container.SetActive(active);
            if (!active)
            {
                Move = Vector2.zero;
                ResetDpadTint();
            }
        }
    }

    void ApplySafeArea()
    {
        lastSafeArea = Screen.safeArea;
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;
        if (Screen.width <= 0 || Screen.height <= 0) return;

        float canvasW = 1920f;
        float canvasH = 1080f;
        if (canvasRect != null && canvasRect.rect.width > 10f && canvasRect.rect.height > 10f)
        {
            canvasW = canvasRect.rect.width;
            canvasH = canvasRect.rect.height;
        }

        Rect safe = Screen.safeArea;
        float padLeft = (safe.xMin / Screen.width) * canvasW;
        float padBottom = (safe.yMin / Screen.height) * canvasH;
        float padRight = ((Screen.width - safe.xMax) / Screen.width) * canvasW;

        if (dpadRect != null)
        {
            dpadRect.anchoredPosition = new Vector2(116f + padLeft, 84f + padBottom);
        }
        if (interactRect != null)
        {
            interactRect.anchoredPosition = new Vector2(-116f - padRight, 86f + padBottom);
        }
    }

    void UpdateVisuals()
    {
        bool canInteract = cachedInteraction != null && cachedInteraction.CurrentTarget != null;
        if (interactButton != null) interactButton.interactable = canInteract;
        if (interactImg != null && interactRect != null)
        {
            if (canInteract)
            {
                float pulse = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f);
                interactRect.localScale = new Vector3(pulse, pulse, 1f);
                interactImg.color = Color.white;
            }
            else
            {
                interactRect.localScale = Vector3.one;
                interactImg.color = new Color(0.65f, 0.72f, 0.85f, 0.46f);
            }
        }

        UpdateDpadArrowVisual(dpadUpImg, Move.y > 0.35f);
        UpdateDpadArrowVisual(dpadDownImg, Move.y < -0.35f);
        UpdateDpadArrowVisual(dpadLeftImg, Move.x < -0.35f);
        UpdateDpadArrowVisual(dpadRightImg, Move.x > 0.35f);
    }

    void UpdateDpadArrowVisual(Image img, bool active)
    {
        if (img == null) return;
        img.color = active ? new Color(1f, 0.92f, 0.55f, 1f) : new Color(1f, 1f, 1f, 0.84f);
        img.rectTransform.localScale = active ? new Vector3(1.1f, 1.1f, 1f) : Vector3.one;
    }

    void ResetDpadTint()
    {
        UpdateDpadArrowVisual(dpadUpImg, false);
        UpdateDpadArrowVisual(dpadDownImg, false);
        UpdateDpadArrowVisual(dpadLeftImg, false);
        UpdateDpadArrowVisual(dpadRightImg, false);
    }

    void OnInteractPressed()
    {
        if (cachedInteraction != null && cachedInteraction.CurrentTarget != null)
        {
            cachedInteraction.TryInteract();
        }
    }

    internal void SetDpadFromLocalPoint(Vector2 localPoint)
    {
        if (dpadRect == null) return;
        Vector2 center = new Vector2(dpadRect.rect.width * 0.5f, dpadRect.rect.height * 0.5f);
        Vector2 delta = localPoint - center;
        if (delta.sqrMagnitude < 256f)
        {
            Move = Vector2.zero;
            return;
        }

        Vector2 dir = Vector2.zero;
        float ax = Mathf.Abs(delta.x);
        float ay = Mathf.Abs(delta.y);

        // allow clean cardinal input and smooth diagonal slide transitions
        if (ax >= ay * 0.42f) dir.x = Mathf.Sign(delta.x);
        if (ay >= ax * 0.42f) dir.y = Mathf.Sign(delta.y);

        Move = dir.sqrMagnitude > 1f ? dir.normalized : dir;
    }

    internal void ClearMove()
    {
        Move = Vector2.zero;
        ResetDpadTint();
    }

    class DPadTouchPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, ICancelHandler
    {
        public MobileControls Owner;
        int activePointerId = int.MinValue;

        public void OnPointerDown(PointerEventData e)
        {
            activePointerId = e.pointerId;
            UpdatePoint(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == activePointerId) UpdatePoint(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == activePointerId) ResetPointer();
        }

        public void OnCancel(BaseEventData e)
        {
            ResetPointer();
        }

        void OnDisable()
        {
            ResetPointer();
        }

        void UpdatePoint(PointerEventData e)
        {
            if (Owner == null || Owner.dpadRect == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Owner.dpadRect, e.position, e.pressEventCamera, out Vector2 lp))
            {
                Owner.SetDpadFromLocalPoint(lp);
            }
        }

        void ResetPointer()
        {
            activePointerId = int.MinValue;
            if (Owner != null) Owner.ClearMove();
        }
    }
}
