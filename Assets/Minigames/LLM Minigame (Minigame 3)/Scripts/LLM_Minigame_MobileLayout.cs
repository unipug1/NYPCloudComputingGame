using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
            return Application.isMobilePlatform;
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

    private readonly List<GameObject> hotkeyBadges = new List<GameObject>();
    private readonly List<RectTransform> presetButtonRects = new List<RectTransform>();
    private readonly List<Vector2> defaultPresetPositions = new List<Vector2>();
    private readonly List<Vector2> defaultPresetSizes = new List<Vector2>();

    private Vector2 defaultPresetPanelSize;
    private Vector2 defaultSendSize;
    private Vector2 defaultDialoguePos;
    private Vector2 defaultTrustPos;
    private Vector3 defaultPhoneBtnScale = Vector3.one;
    private Vector3 defaultChatBtnScale = Vector3.one;
    private bool cachedDefaults = false;

    private GameObject pinnedReplyStrip;
    private RectTransform pinnedReplyRect;
    private TextMeshProUGUI pinnedReplyText;
    private bool lastAppliedMobile = false;
    private Rect lastSafeArea = Rect.zero;
    private int lastScreenW = 0;
    private int lastScreenH = 0;

    private static readonly Regex RichTagRegex = new Regex("<.*?>", RegexOptions.Compiled);

    private void Awake()
    {
        ResolveReferences();
        CacheDefaults();
        BuildPinnedReplyStrip();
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

        UpdatePinnedReplyStrip();
    }

    private void ResolveReferences()
    {
        if (uiController == null) uiController = FindFirstObjectByType<LLM_Minigame_UIController>();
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

        if (phoneButtonRect != null) defaultPhoneBtnScale = phoneButtonRect.localScale;
        if (chatButtonRect != null) defaultChatBtnScale = chatButtonRect.localScale;
        if (presetPanelRect != null) defaultPresetPanelSize = presetPanelRect.sizeDelta;
        if (sendButtonRect != null) defaultSendSize = sendButtonRect.sizeDelta;
        if (dialogueBoxRect != null) defaultDialoguePos = dialogueBoxRect.anchoredPosition;
        if (trustRowRect != null) defaultTrustPos = trustRowRect.anchoredPosition;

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

        for (int i = 0; i < hotkeyBadges.Count; i++)
        {
            if (hotkeyBadges[i] != null) hotkeyBadges[i].SetActive(!mobile);
        }

        if (phoneButtonRect != null)
        {
            phoneButtonRect.localScale = mobile ? new Vector3(1.34f, 1.34f, 1f) : defaultPhoneBtnScale;
        }
        if (chatButtonRect != null)
        {
            chatButtonRect.localScale = mobile ? new Vector3(1.34f, 1.34f, 1f) : defaultChatBtnScale;
        }

        if (presetPanelRect != null)
        {
            presetPanelRect.sizeDelta = mobile ? new Vector2(490f, 490f) : defaultPresetPanelSize;
        }

        float[] mobileY = { 142f, 0f, -142f };
        for (int i = 0; i < presetButtonRects.Count; i++)
        {
            RectTransform rt = presetButtonRects[i];
            if (rt == null) continue;
            if (mobile)
            {
                rt.anchoredPosition = new Vector2(0f, i < mobileY.Length ? mobileY[i] : 0f);
                rt.sizeDelta = new Vector2(416f, 124f);
            }
            else if (i < defaultPresetPositions.Count)
            {
                rt.anchoredPosition = defaultPresetPositions[i];
                rt.sizeDelta = defaultPresetSizes[i];
            }
        }

        if (sendButtonRect != null)
        {
            sendButtonRect.sizeDelta = mobile ? new Vector2(256f, 92f) : defaultSendSize;
        }

        ApplySafeAreaInsets(mobile);
    }

    private void ApplySafeAreaInsets(bool mobile)
    {
        Vector4 pad = GetCanvasSafePadding();
        float topPad = mobile ? pad.w : 0f;
        float leftPad = mobile ? pad.x : 0f;
        float rightPad = mobile ? pad.z : 0f;

        if (dialogueBoxRect != null)
        {
            dialogueBoxRect.anchoredPosition = defaultDialoguePos + new Vector2(-rightPad, -topPad);
        }

        if (trustRowRect != null)
        {
            trustRowRect.anchoredPosition = defaultTrustPos + new Vector2(leftPad, 0f);
        }

        if (pinnedReplyRect != null)
        {
            pinnedReplyRect.anchoredPosition = new Vector2(0f, -14f - pad.w);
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

    private void BuildPinnedReplyStrip()
    {
        if (pinnedReplyStrip != null || rootCanvas == null) return;

        pinnedReplyStrip = new GameObject("MobilePinnedReplyStrip", typeof(RectTransform), typeof(Image), typeof(Outline));
        pinnedReplyStrip.transform.SetParent(rootCanvas.transform, false);
        pinnedReplyStrip.transform.SetAsLastSibling();

        pinnedReplyRect = pinnedReplyStrip.GetComponent<RectTransform>();
        pinnedReplyRect.anchorMin = new Vector2(0.5f, 1f);
        pinnedReplyRect.anchorMax = new Vector2(0.5f, 1f);
        pinnedReplyRect.pivot = new Vector2(0.5f, 1f);
        pinnedReplyRect.sizeDelta = new Vector2(1260f, 118f);
        pinnedReplyRect.anchoredPosition = new Vector2(0f, -14f);

        Image bg = pinnedReplyStrip.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.08f, 0.14f, 0.94f);
        bg.raycastTarget = false;

        Outline border = pinnedReplyStrip.GetComponent<Outline>();
        border.effectColor = new Color(0.24f, 0.86f, 0.59f, 0.85f);
        border.effectDistance = new Vector2(3f, -3f);

        GameObject textObj = new GameObject("PinnedReplyText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(pinnedReplyStrip.transform, false);

        RectTransform tr = textObj.GetComponent<RectTransform>();
        tr.anchorMin = Vector2.zero;
        tr.anchorMax = Vector2.one;
        tr.offsetMin = new Vector2(24f, 12f);
        tr.offsetMax = new Vector2(-24f, -12f);

        pinnedReplyText = textObj.GetComponent<TextMeshProUGUI>();
        pinnedReplyText.fontSize = 30f;
        pinnedReplyText.color = Color.white;
        pinnedReplyText.alignment = TextAlignmentOptions.MidlineLeft;
        pinnedReplyText.enableWordWrapping = true;
        pinnedReplyText.overflowMode = TextOverflowModes.Ellipsis;
        pinnedReplyText.maxVisibleLines = 2;
        pinnedReplyText.raycastTarget = false;

        TMP_FontAsset gameFont = uiController != null ? uiController.DialogueFont : null;
        if (gameFont == null) gameFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (gameFont != null) pinnedReplyText.font = gameFont;

        pinnedReplyStrip.SetActive(false);
    }

    private void UpdatePinnedReplyStrip()
    {
        if (pinnedReplyStrip == null || uiController == null) return;

        bool keyboardOrInputActive = uiController.IsInputFieldFocused() || TouchScreenKeyboard.visible;
        bool shouldShow = IsMobileMode && keyboardOrInputActive && !string.IsNullOrEmpty(uiController.CurrentGuardDialogue);

        if (pinnedReplyStrip.activeSelf != shouldShow)
        {
            pinnedReplyStrip.SetActive(shouldShow);
        }

        if (shouldShow && pinnedReplyText != null)
        {
            string cleanLine = RichTagRegex.Replace(uiController.CurrentGuardDialogue, "");
            pinnedReplyText.text = "<color=#3DDC97><b>MR. TAN:</b></color> " + cleanLine;
        }
    }
}
