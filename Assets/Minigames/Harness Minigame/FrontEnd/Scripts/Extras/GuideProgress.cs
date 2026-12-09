using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;

// Nimbus follows the plot line: the full briefing before any quest is done, then a short
// progress update ("2 of 4 fixed, still to go: ..."), and the Hall of Fame line once the cloud is back.
// Added to the lobby Nimbus by Tools > Gameplay > Build Map Gameplay.
[RequireComponent(typeof(DialogueTrigger))]
public class GuideProgress : MonoBehaviour
{
    public string speaker = "Nimbus";

    // quest name -> what visitors see when it's fixed (used in the progress line)
    static readonly (string quest, string label)[] Services =
    {
        ("Wire Game", "the booth screens (Wire Game)"),
        ("Download/Upload Game", "the showcase video (File Transfer)"),
        ("LLM Game", "BYTE the AI guide (LLM Game)"),
        ("Harness Game", "the booth website (Harness Game)"),
    };

    static FieldInfo linesField;
    DialogueTrigger trigger;
    List<DialogueLine> briefing;
    string lastKey;

    void Awake()
    {
        trigger = GetComponent<DialogueTrigger>();
        if (linesField == null)
            linesField = typeof(DialogueTrigger).GetField("dialogueLines", BindingFlags.NonPublic | BindingFlags.Instance);
        if (linesField != null) briefing = new List<DialogueLine>((List<DialogueLine>)linesField.GetValue(trigger));
    }

    void Update()
    {
        var qm = QuestManager.Instance;
        if (qm == null || linesField == null || briefing == null) return;
        var done = Services.Where(s => qm.quests.Exists(q => q.questName == s.quest && q.completed)).ToList();
        string key = string.Join("|", done.Select(d => d.quest));
        if (key == lastKey) return;
        lastKey = key;

        List<DialogueLine> lines;
        if (done.Count == 0) lines = briefing;
        else if (WinnerRoom.Unlocked)
            lines = new List<DialogueLine>
            {
                QuestNpcState.Line(speaker, "You actually did it! The NYP Cloud is back online and the Open House is saved."),
                QuestNpcState.Line(speaker, "Before you go, one last thing: your trophies are waiting in the Hall of Fame."),
            };
        else
        {
            var left = Services.Where(s => !done.Contains(s)).ToList();
            string todo = string.Join(", ", left.Take(left.Count - 1).Select(s => s.label));
            if (left.Count > 1) todo += " and " + left[left.Count - 1].label; else todo = left[0].label;
            lines = new List<DialogueLine>
            {
                QuestNpcState.Line(speaker, done.Count + " of 4 fixed! The Cloud Network bar is filling up nicely."),
                QuestNpcState.Line(speaker, "Still broken: " + todo + "."),
            };
            bool harnessLeft = left.Exists(s => s.quest == "Harness Game");
            if (harnessLeft && left.Count == 1)
                lines.Add(QuestNpcState.Line(speaker, "Only the website is left. Pixel is waiting for you in the " + HarnessRoom() + "!"));
            else if (harnessLeft)
                lines.Add(QuestNpcState.Line(speaker, "The website goes last - it needs the other three running first. Pick a quest on the left!"));
            else
                lines.Add(QuestNpcState.Line(speaker, "Pick a quest on the left and I'll send you there."));
        }
        linesField.SetValue(trigger, new List<DialogueLine>(lines));
    }

    static string HarnessRoom()
    {
        var a = MapArea.ForQuest("Harness Game");
        return a != null && !string.IsNullOrEmpty(a.areaName) ? a.areaName : "meeting room";
    }
}
