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
        if (q != null && (q.completed || !qm.IsUnlocked(q))) return;
        // talk-in-order quests (LLM Game: Ray -> BYTE -> Mr. Tan): only start once the visitor got here in order
        var st = GetComponent<QuestNpcState>();
        if (st != null && !st.StepReady) return;
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.OpenMinigame(questName);
        else Debug.LogWarning("[MinigameLauncher] No GameSystems in the scene.");
    }
}
