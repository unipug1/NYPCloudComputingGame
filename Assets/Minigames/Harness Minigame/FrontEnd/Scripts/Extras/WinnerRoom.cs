using UnityEngine;

// Winner Room: opens after the 3 required quests (the Harness Game is an optional bonus). Finishing the last quest sends you here
// automatically (QuestNavigator), and the lobby portal takes you here any time after that.
public static class WinnerRoom
{
    public const string AreaName = "Winner Room";   // MapArea.questName of the landing spot inside the room

    public static bool Unlocked => QuestManager.Instance != null && QuestManager.Instance.AllMainQuestsDone();
}
