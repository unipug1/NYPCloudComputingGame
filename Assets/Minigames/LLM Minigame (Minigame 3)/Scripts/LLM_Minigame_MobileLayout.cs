using System.Collections.Generic;
using UnityEngine;

// dedicated responsive mobile layout for the llm minigame with zero overlap
public class LLM_Minigame_MobileLayout : MonoBehaviour
{
    private static bool editorForceMobile = false;

    public static bool IsMobileMode
    {
        get
        {
#if UNITY_EDITOR
            if (editorForceMobile) return true;
#endif
            return Application.isMobilePlatform || BuildFlavor.PhoneControls;
        }
    }

    [Header("optional scene references")]
    [SerializeField] private LLM_Minigame_UIController uiController;
    [SerializeField] private Canvas rootCanvas;
    [SerializeField] private RectTransform phoneButtonRect;
    [SerializeField] private RectTransform chatButtonRect;
    [SerializeField] private RectTransform presetPanelRect;
    [SerializeField] private RectTransform sendButtonRect;
    [SerializeField] private RectTransform dialogueBoxRect;
    [SerializeField] private RectTransform trustRowRect;

    private LLM_Minigame_PropController propController;
    private readonly List<GameObject> hotkeyBadges = new List<GameObject>();
    private readonly List<RectTransform> presetButtonRects = new List<RectTransform>();
    private readonly List<Vector2> defaultPresetPositions = new List<Vector2>();
    private readonly List<Vector2> defaultPresetSizes = new List<Vector2>();

    private Vector2 defaultPresetPanelSize;
    private Vector2 defaultSendSize;
    private Vector2 defaultDialoguePos;
    private Vector2 defaultDialogueSize;
    private Vector2 defaultTrustPos;
    private Vector3 defaultTrustScale = Vector3.one;
    private Vector3 defaultPhoneBtnScale = Vector3.one;
    private Vector3 defaultChatBtnScale = Vector3.one;
    private Vector2 defaultPhoneBtnPos;
    private Vector2 defaultChatBtnPos;
    private bool cachedDefaults = false;

    private bool lastAppliedMobile = false;
    private Rect lastSafeArea = Rect.zero;
    private int lastScreenW = 0;
    private int lastScreenH = 0;

    private void Awake()
    {
        ResolveReferences();
        CacheDefaults();
        ApplyLayout(true);
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F11))
        {
            editorForceMobile = !editorForceMobile;
            ApplyLayout(true);
            if (uiController != null) uiController.RefreshPromptState();
        }
#endif

        if (lastAppliedMobile != IsMobileMode || lastSafeArea != Screen.safeArea || lastScreenW != Screen.width || lastScreenH != Screen.height)
        {
            ApplyLayout(true);
        }
    }

    private void ResolveReferences()
    {
        if (uiController == null) uiController = FindFirstObjectByType<LLM_Minigame_UIController>();
        if (propController == null) propController = FindFirstObjectByType<LLM_Minigame_PropController>();
        if (rootCanvas == null) rootCanvas = FindFirstObjectByType<Canvas>();

        if (phoneButtonRect == null) phoneButtonRect = FindRectByName("Phone_Button");
        if (chatButtonRect == null) chatButtonRect = FindRectByName("Chat_Button");
        if (presetPanelRect == null) presetPanelRect = FindRectByName("Preset_Panel");
        if (sendButtonRect == null) sendButtonRect = FindRectByName("Send_Button");
        if (dialogueBoxRect == null) dialogueBoxRect = FindRectByName("CurrentDialogue_Box");
        if (trustRowRect == null) trustRowRect = FindRectByName("Trust_Row");

        presetButtonRects.Clear();
        for (int i = 1; i <= 3; i++)
        {
            RectTransform rt = FindRectByName("Preset_Button_" + i);
            if (rt != null) presetButtonRects.Add(rt);
        }

        hotkeyBadges.Clear();
        CollectHotkeyChild(phoneButtonRect);
        CollectHotkeyChild(chatButtonRect);
        CollectHotkeyChild(sendButtonRect);
        for (int i = 0; i < presetButtonRects.Count; i++)
        {
            CollectHotkeyChild(presetButtonRects[i]);
        }
    }

    private RectTransform FindRectByName(string objName)
    {
        GameObject go = GameObject.Find(objName);
        return go != null ? go.GetComponent<RectTransform>() : null;
    }

    private void CollectHotkeyChild(RectTransform parent)
    {
        if (parent == null) return;
        Transform t = parent.Find("Hotkey");
        if (t != null) hotkeyBadges.Add(t.gameObject);
    }

    private void CacheDefaults()
    {
        if (cachedDefaults) return;
        cachedDefaults = true;

        if (phoneButtonRect != null)
        {
            defaultPhoneBtnScale = phoneButtonRect.localScale;
            defaultPhoneBtnPos = phoneButtonRect.anchoredPosition;
        }
        if (chatButtonRect != null)
        {
            defaultChatBtnScale = chatButtonRect.localScale;
            defaultChatBtnPos = chatButtonRect.anchoredPosition;
        }
        if (presetPanelRect != null) defaultPresetPanelSize = presetPanelRect.sizeDelta;
        if (sendButtonRect != null) defaultSendSize = sendButtonRect.sizeDelta;
        if (dialogueBoxRect != null)
        {
            defaultDialoguePos = dialogueBoxRect.anchoredPosition;
            defaultDialogueSize = dialogueBoxRect.sizeDelta;
        }
        if (trustRowRect != null)
        {
            defaultTrustPos = trustRowRect.anchoredPosition;
            defaultTrustScale = trustRowRect.localScale;
        }

        defaultPresetPositions.Clear();
        defaultPresetSizes.Clear();
        for (int i = 0; i < presetButtonRects.Count; i++)
        {
            defaultPresetPositions.Add(presetButtonRects[i].anchoredPosition);
            defaultPresetSizes.Add(presetButtonRects[i].sizeDelta);
        }
    }

    private void ApplyLayout(bool force)
    {
        if (!force && lastAppliedMobile == IsMobileMode) return;

        bool mobile = IsMobileMode;
        lastAppliedMobile = mobile;
        lastSafeArea = Screen.safeArea;
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;

        if (uiController != null)
        {
            uiController.SuppressHotkeyPrompt = mobile;
            if (mobile) uiController.UpdateHotkeyPrompt("");
        }

        if (propController != null)
        {
            propController.SetMobilePoseMode(mobile);
        }

        for (int i = 0; i < hotkeyBadges.Count; i++)
        {
            if (hotkeyBadges[i] != null) hotkeyBadges[i].SetActive(!mobile);
        }

        Vector4 pad = GetCanvasSafePadding();
        float topPad = mobile ? pad.w : 0f;
        float leftPad = mobile ? pad.x : 0f;
        float rightPad = mobile ? pad.z : 0f;

        if (phoneButtonRect != null)
        {
            phoneButtonRect.localScale = mobile ? new Vector3(1.26f, 1.26f, 1f) : defaultPhoneBtnScale;
            var sb = phoneButtonRect.GetComponent<LLM_Minigame_SlideButton>();
            if (sb != null) sb.SetCustomPosY(mobile ? -125f - topPad : defaultPhoneBtnPos.y);
        }

        if (chatButtonRect != null)
        {
            chatButtonRect.localScale = mobile ? new Vector3(1.26f, 1.26f, 1f) : defaultChatBtnScale;
            var sb = chatButtonRect.GetComponent<LLM_Minigame_SlideButton>();
            if (sb != null) sb.SetCustomPosY(mobile ? -265f - topPad : defaultChatBtnPos.y);
        }

        // keep canvas scaler proportional across desktop and landscape mobile
        if (rootCanvas != null)
        {
            var scaler = rootCanvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            if (scaler != null)
            {
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;
            }
        }

        if (dialogueBoxRect != null)
        {
            dialogueBoxRect.sizeDelta = mobile ? new Vector2(1040f, 268f) : defaultDialogueSize;
            dialogueBoxRect.anchoredPosition = mobile
                ? new Vector2(-168f - rightPad, -18f - topPad)
                : defaultDialoguePos;
        }

        if (trustRowRect != null)
        {
            trustRowRect.localScale = mobile ? new Vector3(0.96f, 0.96f, 1f) : defaultTrustScale;
            trustRowRect.anchoredPosition = mobile
                ? new Vector2(168f + leftPad, -168f)
                : defaultTrustPos;
        }

        if (presetPanelRect != null)
        {
            presetPanelRect.sizeDelta = mobile ? new Vector2(540f, 510f) : defaultPresetPanelSize;
        }

        float[] mobileY = { 150f, 0f, -150f };
        for (int i = 0; i < presetButtonRects.Count; i++)
        {
            RectTransform rt = presetButtonRects[i];
            if (rt == null) continue;
            if (mobile)
            {
                rt.anchoredPosition = new Vector2(0f, i < mobileY.Length ? mobileY[i] : 0f);
                rt.sizeDelta = new Vector2(464f, 132f);
            }
            else if (i < defaultPresetPositions.Count)
            {
                rt.anchoredPosition = defaultPresetPositions[i];
                rt.sizeDelta = defaultPresetSizes[i];
            }
        }

        if (sendButtonRect != null)
        {
            sendButtonRect.sizeDelta = mobile ? new Vector2(292f, 104f) : defaultSendSize;
        }
    }

    private Vector4 GetCanvasSafePadding()
    {
        if (Screen.width <= 0 || Screen.height <= 0) return Vector4.zero;

        Rect safe = Screen.safeArea;
        float canvasW = 1920f;
        float canvasH = 1080f;
        if (rootCanvas != null)
        {
            Rect cr = rootCanvas.GetComponent<RectTransform>().rect;
            if (cr.width > 10f && cr.height > 10f)
            {
                canvasW = cr.width;
                canvasH = cr.height;
            }
        }

        float left = (safe.xMin / Screen.width) * canvasW;
        float bottom = (safe.yMin / Screen.height) * canvasH;
        float right = ((Screen.width - safe.xMax) / Screen.width) * canvasW;
        float top = ((Screen.height - safe.yMax) / Screen.height) * canvasH;
        return new Vector4(left, bottom, right, top);
    }
}
