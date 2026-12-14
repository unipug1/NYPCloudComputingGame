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
        briefing = CampusStoryDirector.GetNimbusBriefing();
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
        if (done.Count == 0) lines = CampusStoryDirector.GetNimbusBriefing();
        else if (WinnerRoom.Unlocked)
            lines = new List<DialogueLine>
            {
                QuestNpcState.Line(speaker, "Wait, you actually pulled it off?! Every screen is green and the NYP Cloud is humming again!"),
                QuestNpcState.Line(speaker, "Before the Open House rush hits, let us wrap up and get your e-certificate and Hall of Fame tour sorted."),
            };
        else
        {
            var left = Services.Where(s => !done.Contains(s)).ToList();
            string todo = string.Join(", ", left.Take(left.Count - 1).Select(s => s.label));
            if (left.Count > 1) todo += " and " + left[left.Count - 1].label; else todo = left[0].label;
            lines = new List<DialogueLine>
            {
                QuestNpcState.Line(speaker, "Nice, " + done.Count + " of 4 systems back! Check the Cloud Network bar at the top, still down: " + todo + "."),
            };
            bool harnessLeft = left.Exists(s => s.quest == "Harness Game");
            if (harnessLeft && left.Count == 1)
                lines.Add(QuestNpcState.Line(speaker, "Only the website is left. Pixel is chilling in the " + HarnessRoom() + " sipping Chagee."));
            else if (harnessLeft)
                lines.Add(QuestNpcState.Line(speaker, "Pixel's site runs on everything else, so fix the other three first. Pick a quest on the left!"));
            else
                lines.Add(QuestNpcState.Line(speaker, "Pick a quest on the left and I will send you straight there."));
        }
        if (trigger != null) trigger.SetLines(new List<DialogueLine>(lines));
    }

    static string HarnessRoom()
    {
        var a = MapArea.ForQuest("Harness Game");
        return a != null && !string.IsNullOrEmpty(a.areaName) ? a.areaName : "meeting room";
    }
}
