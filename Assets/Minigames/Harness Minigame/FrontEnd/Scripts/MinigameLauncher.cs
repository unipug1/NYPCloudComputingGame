using UnityEngine;

// Put on the object in a map area that starts the minigame (e.g. the computer / NPC).
// Hook it up to your Interactable:  On Interact () -> MinigameLauncher.Launch
public class MinigameLauncher : MonoBehaviour
{
    [Tooltip("Must match the quest name in QuestManager, e.g. \"LLM Game\"")]
    public string questName;

    public void Launch()
    {
        // story: a finished quest only gives its "what's fixed" chat, a locked one only its "come back later" chat
        var qm = QuestManager.Instance;
        var q = qm != null ? qm.quests.Find(x => x.questName == questName) : null;
        if (q != null && !qm.IsUnlocked(q)) return;
        if (q != null && q.completed)
        {
            // allow talking to pixel after finishing harness to reopen directly at the publish handoff screen
            if (questName == "Harness Game")
            {
                HarnessMinigame.OpenDirectlyToHandoff = true;
                if (QuestNavigator.Instance != null) QuestNavigator.Instance.OpenMinigame(questName);
            }
            return;
        }
        if (questName == "Harness Game") HarnessMinigame.OpenDirectlyToHandoff = false;
        var st = GetComponent<QuestNpcState>();
        if (st != null && !st.StepReady) return;
        // mark attempted so backing out plays a short reentry line next talk
        QuestNpcState.MarkAttempted(questName);
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.OpenMinigame(questName);
        else Debug.LogWarning("[MinigameLauncher] No GameSystems in the scene.");
    }
}
