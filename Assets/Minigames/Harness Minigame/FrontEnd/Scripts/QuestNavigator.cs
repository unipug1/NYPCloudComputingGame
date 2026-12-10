using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Lives on GameSystems (survives scene changes).
//  - Quest panel click  -> track that quest: a path on the floor (PathGuide) leads the player to it
//                          (tick "Teleport On Select" to jump there instead)
//  - Minigame finished  -> QuestNavigator.FinishQuest("LLM Game") completes it and returns to the map
public class QuestNavigator : MonoBehaviour
{
    public static QuestNavigator Instance;

    [Tooltip("The scene with the map + home screen")]
    public string mapSceneName = "Main_Map";

    [Header("Area name banner")]
    public GameObject banner;
    public TMP_Text bannerText;
    public float bannerSeconds = 2.5f;

    [Header("Quest panel")]
    [Tooltip("On: clicking a quest teleports you next to its station. Off: clicking a quest shows a path to walk.")]
    public bool teleportOnSelect = true;

    public string TrackedQuest { get; private set; }
    public event System.Action OnTrackChanged;
    public static event System.Action<string> OnQuestSelected;    // quest panel click (the tutorial listens)

    string pendingTrack;       // quest to track once the map scene has loaded
    string pendingQuest;       // teleport target once the map scene has loaded
    string lastQuest;          // the quest whose minigame was opened last
    Coroutine bannerRoutine;

    void Awake()
    {
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
        if (banner) banner.SetActive(false);
    }

    void OnDestroy()
    {
        if (Instance == this) SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    // ---------------- from the quest panel ----------------
    public void GoToQuest(string questName)
    {
        if (EndGameFlow.BlockTeleport()) return;      // final minutes in the Hall of Fame
        OnQuestSelected?.Invoke(questName);
        if (SceneManager.GetActiveScene().name == mapSceneName)
        {
            if (teleportOnSelect) TeleportTo(questName, animate: true);   // chevron wipe / fade
            else Track(TrackedQuest == questName ? null : questName);     // click again to stop tracking
        }
        else
        {
            // back to the map (next to the minigame you were in), then show the path
            if (teleportOnSelect) pendingQuest = questName;
            else { pendingQuest = lastQuest; pendingTrack = questName; }
            LoadScene(mapSceneName, "Back to the map");
        }
    }

    // show / hide the walking path to a quest (null = none)
    public void Track(string questName)
    {
        TrackedQuest = string.IsNullOrEmpty(questName) ? null : questName;
        OnTrackChanged?.Invoke();
        if (TrackedQuest == null) return;
        var area = MapArea.ForQuest(TrackedQuest);
        ShowBanner(area != null ? "Follow the path to the " + area.areaName : TrackedQuest + " - area not placed yet");
    }

    // ---------------- from an Interactable in a map area ----------------
    public void OpenMinigame(string questName)
    {
        var qm = QuestManager.Instance;
        var q = qm != null ? qm.quests.Find(x => x.questName == questName) : null;
        if (q == null) { Debug.LogWarning("[Navigator] Unknown quest " + questName); return; }
        if (!qm.IsUnlocked(q)) { ShowBanner("Clear the other quests first!"); return; }
        if (string.IsNullOrEmpty(q.sceneName)) { ShowBanner("Coming soon!"); return; }
        lastQuest = questName;
        LoadScene(q.sceneName, "Loading " + questName);
    }

    // ---------------- from a minigame ----------------
    // One line at the end of each minigame:  QuestNavigator.FinishQuest("LLM Game");
    public static void FinishQuest(string questName)
    {
        if (QuestManager.Instance != null) QuestManager.Instance.CompleteQuest(questName);
        // every minigame ends with a "Did you know?" card, then back to the map
        // (after the last quest you land in the Winner Room instead of next to the station)
        bool allDone = WinnerRoom.Unlocked;
        DidYouKnow.ShowThen(() =>
        {
            if (Instance == null) return;
            if (Instance.TrackedQuest == questName) Instance.Track(null);   // done: stop showing its path
            // last quest: back next to its station, then EndGameFlow asks about the Hall of Fame
            if (allDone) EndGameFlow.PendingAsk = true;
            Instance.ReturnToMap(questName);
        });
    }

    // Leave a minigame without finishing it (e.g. a "Back" button)
    public static void ExitToMap()
    {
        if (Instance != null) Instance.ReturnToMap(Instance.lastQuest);
    }

    void ReturnToMap(string questName)
    {
        // last quest just finished: land in the Lobby next to Nimbus (the next stop), not back in the quest's room
        if (WinnerRoom.Unlocked && !EndGameFlow.Announced) questName = EndGameFlow.MeetNimbus;
        pendingQuest = questName;   // come back next to the area you left from
        LoadScene(mapSceneName, "Back to the map");
    }

    void LoadScene(string scene, string loadingText)
    {
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            Debug.LogWarning("[Navigator] Scene '" + scene + "' isn't in Build Settings.");
            ShowBanner("Scene not added yet");
            return;
        }
        if (ScreenFader.Instance != null) ScreenFader.Instance.LoadScene(scene, loadingText);   // fade through the sky
        else SceneManager.LoadScene(scene);
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name != mapSceneName) return;
        var q = pendingQuest; pendingQuest = null;
        var t = pendingTrack; pendingTrack = null;
        if (!string.IsNullOrEmpty(q) || !string.IsNullOrEmpty(t))
            StartCoroutine(AfterMapLoaded(q, t));   // let the map's objects finish Awake/OnEnable first
    }

    IEnumerator AfterMapLoaded(string teleportTo, string track)
    {
        yield return null;
        if (!string.IsNullOrEmpty(teleportTo)) TeleportTo(teleportTo);
        if (!string.IsNullOrEmpty(track)) Track(track);
        // every quest done (however the last minigame ended, e.g. the Harness "Back to the game" button):
        // "meet Nimbus in the lobby" once, back on the map
        if (WinnerRoom.Unlocked && !EndGameFlow.Announced) EndGameFlow.PendingAsk = true;
        if (EndGameFlow.PendingAsk) EndGameFlow.AskSoon();
    }

    // EndGameFlow: "Visit Hall of Fame"
    public void GoToHallOfFame() => TeleportTo(WinnerRoom.AreaName, animate: true);

    void TeleportTo(string questName, bool animate = false)
    {
        if (questName == EndGameFlow.MeetNimbus)
        {
            // Nimbus's MapArea sits on the NPC itself: use the Lobby's free "teleport here" spot instead
            var lobby = MapTeleportPoint.For("Lobby");
            var nimbus = MapArea.ForQuest(questName);
            if (lobby != null) { PlayerTeleport.To(lobby.Position, "Lobby", animate); return; }
            if (nimbus != null) { PlayerTeleport.To(nimbus.SpawnPosition + Vector3.down * 2f, nimbus.areaName, animate); return; }
        }
        var area = MapArea.ForQuest(questName);
        if (area == null && questName == WinnerRoom.AreaName) area = MapArea.ForQuest(lastQuest);   // no Winner Room on this map yet
        if (area == null) { ShowBanner(questName + " - area not placed yet"); return; }
        // chevron wipe (DoorTransition) or fade; arriving from another scene is already covered by the sky fade
        PlayerTeleport.To(area.SpawnPosition, area.areaName, animate);
        // highlight the quest you jumped to (ring on the station + bold row), without the "follow the path" banner
        var qm = QuestManager.Instance;
        var q = qm != null ? qm.quests.Find(x => x.questName == questName) : null;
        TrackedQuest = (q == null || q.completed) ? null : questName;
        OnTrackChanged?.Invoke();
    }

    public void ShowBanner(string text)
    {
        if (banner == null || bannerText == null) { Debug.Log("[Navigator] " + text); return; }
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        bannerRoutine = StartCoroutine(BannerRoutine(text));
    }

    IEnumerator BannerRoutine(string text)
    {
        bannerText.text = text;
        banner.SetActive(true);
        yield return new WaitForSecondsRealtime(bannerSeconds);
        banner.SetActive(false);
    }
}
