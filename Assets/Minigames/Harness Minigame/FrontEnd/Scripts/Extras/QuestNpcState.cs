using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Story state for a quest NPC (plot line: each NPC says what got fixed after its quest).
// Swaps the NPC's DialogueTrigger lines depending on the quest:
//   not started -> the intro lines already on the DialogueTrigger (then the minigame starts, if this NPC launches it)
//   locked      -> lockedLines   (Harness: "fix the other 3 first")
//   completed   -> doneLines     (the "what's fixed" line; the minigame doesn't start again)
//   too early   -> waitLines     (a quest told in order, e.g. LLM Game: Ray -> BYTE -> Mr. Tan;
//                                 needStep = how far the visitor must be, giveStep = the step this NPC's talk unlocks)
// Added by Tools > Gameplay > Build Map Gameplay. Edit the lines here or in MapGameplayBuilder.
[RequireComponent(typeof(DialogueTrigger))]
public class QuestNpcState : MonoBehaviour
{
    [Tooltip("Must match the quest name in QuestManager")]
    public string questName;
    public List<DialogueLine> lockedLines = new List<DialogueLine>();
    public List<DialogueLine> doneLines = new List<DialogueLine>();

    [Header("Talk-in-order (optional)")]
    public int needStep;                 // 0 = no order
    public int giveStep;                 // 0 = this talk unlocks nothing
    public List<DialogueLine> waitLines = new List<DialogueLine>();

    static readonly Dictionary<string, int> steps = new Dictionary<string, int>();
    public static int Step(string quest) => steps.TryGetValue(quest, out var s) ? s : 0;
    public static void ResetSteps() => steps.Clear();      // pause menu "New visitor"
    public bool StepReady => Step(questName) >= needStep;

    // talk-in-order NPCs, so the guide orb / path can point at whoever the visitor should talk to next
    static readonly List<QuestNpcState> ordered = new List<QuestNpcState>();
    void OnEnable() { if (needStep > 0 || giveStep > 0) ordered.Add(this); }
    void OnDisable() => ordered.Remove(this);

    // where the quest guide should point for this quest: the NPC waiting for the visitor's current step
    // (LLM Game: Ray, then BYTE, then Mr. Tan), or 'fallback' (the quest's area) for normal quests
    public static Vector3 GuideTarget(string quest, Vector3 fallback)
    {
        int s = Step(quest);
        foreach (var n in ordered)
            if (n != null && n.questName == quest && n.needStep == s) return n.transform.position;
        return fallback;
    }

    static FieldInfo linesField;
    DialogueTrigger trigger;
    List<DialogueLine> introLines;
    int state = -1;   // 0 intro, 1 locked, 2 done, 3 too early

    void Awake()
    {
        trigger = GetComponent<DialogueTrigger>();
        if (linesField == null)
            linesField = typeof(DialogueTrigger).GetField("dialogueLines", BindingFlags.NonPublic | BindingFlags.Instance);
        if (linesField != null) introLines = new List<DialogueLine>((List<DialogueLine>)linesField.GetValue(trigger));
    }

    void Update()
    {
        var qm = QuestManager.Instance;
        if (qm == null || linesField == null || introLines == null) return;
        var q = qm.quests.Find(x => x.questName == questName);
        if (q == null) return;
        int s = q.completed ? 2 : !qm.IsUnlocked(q) ? 1 : (!StepReady && waitLines.Count > 0) ? 3 : 0;
        if (s == state) return;
        var lines = s == 2 && doneLines.Count > 0 ? doneLines
                  : s == 1 && lockedLines.Count > 0 ? lockedLines
                  : s == 3 ? waitLines
                  : introLines;
        // a new list object each time, so a chat that's already running keeps its own lines
        linesField.SetValue(trigger, new List<DialogueLine>(lines));
        state = s;
    }

    // hooked to the DialogueTrigger's "dialogue completed": finishing this NPC's main chat moves the visitor on
    public void ReachStep()
    {
        if (state != 0 || giveStep <= 0) return;
        if (Step(questName) < giveStep) steps[questName] = giveStep;
    }

    public static DialogueLine Line(string who, string text, float speed = 0.035f) =>
        new DialogueLine { speakerName = who, sentence = text, typingSpeed = speed, onLineEndEvent = new UnityEngine.Events.UnityEvent() };
}
