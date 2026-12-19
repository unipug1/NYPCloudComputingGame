using System.Collections.Generic;
using UnityEngine;

public enum LLM_Minigame_State
{
    IntroWarning,
    NPCSpeaking,
    PlayerInput,
    PlayerSpeaking,
    NPCThinking,
    DeadEndModal,
    ResetConfirmModal,
    GameWonModal,
    TransitionLock
}

public class LLM_Minigame_Manager : MonoBehaviour
{
    [Header("controllers")]
    [SerializeField] private LLM_Minigame_ServiceBridge bridge;
    [SerializeField] private LLM_Minigame_UIController uiController;
    [SerializeField] private LLM_Minigame_TrustMeter trustMeter;
    [SerializeField] private LLM_Minigame_CharacterView characterView;
    [SerializeField] private LLM_Minigame_FocusController focusController;
    [SerializeField] private LLM_Minigame_PropController propController;
    [SerializeField] private LLM_Minigame_PlayerBubble playerBubble;

    [Header("rainbow reason text")]
    [SerializeField] private LLM_Minigame_RainbowText rainbowReasonText;

    [Header("modals")]
    [SerializeField] private LLM_Minigame_DeadEndModal deadEndModal;
    [SerializeField] private LLM_Minigame_ResetConfirmModal resetConfirmModal;

    [Header("intro and screen transitions")]
    [SerializeField] private LLM_Minigame_WarningBar warningBar;
    [SerializeField] private LLM_Minigame_ScreenFader screenFader;

    [Header("telemetry")]
    [SerializeField] private LLM_Minigame_Telemetry telemetry;

    [Header("settings")]
    [SerializeField] private int maxAttempts = 5;

    [Header("difficulty (Open House: slightly harder than the first easy mode)")]
    [Tooltip("Trust gains are multiplied by this, and are at least Min Gain")]
    [SerializeField] private float gainMultiplier = 1.2f;
    [SerializeField] private float minGain = 10f;
    [Tooltip("Trust losses are multiplied by this (0.5 = half)")]
    [SerializeField] private float lossMultiplier = 0.75f;
    [Tooltip("No dead end before this many answers")]
    [SerializeField] private int noDeadEndBeforeTurn = 4;
    private int turnCount;

    private LLM_Minigame_State currentState;
    private LLM_Minigame_State stateBeforeConfirm;

    private string currentLockedReason = "";
    private float elapsedTime = 0f;
    private bool isTimerRunning = false;
    private string lastSubmittedPlayerText = "";
    private bool isReviewOpen = false;

    private bool isFirstBoot = true;
    private bool deadEndIgnoredThisSession = false;
    private bool receivedStreamedDialogue = false;

    private void Start()
    {
        isFirstBoot = true;
        uiController.Setup(
            OnPlayerSubmittedAnswer,
            OnRestartConfirmed,
            OnReviewToggleRequested,
            OnTabRequested,
            CanPlayerInteract
        );

        StartNewGame();
    }

    private void Update()
    {
        if (isTimerRunning)
        {
            elapsedTime += Time.deltaTime;
        }

        if (Input.GetKeyDown(KeyCode.R) && !uiController.IsInputFieldFocused() && currentState != LLM_Minigame_State.TransitionLock)
        {
            RequestResetConfirmation();
        }
    }

    public bool CanPlayerInteract()
    {
        if (currentState != LLM_Minigame_State.PlayerInput) return false;
        if (propController != null && propController.IsAnimating()) return false;
        if (playerBubble != null && playerBubble.IsAnimating()) return false;
        if (focusController != null && focusController.IsAnimating()) return false;
        return true;
    }

    public void StartNewGame()
    {
        ResetStateAndBoards();

        SetState(LLM_Minigame_State.IntroWarning);
        if (isFirstBoot)
        {
            string helpBody = LLM_Minigame_MobileLayout.IsMobileMode
                ? "WEI LI crashed inside the Server Room. Convince <b>Mr. Tan</b> to let you reboot him by filling the <color=#3DDC97>TRUST meter</color> to 100%.\n\n• Tap quick replies on the <color=#F5C04A>Phone</color> or tap <color=#F5C04A>TYPE</color> to write your own reply."
                : "WEI LI crashed inside the Server Room. Convince <b>Mr. Tan</b> to let you reboot him by filling the <color=#3DDC97>TRUST meter</color> to 100%.\n\n• Type on the <color=#F5C04A>Clipboard</color>, or press <color=#F5C04A>Tab</color> for Phone quick replies.\n• Click or press <color=#F5C04A>Space</color> to skip typing.";

            OHPopup.Show(
                "HOW TO PLAY",
                helpBody,
                null, 0f, 0f, "Start", BeginIntroWarning
            );
        }
        else
        {
            BeginIntroWarning();
        }
    }

    private void BeginIntroWarning()
    {
        // Intro banner removed; go straight into opening dialogue after HOW TO PLAY
        OnWarningComplete();
    }

    private void ResetStateAndBoards()
    {
        isTimerRunning = false;
        elapsedTime = 0f;
        lastSubmittedPlayerText = "";
        isReviewOpen = false;
        deadEndIgnoredThisSession = false;
        receivedStreamedDialogue = false;
        turnCount = 0;

        if (telemetry != null) telemetry.StartNewSession();

        bridge.ResetSteps();
        trustMeter.ResetTrust();
        uiController.ClearAll();

        currentLockedReason = "";
        if (rainbowReasonText != null) rainbowReasonText.SetReasonTag("");
        if (deadEndModal != null) deadEndModal.SnapClosed();
        if (resetConfirmModal != null) resetConfirmModal.SnapClosed();
        if (playerBubble != null) playerBubble.SnapClosed();

        characterView.ResetCharacter("Neutral");
        propController.SetupInitialState(LLM_Minigame_MobileLayout.IsMobileMode);
        focusController.SnapToNPCFocus();
    }

    private void OnWarningComplete()
    {
        isTimerRunning = true;

        LLM_Minigame_ResponseData openingData = bridge.GetInstantOpeningLine();

        characterView.ApplyEmotion(openingData.emotionKey);
        uiController.SetPresets(openingData.presetOptions);

        SetState(LLM_Minigame_State.NPCSpeaking);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        if (isFirstBoot)
        {
            isFirstBoot = false;
            uiController.DisplayGuardDialogue(openingData.guardDialogue, OnOpeningDialogueFinished);
        }
        else
        {
            uiController.DisplayGuardDialogueInstant(openingData.guardDialogue);
            OnOpeningDialogueFinished();
        }
    }

    private void OnOpeningDialogueFinished()
    {
        SetState(LLM_Minigame_State.PlayerInput);
        focusController.TransitionToPlayerFocus();

        LLM_Minigame_AudioManager.Instance?.PlayPlayerTurnStart();

        propController.TransitionUnavailableToActive(() =>
        {
            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }

            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();
        });
    }

    private void OnPlayerSubmittedAnswer(string spokenDialogue)
    {
        if (!CanPlayerInteract()) return;

        lastSubmittedPlayerText = spokenDialogue;
        SetState(LLM_Minigame_State.PlayerSpeaking);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        propController.SwitchOutActiveProp(() =>
        {
            playerBubble.ShowPlayerDialogue(spokenDialogue, true);

            SetState(LLM_Minigame_State.NPCThinking);
            focusController.TransitionToNPCFocus();
            uiController.SetThinking(true);
            receivedStreamedDialogue = false;

            float currentTrust = trustMeter != null ? trustMeter.GetCurrentTrust() : 10f;
            bridge.SendPlayerMessage(lastSubmittedPlayerText, currentTrust, currentLockedReason,
                OnGuardResponseReceived, OnGuardDialogueStreaming, OnGuardStreamReset);
        });
    }

    private void OnGuardDialogueStreaming(string dialogue)
    {
        if (currentState != LLM_Minigame_State.NPCThinking) return;
        receivedStreamedDialogue = true;
        uiController.DisplayGuardDialogueInstant(dialogue);
    }

    private void OnGuardStreamReset()
    {
        if (currentState != LLM_Minigame_State.NPCThinking) return;
        receivedStreamedDialogue = false;
        uiController.SetThinking(true);
    }

    private void OnGuardResponseReceived(LLM_Minigame_ResponseData response)
    {
        uiController.SetThinking(false);
        characterView.ApplyEmotion(response.emotionKey);

        if (!string.IsNullOrEmpty(response.reasonTag))
        {
            currentLockedReason = response.reasonTag;
            if (rainbowReasonText != null) rainbowReasonText.SetReasonTag(currentLockedReason);
        }

        if (response.presetOptions != null && response.presetOptions.Length > 0)
        {
            uiController.SetPresets(MergeCollectedCluePresets(response.presetOptions));
        }

        // easy mode: bigger gains, smaller losses, no early dead ends
        turnCount++;
        if (response.trustChange > 0f) response.trustChange = Mathf.Max(minGain, response.trustChange * gainMultiplier);
        else if (response.trustChange < 0f) response.trustChange *= lossMultiplier;
        if (turnCount >= 8 && response.trustChange >= 0f) response.trustChange += 10f;     // still going after 8 answers: help them over the line
        if (response.isDeadEnd && turnCount < noDeadEndBeforeTurn) response.isDeadEnd = false;
        trustMeter.ChangeTrust(response.trustChange);

        if (telemetry != null)
        {
            string modeUsed = propController.IsClipboardActive() ? "Clipboard" : "Phone";
            bool won = (trustMeter.GetCurrentTrust() >= 100f);

            telemetry.RecordTurn(
                inputMode: modeUsed,
                playerText: lastSubmittedPlayerText,
                reasonTag: currentLockedReason,
                guardReply: response.guardDialogue,
                emotionKey: response.emotionKey,
                trustDelta: response.trustChange,
                totalTrust: trustMeter.GetCurrentTrust(),
                isDeadEnd: response.isDeadEnd,
                deadEndReason: response.deadEndReason,
                hasWon: won
            );
        }

        SetState(LLM_Minigame_State.NPCSpeaking);

        System.Action onDialogueFinished = () =>
        {
            if (response.isDeadEnd && !deadEndIgnoredThisSession)
            {
                TriggerDeadEndModal(response.deadEndReason);
            }
            else
            {
                uiController.ShowContinuePrompt();
                playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
            }
        };
        if (receivedStreamedDialogue)
        {
            uiController.DisplayGuardDialogueInstant(response.guardDialogue);
            onDialogueFinished();
        }
        else uiController.DisplayGuardDialogue(response.guardDialogue, onDialogueFinished);
    }

    private void TriggerDeadEndModal(string deadEndExplanation)
    {
        SetState(LLM_Minigame_State.DeadEndModal);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        LLM_Minigame_AudioManager.Instance?.PlayDeadEnd();

        string explanation = string.IsNullOrEmpty(deadEndExplanation) 
            ? "Your story has fallen apart. Mr. Tan caught you in a contradiction." 
            : deadEndExplanation;

        deadEndModal.ShowModal(
            explanation,
            onContinue: () =>
            {
                deadEndIgnoredThisSession = true;
                deadEndModal.HideModal(() =>
                {
                    uiController.ShowContinuePrompt();
                    playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
                });
            },
            onRestart: () =>
            {
                deadEndModal.HideModal(() =>
                {
                    OnRestartConfirmed();
                });
            }
        );
    }

    private void OnPlayerBubbleDismissed()
    {
        uiController.UpdateHotkeyPrompt("");

        if (trustMeter.GetCurrentTrust() >= 100f)
        {
            TriggerWin();
            return;
        }

        SetState(LLM_Minigame_State.PlayerInput);
        focusController.TransitionToPlayerFocus();
        propController.SwitchInActiveProp(() =>
        {
            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }

            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();
        });
    }

    public void OnTabRequested()
    {
        if (isReviewOpen || !CanPlayerInteract()) return;
        uiController.ExecutePropToggle();
    }

    public void OnReviewToggleRequested()
    {
        if (!CanPlayerInteract()) return;

        if (isReviewOpen)
        {
            if (playerBubble != null && playerBubble.IsAnimating()) return;
            CloseReview();
            return;
        }

        if (string.IsNullOrEmpty(lastSubmittedPlayerText)) return;

        isReviewOpen = true;
        uiController.DeactivateInputField();
        uiController.UpdateHotkeyPrompt("");

        // slide out top right buttons when reviewing dialogue
        uiController.HidePlayerTurnButtons();

        propController.TransitionActiveToUnavailable(() =>
        {
            playerBubble.ReopenForReview(
                onClosed: () =>
                {
                    FinishClosingReview();
                },
                onSettled: () =>
                {
                    uiController.ShowReviewPrompt();
                }
            );
        });
    }

    private void CloseReview()
    {
        if (!isReviewOpen) return;
        isReviewOpen = false;

        uiController.UpdateHotkeyPrompt("");
        playerBubble.DismissBubble();
    }

    private void FinishClosingReview()
    {
        isReviewOpen = false;
        uiController.UpdateHotkeyPrompt("");

        propController.TransitionUnavailableToActive(() =>
        {
            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }

            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();
        });
    }

    public void RequestResetConfirmation()
    {
        if (currentState == LLM_Minigame_State.ResetConfirmModal || currentState == LLM_Minigame_State.TransitionLock)
        {
            return;
        }

        stateBeforeConfirm = currentState;
        SetState(LLM_Minigame_State.ResetConfirmModal);
        uiController.UpdateHotkeyPrompt("");
        uiController.HidePlayerTurnButtons();

        if (resetConfirmModal != null)
        {
            resetConfirmModal.Show(
                confirmCallback: OnRestartConfirmed,
                cancelCallback: OnRestartCancelled
            );
        }
        else
        {
            OnRestartConfirmed();
        }
    }

    private void OnRestartConfirmed()
    {
        if (resetConfirmModal != null) resetConfirmModal.SnapClosed();

        SetState(LLM_Minigame_State.TransitionLock);

        if (screenFader != null)
        {
            screenFader.DoFullTransition(
                onBlack: () =>
                {
                    ResetStateAndBoards();
                },
                onFinished: () =>
                {
                    SetState(LLM_Minigame_State.IntroWarning);
                    if (warningBar != null)
                    {
                        warningBar.PlayWarning(OnWarningComplete);
                    }
                    else
                    {
                        OnWarningComplete();
                    }
                }
            );
        }
        else
        {
            StartNewGame();
        }
    }

    private void OnRestartCancelled()
    {
        if (resetConfirmModal != null) resetConfirmModal.Hide();
        SetState(stateBeforeConfirm);

        if (currentState == LLM_Minigame_State.PlayerInput)
        {
            uiController.RefreshPromptState();
            uiController.ShowPlayerTurnButtons();

            if (propController.IsClipboardActive())
            {
                uiController.FocusInputFieldSafe();
            }
        }
    }

    private void TriggerWin()
    {
        isTimerRunning = false;
        SetState(LLM_Minigame_State.GameWonModal);

        LLM_Minigame_AudioManager.Instance?.PlayGameWin();
        // open house game: mark the LLM quest done (progress bar + quest panel). Use BACK TO MAP to return.
        if (QuestManager.Instance != null) QuestManager.Instance.CompleteQuest("LLM Game");

        int minutes = Mathf.FloorToInt(elapsedTime / 60f);
        int seconds = Mathf.FloorToInt(elapsedTime % 60f);
        string formattedTime = string.Format("{0:00}:{1:00}", minutes, seconds);

        uiController.ShowWinModal(formattedTime);
    }

    public void OnDialogueBoxClicked()
    {
        if (currentState == LLM_Minigame_State.NPCSpeaking)
        {
            if (isFirstBoot)
            {
                uiController.OnDialogueBoxClicked(OnOpeningDialogueFinished);
            }
            else
            {
                uiController.OnDialogueBoxClicked(() =>
                {
                    uiController.ShowContinuePrompt();
                    playerBubble.EnableContinuePrompt(OnPlayerBubbleDismissed);
                });
            }
        }
    }

    private LLM_Minigame_PresetOption[] MergeCollectedCluePresets(LLM_Minigame_PresetOption[] incoming)
    {
        var cluePresets = LLM_Minigame_ServiceBridge.GetCollectedCluePresets();
        if (cluePresets.Count == 0) return incoming;

        var merged = new List<LLM_Minigame_PresetOption>();
        for (int i = 0; i < incoming.Length; i++)
        {
            if (incoming[i] != null) merged.Add(incoming[i]);
        }

        // keep up to one uncollected or relevant clue preset at front when slots allow
        for (int c = 0; c < cluePresets.Count; c++)
        {
            var cp = cluePresets[c];
            bool alreadyShown = false;
            for (int m = 0; m < merged.Count; m++)
            {
                if (merged[m].summaryText == cp.summaryText)
                {
                    alreadyShown = true;
                    break;
                }
            }
            if (!alreadyShown && merged.Count > 0)
            {
                merged[merged.Count - 1] = cp;
                break;
            }
        }

        return merged.ToArray();
    }

    private void SetState(LLM_Minigame_State newState)
    {
        currentState = newState;
    }
}
