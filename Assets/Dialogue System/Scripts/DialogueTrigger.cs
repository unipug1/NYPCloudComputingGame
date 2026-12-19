using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

// explicit aliases prevent ambiguous reference errors with system namespaces
using Debug = UnityEngine.Debug;
using Application = UnityEngine.Application;

public class DialogueTrigger : MonoBehaviour
{
    public enum TriggerMode { OnWalkIn, OnInteractKey, External }

    [Header("trigger mode")]
    [SerializeField] private TriggerMode triggerMode = TriggerMode.OnWalkIn;
    [SerializeField] private bool triggerOnlyOnce = true;

    [Header("dialogue script")]
    [SerializeField] private List<DialogueLine> dialogueLines = new List<DialogueLine>();

    [Header("events when dialogue finishes")]
    [SerializeField] private UnityEvent onDialogueCompleted;

    [Header("test in inspector (play mode)")]
    [Tooltip("click this checkbox during play mode to test the dialogue")]
    [SerializeField] private bool clickToTestDialogue = false;

    private bool hasTriggered = false;
    private bool playerIsInside = false;

    public bool CanInteract => isActiveAndEnabled
        && (!hasTriggered || !triggerOnlyOnce)
        && dialogueLines != null && dialogueLines.Count > 0
        && DialogueManager.Instance != null
        && !DialogueManager.Instance.IsDialogueRunning;

    public List<DialogueLine> GetLines()
    {
        return dialogueLines != null ? dialogueLines : new List<DialogueLine>();
    }

    public void SetLines(List<DialogueLine> lines)
    {
        dialogueLines = lines ?? new List<DialogueLine>();
        // reset trigger lock when quest state swaps script lines
        if (GetComponent<QuestNpcState>() != null)
        {
            triggerOnlyOnce = false;
            hasTriggered = false;
        }
    }

    [ContextMenu("test dialogue")]
    public void TestStartDialogueFromMenu()
    {
        if (UnityEngine.Application.isPlaying)
        {
            StartConversation();
        }
        else
        {
            UnityEngine.Debug.LogWarning("you must be in play mode to test the dialogue", this);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            playerIsInside = true;

            if (triggerMode == TriggerMode.OnWalkIn && (!hasTriggered || !triggerOnlyOnce))
            {
                StartConversation();
            }
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            playerIsInside = false;
        }
    }

    private void Update()
    {
        // test checkbox handled inside update to avoid unity onvalidate sendmessage warnings
        if (clickToTestDialogue)
        {
            clickToTestDialogue = false;

            if (UnityEngine.Application.isPlaying)
            {
                StartConversation();
            }
            return;
        }

        if (triggerMode == TriggerMode.OnInteractKey && playerIsInside && (!hasTriggered || !triggerOnlyOnce))
        {
            if (ScreenFader.IsTransitioning) return;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;

            bool interactPressed = false;
            if (Keyboard.current != null)
            {
                interactPressed = (Keyboard.current.fKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame) && !TypingGuard.IsTyping;
            }

            if (interactPressed)
            {
                StartConversation();
            }
        }
    }

    public void StartConversation()
    {
        if (!isActiveAndEnabled || (hasTriggered && triggerOnlyOnce))
            return;

        if (DialogueManager.Instance == null)
        {
            UnityEngine.Debug.LogError("dialoguemanager instance not found in scene", this);
            return;
        }

        if (dialogueLines == null || dialogueLines.Count == 0)
        {
            UnityEngine.Debug.LogWarning("no dialogue lines assigned on this trigger", this);
            return;
        }

        if (DialogueManager.Instance.IsDialogueRunning)
            return;

        bool keepRepeatable = !triggerOnlyOnce || GetComponent<QuestNpcState>() != null;
        if (keepRepeatable) hasTriggered = false;
        else hasTriggered = true;

        string skipSummary = BuildSkipSummary();

        DialogueManager.Instance.StartDialogue(dialogueLines, () =>
        {
            onDialogueCompleted?.Invoke();

            if (!keepRepeatable)
            {
                Collider2D col = GetComponent<Collider2D>();
                if (col != null) col.enabled = false;
            }
        }, skipSummary);
    }

    private string BuildSkipSummary()
    {
        var launcher = GetComponent<MinigameLauncher>();
        if (launcher == null || string.IsNullOrEmpty(launcher.questName)) return null;
        var qm = QuestManager.Instance;
        var q = qm != null ? qm.quests.Find(x => x.questName == launcher.questName) : null;
        if (q != null && (q.completed || !qm.IsUnlocked(q))) return null;
        var st = GetComponent<QuestNpcState>();
        if (st != null && !st.StepReady) return null;

        string who = "the student";
        if (dialogueLines != null)
        {
            for (int i = 0; i < dialogueLines.Count; i++)
            {
                var l = dialogueLines[i];
                if (l != null && !string.IsNullOrWhiteSpace(l.speakerName) && !l.speakerName.Equals("Narrator", System.StringComparison.OrdinalIgnoreCase))
                {
                    who = l.speakerName;
                    break;
                }
            }
        }
        return "You finish talking with " + who + " and head straight into " + QuestManager.Shown(launcher.questName) + ".";
    }

    public void AddCompletionListener(UnityAction listener)
    {
        // attach a runtime callback without duplicating listeners
        if (listener == null) return;
        if (onDialogueCompleted == null) onDialogueCompleted = new UnityEvent();
        onDialogueCompleted.RemoveListener(listener);
        onDialogueCompleted.AddListener(listener);
    }
}
