using System.Collections.Generic;
using UnityEngine;

// story state for a quest npc swapping dialogue lines based on quest manager state
[RequireComponent(typeof(DialogueTrigger))]
public class QuestNpcState : MonoBehaviour
{
    [Tooltip("Must match the quest name in QuestManager")]
    public string questName;
    public List<DialogueLine> lockedLines = new List<DialogueLine>();
    public List<DialogueLine> doneLines = new List<DialogueLine>();
    public List<DialogueLine> reentryLines = new List<DialogueLine>();

    [Header("Talk-in-order (optional)")]
    public int needStep;
    public int giveStep;
    public List<DialogueLine> waitLines = new List<DialogueLine>();

    static readonly Dictionary<string, int> steps = new Dictionary<string, int>();
    static readonly HashSet<string> attemptedQuests = new HashSet<string>();

    public static int Step(string quest) => steps.TryGetValue(quest, out var s) ? s : 0;
    public static bool HasAttempted(string quest) => !string.IsNullOrEmpty(quest) && attemptedQuests.Contains(quest);
    public static void MarkAttempted(string quest) { if (!string.IsNullOrEmpty(quest)) attemptedQuests.Add(quest); }
    public static void ResetSteps() { steps.Clear(); attemptedQuests.Clear(); }
    public bool StepReady => Step(questName) >= needStep;

    static readonly List<QuestNpcState> ordered = new List<QuestNpcState>();
    void OnEnable() { if (needStep > 0 || giveStep > 0) ordered.Add(this); }
    void OnDisable() => ordered.Remove(this);

    public static Vector3 GuideTarget(string quest, Vector3 fallback)
    {
        int s = Step(quest);
        foreach (var n in ordered)
            if (n != null && n.questName == quest && n.needStep == s) return n.transform.position;
        return fallback;
    }

    DialogueTrigger trigger;
    List<DialogueLine> introLines;
    int state = -1; // zero intro one locked two done three wait four reentry

    public void SetScriptSets(
        List<DialogueLine> intro,
        List<DialogueLine> reentry = null,
        List<DialogueLine> wait = null,
        List<DialogueLine> locked = null,
        List<DialogueLine> done = null)
    {
        if (trigger == null) trigger = GetComponent<DialogueTrigger>();
        if (intro != null) introLines = new List<DialogueLine>(intro);
        if (reentry != null) reentryLines = new List<DialogueLine>(reentry);
        if (wait != null) waitLines = new List<DialogueLine>(wait);
        if (locked != null) lockedLines = new List<DialogueLine>(locked);
        if (done != null) doneLines = new List<DialogueLine>(done);
        state = -1;
        RefreshState();
    }

    void Awake()
    {
        trigger = GetComponent<DialogueTrigger>();
        if (trigger != null)
            introLines = new List<DialogueLine>(trigger.GetLines());
    }

    void Update()
    {
        RefreshState();
    }

    void RefreshState()
    {
        var qm = QuestManager.Instance;
        if (qm == null || trigger == null || introLines == null) return;
        var q = qm.quests.Find(x => x.questName == questName);
        if (q == null) return;

        // never mark a quest npc done until quest manager confirms completed
        bool postStep = giveStep > 0 && Step(questName) >= giveStep && reentryLines.Count > 0;
        bool useReentry = !q.completed && qm.IsUnlocked(q) && StepReady && reentryLines.Count > 0
            && (HasAttempted(questName) || postStep);

        int s = q.completed ? 2
              : !qm.IsUnlocked(q) ? 1
              : (!StepReady && waitLines.Count > 0) ? 3
              : useReentry ? 4
              : 0;

        if (s == state) return;
        var lines = s == 2 && doneLines.Count > 0 ? doneLines
                  : s == 1 && lockedLines.Count > 0 ? lockedLines
                  : s == 3 ? waitLines
                  : s == 4 ? reentryLines
                  : introLines;

        trigger.SetLines(new List<DialogueLine>(lines));
        state = s;
    }

    public void ReachStep()
    {
        if ((state != 0 && state != 4) || giveStep <= 0) return;
        if (Step(questName) < giveStep) steps[questName] = giveStep;
    }

    public static DialogueLine Line(string who, string text, float speed = 0.028f, string expression = "neutral") =>
        new DialogueLine
        {
            speakerName = who,
            sentence = text,
            typingSpeed = speed,
            expression = expression,
            displayMode = DialogueDisplayMode.Auto,
            onLineEndEvent = new UnityEngine.Events.UnityEvent()
        };
}
