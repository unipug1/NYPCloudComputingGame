using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LLM_Minigame_UIController : MonoBehaviour
{
    [Header("controllers")]
    [SerializeField] private LLM_Minigame_FocusController focusController;
    [SerializeField] private LLM_Minigame_PropController propController;

    [Header("top right slide buttons")]
    [SerializeField] private LLM_Minigame_SlideButton phoneSlideButton;
    [SerializeField] private LLM_Minigame_SlideButton chatSlideButton;
    [SerializeField] private string chatButtonLetter = "R";
    [SerializeField] private Sprite phoneIcon;
    [SerializeField] private Sprite clipboardIcon;
    [SerializeField] private Sprite logIcon;

    [Header("custom keybinds")]
    [SerializeField] private KeyCode togglePropKey = KeyCode.Tab;
    [SerializeField] private KeyCode reviewDialogueKey = KeyCode.CapsLock;
    [SerializeField] private KeyCode phoneChoice1Key = KeyCode.Alpha1;
    [SerializeField] private KeyCode phoneChoice2Key = KeyCode.Alpha2;
    [SerializeField] private KeyCode phoneChoice3Key = KeyCode.Alpha3;

    [Header("hotkey prompt text")]
    [SerializeField] private TextMeshProUGUI hotkeyPromptText;
    [SerializeField] private CanvasGroup hotkeyPromptCanvasGroup;
    [SerializeField] private float hotkeyFadeDuration = 0.12f;

    [Header("player speech bubble")]
    [SerializeField] private LLM_Minigame_PlayerBubble playerBubble;

    [Header("clipboard inputs")]
    [SerializeField] private TMP_InputField playerInputField;
    [SerializeField] private Button sendButton;

    [Header("phone preset buttons")]
    [SerializeField] private Button[] presetButtons;
    [SerializeField] private TextMeshProUGUI[] presetButtonTexts;

    [Header("dialogue box & thinking")]
    [SerializeField] private TextMeshProUGUI dialogueText;
    [SerializeField] private Color thinkingColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    [SerializeField] private Color normalTextColor = new Color(0.1f, 0.1f, 0.1f, 1f);
    [SerializeField] private float thinkingDotSpeed = 0.35f;
    [SerializeField] private float typeSpeed = 0.03f;

    [Header("modals")]
    [SerializeField] private LLM_Minigame_SlideModal winModal;
    [SerializeField] private TextMeshProUGUI winTimeText;
    [SerializeField] private TextMeshProUGUI winTakeawayText;
    [SerializeField] private Button winRestartButton;

    [Header("audio toggle")]
    [SerializeField] private Toggle audioToggle;

    private Action<string> onPlayerSpeaks;
    private Action onRestartChosen;
    private Action onReviewRequested;
    private Action onTabPressedRequested;
    private Func<bool> canPlayerInteractCheck;

    private Coroutine typewriterRoutine;
    private Coroutine thinkingRoutine;
    private Coroutine hotkeyFadeRoutine;
    private bool isTyping = false;
    private bool skipTypingRequested = false;
    private bool isAutoTypingPreset = false;
    private TMP_Text winTitleText;
    private bool hasPastAnswer = false;
    private string fullCurrentLine = "";
    private LLM_Minigame_PresetOption[] currentPresets;

    private string previousInputText = "";
    private bool suppressTypingAudio = false;

    public string CurrentGuardDialogue => fullCurrentLine;
    public TMP_InputField PlayerInputField => playerInputField;
    public TMP_FontAsset DialogueFont => dialogueText != null ? dialogueText.font : null;
    public bool SuppressHotkeyPrompt { get; set; }

    private void Awake()
    {
        if (hotkeyPromptText != null && hotkeyPromptCanvasGroup == null)
        {
            hotkeyPromptCanvasGroup = hotkeyPromptText.GetComponent<CanvasGroup>();
            if (hotkeyPromptCanvasGroup == null)
            {
                hotkeyPromptCanvasGroup = hotkeyPromptText.gameObject.AddComponent<CanvasGroup>();
            }
        }

        if (hotkeyPromptCanvasGroup != null)
        {
            hotkeyPromptCanvasGroup.alpha = 0f;
        }

        if (phoneSlideButton != null)
        {
            if (phoneIcon != null) phoneSlideButton.SetIcon(phoneIcon);
            else phoneSlideButton.SetText("PHONE");
            phoneSlideButton.SnapOut();
        }

        if (chatSlideButton != null)
        {
            if (logIcon != null) chatSlideButton.SetIcon(logIcon);
            else chatSlideButton.SetText("LOG");
            chatSlideButton.SnapOut();
        }
    }

    public void Setup(
        Action<string> playerSpeakCallback, 
        Action restartCallback, 
        Action reviewCallback, 
        Action tabCallback, 
        Func<bool> canInteractCheck)
    {
        onPlayerSpeaks = playerSpeakCallback;
        onRestartChosen = restartCallback;
        onReviewRequested = reviewCallback;
        onTabPressedRequested = tabCallback;
        canPlayerInteractCheck = canInteractCheck;

        hasPastAnswer = false;
        isAutoTypingPreset = false;
        if (sendButton != null) sendButton.interactable = true;

        if (audioToggle != null)
        {
            // default to enabled
            audioToggle.isOn = true;
            audioToggle.onValueChanged.AddListener((isOn) =>
            {
                LLM_Minigame_AudioManager.Instance?.PlayButtonClick();
                LLM_Minigame_AudioManager.Instance?.SetAudioEnabled(isOn);
            });
        }

        if (sendButton != null) sendButton.onClick.AddListener(() =>
        {
            LLM_Minigame_AudioManager.Instance?.PlayButtonClick();
            OnSendClicked();
        });

        if (playerInputField != null)
        {
            playerInputField.characterLimit = 400;
            playerInputField.onSubmit.AddListener((text) => OnSendClicked());
            playerInputField.onValueChanged.AddListener(OnInputFieldValueChanged);

            // completely blocks the tab key from ever entering the text box
            playerInputField.onValidateInput += BlockTabCharacter;
        }

        // hook top-right slide buttons
        if (phoneSlideButton != null)
        {
            phoneSlideButton.AddClickListener(() =>
            {
                if (canPlayerInteractCheck != null && canPlayerInteractCheck.Invoke())
                {
                    LLM_Minigame_AudioManager.Instance?.PlayButtonClick();

                    if (playerInputField != null) playerInputField.DeactivateInputField();
                    onTabPressedRequested?.Invoke();
                }
            });
        }

        if (chatSlideButton != null)
        {
            chatSlideButton.AddClickListener(() =>
            {
                LLM_Minigame_AudioManager.Instance?.PlayButtonClick();

                if (canPlayerInteractCheck != null && canPlayerInteractCheck.Invoke() && hasPastAnswer)
                {
                    DeactivateInputField();
                    onReviewRequested?.Invoke();
                }
            });
        }

        // win restart button
        // win modal single back to map button
        if (winRestartButton != null)
        {
            winRestartButton.onClick.RemoveAllListeners();
            winRestartButton.onClick.AddListener(() =>
            {
                LLM_Minigame_AudioManager.Instance?.PlayButtonClick();
                if (QuestNavigator.Instance != null)
                    QuestNavigator.FinishQuest("LLM Game");
                else
                    onRestartChosen?.Invoke();
            });
            var lbl = winRestartButton.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null) lbl.text = "BACK TO MAP";
        }

        for (int i = 0; i < presetButtons.Length; i++)
        {
            int index = i;
            presetButtons[i].onClick.AddListener(() => OnPresetClicked(index));
        }

        playerInputField.onValueChanged.AddListener((val) => LLM_Minigame_AudioManager.Instance?.PlayKeystroke());
        UpdateHotkeyPrompt("");
    }

    private char BlockTabCharacter(string text, int charIndex, char addedChar)
    {
        // if the pressed key is Tab, discard it completely
        if (addedChar == '\t')
        {
            return '\0';
        }

        return addedChar;
    }

    private void Update()
    {
        // allow click or tap skip anytime and guard space or return when typing
        bool clickSkip = Input.GetMouseButtonDown(0);
        bool keySkip = !IsInputFieldFocused() && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return));
        if (isTyping && (clickSkip || keySkip))
        {
            skipTypingRequested = true;
            return;
        }

        // lock all input and sending while a phone preset is auto typing onto the clipboard
        if (isAutoTypingPreset) return;

        if (canPlayerInteractCheck == null || !canPlayerInteractCheck.Invoke())
        {
            if (playerInputField != null && playerInputField.isFocused)
            {
                playerInputField.DeactivateInputField();
            }
            return;
        }

        // tab switches between clipboard and phone
        if (Input.GetKeyDown(togglePropKey))
        {
            if (playerInputField != null)
            {
                playerInputField.DeactivateInputField();
            }

            onTabPressedRequested?.Invoke();
            return;
        }

        // capslock toggles review
        if (hasPastAnswer && Input.GetKeyDown(reviewDialogueKey))
        {
            DeactivateInputField();
            onReviewRequested?.Invoke();
            return;
        }

        // 1 2 3 keys on phone
        if (!propController.IsClipboardActive())
        {
            if (playerInputField != null && playerInputField.isFocused)
            {
                playerInputField.DeactivateInputField();
            }

            if (Input.GetKeyDown(phoneChoice1Key) || Input.GetKeyDown(KeyCode.Keypad1))
            {
                OnPresetClicked(0);
            }
            else if (Input.GetKeyDown(phoneChoice2Key) || Input.GetKeyDown(KeyCode.Keypad2))
            {
                OnPresetClicked(1);
            }
            else if (Input.GetKeyDown(phoneChoice3Key) || Input.GetKeyDown(KeyCode.Keypad3))
            {
                OnPresetClicked(2);
            }
        }
        else
        {
            if (playerInputField != null && playerInputField.isFocused)
            {
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    OnSendClicked();
                    return;
                }
            }

            // keep clipboard auto focused only on desktop so mobile keyboard only opens when tapping the input field directly
            if (!LLM_Minigame_MobileLayout.IsMobileMode && playerInputField != null && !playerInputField.isFocused)
            {
                playerInputField.ActivateInputField();
            }
        }
    }

    public bool IsInputFieldFocused()
    {
        return playerInputField != null && playerInputField.isFocused;
    }

    public void FocusInputFieldSafe()
    {
        StartCoroutine(DeferredFocusRoutine());
    }

    private IEnumerator DeferredFocusRoutine()
    {
        yield return null;

        if (playerInputField != null)
        {
            // temporarily suppress audio while cleaning rogue tabs
            suppressTypingAudio = true;
            playerInputField.text = playerInputField.text.Replace("\t", "");
            previousInputText = playerInputField.text;
            suppressTypingAudio = false;

            playerInputField.interactable = true;
            if (!LLM_Minigame_MobileLayout.IsMobileMode)
            {
                playerInputField.ActivateInputField();
                playerInputField.Select();
                playerInputField.caretPosition = playerInputField.text.Length;
            }
        }
    }

    public void DeactivateInputField()
    {
        if (playerInputField != null)
        {
            playerInputField.DeactivateInputField();
            playerInputField.interactable = false;
        }
    }

    // manages sliding in the top-right buttons when player turn starts
    public void ShowPlayerTurnButtons()
    {
        if (phoneSlideButton != null)
        {
            Sprite targetIcon = propController.IsClipboardActive() ? phoneIcon : clipboardIcon;
            if (targetIcon != null) phoneSlideButton.SetIcon(targetIcon);
            else phoneSlideButton.SetText(propController.IsClipboardActive() ? "PHONE" : "TYPE");
            phoneSlideButton.SlideIn();
        }

        // chat button only appears if player has already submitted an answer
        if (chatSlideButton != null)
        {
            if (hasPastAnswer)
            {
                if (logIcon != null) chatSlideButton.SetIcon(logIcon);
                else chatSlideButton.SetText("LOG");
                chatSlideButton.SlideIn();
            }
            else
            {
                chatSlideButton.SnapOut();
            }
        }
    }

    // slides out top-right buttons when ai talks or during review
    public void HidePlayerTurnButtons()
    {
        if (phoneSlideButton != null) phoneSlideButton.SlideOut();
        if (chatSlideButton != null) chatSlideButton.SlideOut();
    }

    public void UpdateHotkeyPrompt(string prompt)
    {
        if (hotkeyPromptText == null) return;
        if (SuppressHotkeyPrompt) prompt = "";

        if (hotkeyFadeRoutine != null)
        {
            StopCoroutine(hotkeyFadeRoutine);
        }

        hotkeyFadeRoutine = StartCoroutine(FadeHotkeyPromptRoutine(prompt));
    }

    private IEnumerator FadeHotkeyPromptRoutine(string newPrompt)
    {
        if (string.IsNullOrEmpty(newPrompt))
        {
            if (hotkeyPromptCanvasGroup != null && hotkeyPromptCanvasGroup.alpha > 0.01f)
            {
                float timer = 0f;
                float startAlpha = hotkeyPromptCanvasGroup.alpha;
                while (timer < hotkeyFadeDuration)
                {
                    timer += Time.deltaTime;
                    hotkeyPromptCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, timer / hotkeyFadeDuration);
                    yield return null;
                }
                hotkeyPromptCanvasGroup.alpha = 0f;
            }

            hotkeyPromptText.text = "";
            yield break;
        }

        if (hotkeyPromptCanvasGroup != null && hotkeyPromptCanvasGroup.alpha > 0.05f)
        {
            float timer = 0f;
            float startAlpha = hotkeyPromptCanvasGroup.alpha;
            while (timer < hotkeyFadeDuration * 0.5f)
            {
                timer += Time.deltaTime;
                hotkeyPromptCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, timer / (hotkeyFadeDuration * 0.5f));
                yield return null;
            }
        }

        hotkeyPromptText.text = newPrompt;

        if (hotkeyPromptCanvasGroup != null)
        {
            float timer = 0f;
            while (timer < hotkeyFadeDuration)
            {
                timer += Time.deltaTime;
                hotkeyPromptCanvasGroup.alpha = Mathf.Lerp(0f, 1f, timer / hotkeyFadeDuration);
                yield return null;
            }
            hotkeyPromptCanvasGroup.alpha = 1f;
        }
    }

    private void OnSendClicked()
    {
        if (isAutoTypingPreset) return;
        if (canPlayerInteractCheck != null && !canPlayerInteractCheck.Invoke()) return;

        string text = playerInputField.text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        hasPastAnswer = true;
        playerInputField.text = "";
        DeactivateInputField();
        onPlayerSpeaks?.Invoke(text);
    }

    private void OnPresetClicked(int index)
    {
        if (isAutoTypingPreset) return;
        if (canPlayerInteractCheck != null && !canPlayerInteractCheck.Invoke()) return;

        LLM_Minigame_AudioManager.Instance?.PlayButtonClick();

        if (currentPresets != null && index < currentPresets.Length)
        {
            // lock send button and input until phone preset finishes typing onto clipboard
            isAutoTypingPreset = true;
            if (sendButton != null) sendButton.interactable = false;
            DeactivateInputField();
            UpdateHotkeyPrompt("");
            string fullSentence = currentPresets[index].fullDialogue;
            propController.SelectPhonePresetToClipboard(fullSentence, playerInputField, () =>
            {
                isAutoTypingPreset = false;
                if (sendButton != null) sendButton.interactable = true;
                RefreshPromptState();
            });
        }
    }

    public void ExecutePropToggle()
    {
        UpdateHotkeyPrompt("");

        // animate the phone button swap: slides out, swaps icon/text, bounces back in
        Sprite nextIcon = propController.IsClipboardActive() ? clipboardIcon : phoneIcon;
        string nextLetter = propController.IsClipboardActive() ? "TYPE" : "PHONE";
        if (phoneSlideButton != null)
        {
            if (nextIcon != null) phoneSlideButton.SwapIconWithAnimation(nextIcon);
            else phoneSlideButton.SwapTextWithAnimation(nextLetter);
        }

        propController.ToggleProps(() =>
        {
            if (propController.IsClipboardActive())
            {
                FocusInputFieldSafe();
            }
            else
            {
                DeactivateInputField();
            }

            RefreshPromptState();
        });
    }

    public void RefreshPromptState()
    {
        if (SuppressHotkeyPrompt)
        {
            UpdateHotkeyPrompt("");
            return;
        }
        string toggleLabel = GetCleanKeyName(togglePropKey);
        string reviewLabel = GetCleanKeyName(reviewDialogueKey);
        string c1 = GetCleanKeyName(phoneChoice1Key);
        string c3 = GetCleanKeyName(phoneChoice3Key);

        string pastLine = hasPastAnswer ? "\n<color=#E8505B>[" + reviewLabel + "]</color> Past" : "";

        if (propController.IsClipboardActive())
        {
            UpdateHotkeyPrompt("<color=#F5C04A>[ENTER]</color> Send\n<color=#3DDC97>[" + toggleLabel + "]</color> Phone Ideas" + pastLine);
        }
        else
        {
            UpdateHotkeyPrompt("<color=#FFE600>[" + c1 + "-" + c3 + "]</color> Pick\n<color=#00F0FF>[" + toggleLabel + "]</color> Board" + pastLine);
        }
    }

    public void ShowReviewPrompt()
    {
        UpdateHotkeyPrompt("<color=#FFE600>[CLICK]</color> Close");
    }

    public void ShowContinuePrompt()
    {
        UpdateHotkeyPrompt("<color=#FFE600>[CLICK]</color> Next");
    }

    private string GetCleanKeyName(KeyCode key)
    {
        switch (key)
        {
            case KeyCode.Alpha1: return "1";
            case KeyCode.Alpha2: return "2";
            case KeyCode.Alpha3: return "3";
            case KeyCode.Return: case KeyCode.KeypadEnter: return "ENTER";
            case KeyCode.CapsLock: return "CAPS";
            case KeyCode.Tab: return "TAB";
            case KeyCode.Space: return "SPACE";
            default: return key.ToString().ToUpper();
        }
    }

    public void SetPresets(LLM_Minigame_PresetOption[] presets)
    {
        currentPresets = presets;

        for (int i = 0; i < presetButtonTexts.Length; i++)
        {
            if (presets != null && i < presets.Length)
            {
                presetButtonTexts[i].text = presets[i].summaryText;
            }
        }
    }

    public void SetThinking(bool thinking)
    {
        if (sendButton != null) sendButton.interactable = !thinking;
        if (playerInputField != null) playerInputField.interactable = !thinking;

        for (int i = 0; i < presetButtons.Length; i++)
        {
            presetButtons[i].interactable = !thinking;
        }

        if (thinking)
        {
            if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);
            if (thinkingRoutine != null) StopCoroutine(thinkingRoutine);

            thinkingRoutine = StartCoroutine(ThinkingDotsRoutine());
        }
        else
        {
            if (thinkingRoutine != null)
            {
                StopCoroutine(thinkingRoutine);
                thinkingRoutine = null;
            }
        }
    }

    private IEnumerator ThinkingDotsRoutine()
    {
        dialogueText.color = thinkingColor;
        int dotCount = 1;

        while (true)
        {
            if (dotCount == 1) dialogueText.text = "Thinking.";
            else if (dotCount == 2) dialogueText.text = "Thinking..";
            else dialogueText.text = "Thinking...";

            dotCount++;
            if (dotCount > 3) dotCount = 1;

            yield return new WaitForSeconds(thinkingDotSpeed);
        }
    }

    public void DisplayGuardDialogue(string speech, Action onComplete)
    {
        if (thinkingRoutine != null)
        {
            StopCoroutine(thinkingRoutine);
            thinkingRoutine = null;
        }

        dialogueText.color = normalTextColor;
        fullCurrentLine = speech;

        if (typewriterRoutine != null)
        {
            StopCoroutine(typewriterRoutine);
        }
        typewriterRoutine = StartCoroutine(TypewriterRoutine(speech, onComplete));
    }

    private IEnumerator TypewriterRoutine(string speech, Action onComplete)
    {
        isTyping = true;
        skipTypingRequested = false;
        dialogueText.text = speech;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();

        int totalVisibleCharacters = dialogueText.textInfo.characterCount;
        float speed = typeSpeed > 0f ? typeSpeed : 0.03f;
        int currentVisible = 0;

        while (currentVisible < totalVisibleCharacters)
        {
            if (skipTypingRequested)
            {
                dialogueText.maxVisibleCharacters = totalVisibleCharacters;
                break;
            }

            currentVisible++;
            dialogueText.maxVisibleCharacters = currentVisible;

            // play voice blip on non-whitespace characters
            char c = dialogueText.textInfo.characterInfo[currentVisible - 1].character;
            if (!char.IsWhiteSpace(c))
            {
                LLM_Minigame_AudioManager.Instance?.PlayVoiceBlip();
            }

            float elapsed = 0f;
            while (elapsed < speed)
            {
                if (skipTypingRequested) break;
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        isTyping = false;
        skipTypingRequested = false;
        onComplete?.Invoke();
    }

    public void DisplayGuardDialogueInstant(string speech)
    {
        if (typewriterRoutine != null)
        {
            StopCoroutine(typewriterRoutine);
            typewriterRoutine = null;
        }
        isTyping = false;
        if (thinkingRoutine != null)
        {
            StopCoroutine(thinkingRoutine);
            thinkingRoutine = null;
        }

        dialogueText.color = normalTextColor;
        fullCurrentLine = speech;
        dialogueText.text = speech;
        dialogueText.ForceMeshUpdate();
        dialogueText.maxVisibleCharacters = dialogueText.textInfo.characterCount;
    }

    public void OnDialogueBoxClicked(Action onComplete)
    {
        if (isTyping)
        {
            StopCoroutine(typewriterRoutine);
            dialogueText.text = fullCurrentLine;
            dialogueText.ForceMeshUpdate();
            dialogueText.maxVisibleCharacters = dialogueText.textInfo.characterCount;
            isTyping = false;
            onComplete?.Invoke();
        }
    }

    public void ShowWinModal(string timeFormatted)
    {
        HidePlayerTurnButtons();

        // create bold success title in the top area of the win modal
        if (winModal != null && winTitleText == null)
        {
            Transform existingTitle = winModal.transform.Find("WinSuccessTitle");
            if (existingTitle != null)
            {
                winTitleText = existingTitle.GetComponent<TMP_Text>();
            }
            else
            {
                var tgo = new GameObject("WinSuccessTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
                tgo.transform.SetParent(winModal.transform, false);
                winTitleText = tgo.GetComponent<TextMeshProUGUI>();
            }
        }

        if (winTitleText != null)
        {
            if (winTimeText != null && winTimeText.font != null) winTitleText.font = winTimeText.font;
            winTitleText.text = "SUCCESS!";
            winTitleText.fontSize = 54f;
            winTitleText.fontStyle = FontStyles.Bold;
            winTitleText.alignment = TextAlignmentOptions.Center;
            winTitleText.color = new Color32(56, 242, 139, 255);
            winTitleText.enableAutoSizing = false;
            var titleRt = winTitleText.rectTransform;
            titleRt.anchorMin = new Vector2(0.5f, 1f);
            titleRt.anchorMax = new Vector2(0.5f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.sizeDelta = new Vector2(480f, 68f);
            titleRt.anchoredPosition = new Vector2(0f, -44f);
        }

        if (winTimeText != null)
        {
            winTimeText.text = "Time Taken: " + timeFormatted;
            winTimeText.enableAutoSizing = false;
            winTimeText.fontSize = 28f;
            winTimeText.alignment = TextAlignmentOptions.Center;
            var timeRt = winTimeText.rectTransform;
            timeRt.anchorMin = new Vector2(0.5f, 1f);
            timeRt.anchorMax = new Vector2(0.5f, 1f);
            timeRt.pivot = new Vector2(0.5f, 1f);
            timeRt.sizeDelta = new Vector2(480f, 44f);
            timeRt.anchoredPosition = new Vector2(0f, -118f);
        }

        if (winTakeawayText != null)
            winTakeawayText.text = "Clear, honest context helps an AI understand your request faster. Real cloud AI apps rely on good prompts and reliable cloud servers!";

        // keep only the single back to map button visible and placed cleanly at the bottom of the win modal
        if (winModal != null && winRestartButton != null)
        {
            var allBtns = winModal.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < allBtns.Length; i++)
            {
                if (allBtns[i] != null && allBtns[i] != winRestartButton)
                    allBtns[i].gameObject.SetActive(false);
            }
            var lbl = winRestartButton.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = "BACK TO MAP";
                lbl.enableAutoSizing = false;
                lbl.fontSize = 24f;
            }

            var btnRt = winRestartButton.GetComponent<RectTransform>();
            if (btnRt != null)
            {
                btnRt.anchorMin = new Vector2(0.5f, 0f);
                btnRt.anchorMax = new Vector2(0.5f, 0f);
                btnRt.pivot = new Vector2(0.5f, 0f);
                btnRt.sizeDelta = new Vector2(280f, 64f);
                btnRt.anchoredPosition = new Vector2(0f, 44f);
            }

            if (winTakeawayText != null)
            {
                var txtRt = winTakeawayText.rectTransform;
                if (txtRt != null)
                {
                    if (Mathf.Approximately(txtRt.anchorMin.y, txtRt.anchorMax.y))
                    {
                        txtRt.anchoredPosition = new Vector2(txtRt.anchoredPosition.x, -12f);
                    }
                    else
                    {
                        txtRt.offsetMin = new Vector2(txtRt.offsetMin.x, Mathf.Max(txtRt.offsetMin.y, 132f));
                        txtRt.offsetMax = new Vector2(txtRt.offsetMax.x, Mathf.Min(txtRt.offsetMax.y, -172f));
                    }
                }
            }
        }

        winModal.SlideIn();
    }

    public void ForceHideAllModals()
    {
        if (winModal != null) winModal.SnapHidden();
    }

    public void ClearAll()
    {
        hasPastAnswer = false;
        isAutoTypingPreset = false;
        if (sendButton != null) sendButton.interactable = true;

        if (thinkingRoutine != null) StopCoroutine(thinkingRoutine);
        if (typewriterRoutine != null) StopCoroutine(typewriterRoutine);

        dialogueText.text = "";
        if (playerInputField != null) playerInputField.text = "";
        DeactivateInputField();
        UpdateHotkeyPrompt("");
        HidePlayerTurnButtons();

        // forcefully closes win and attempt modals on reset
        ForceHideAllModals();
    }

    private void OnInputFieldValueChanged(string newText)
    {
        if (suppressTypingAudio) return;

        // never play typing audio if clipboard is not the active prop
        if (propController == null || !propController.IsClipboardActive())
        {
            previousInputText = newText;
            return;
        }

        // only play audio if a character was actually added (not deleted or wiped to empty)
        if (newText.Length > previousInputText.Length)
        {
            char lastChar = newText[newText.Length - 1];

            // strictly ignore tabs, enters, and newlines
            if (lastChar != '\t' && lastChar != '\n' && lastChar != '\r')
            {
                LLM_Minigame_AudioManager.Instance?.PlayKeystroke();
            }
        }

        previousInputText = newText;
    }
}
