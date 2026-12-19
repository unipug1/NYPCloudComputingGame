using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Editor-only story play-test. Drop a file called StoryTest.request in the project folder (or use
// Tools > Open House > Run Story Test): it enters Play mode on newmap and plays a fresh guest through
// the whole story - opening, Nimbus, all four quests (each minigame scene loads), ending, Hall of Fame,
// save/reload and New Visitor reset - and checks every button has something wired to it.
// Results go to StoryTest.status in the project folder and the Console.
[InitializeOnLoad]
static class StoryQA
{
    const string RunKey = "StoryQA.run";
    static string Root => Path.GetDirectoryName(Application.dataPath);
    static string Req => Path.Combine(Root, "StoryTest.request");
    static string Status => Path.Combine(Root, "StoryTest.status");

    static IEnumerator routine;
    static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    static double waitUntil;
    static readonly List<string> log = new List<string>();
    static int pass, fail;

    static StoryQA()
    {
        EditorApplication.update += Poll;
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    [MenuItem("Tools/Open House/Run Story Test")]
    static void RunFromMenu() => File.WriteAllText(Req, "run");

    static void Poll()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Req) && !EditorApplication.isCompiling)
        {
            File.Delete(Req);
            File.WriteAllText(Status, DateTime.Now.ToString("HH:mm:ss") + " RUNNING");
            if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/newmap.unity")
                EditorSceneManager.OpenScene("Assets/Scenes/newmap.unity");
            SessionState.SetBool(RunKey, true);
            EditorApplication.EnterPlaymode();
            return;
        }
        // PlayScene.request (one line: a scene path) opens that scene and presses Play - for looking at a minigame
        string ps = Path.Combine(Root, "PlayScene.request");
        if (!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(ps) && !EditorApplication.isCompiling)
        {
            string path = File.ReadAllText(ps).Trim();
            File.Delete(ps);
            if (File.Exists(Path.Combine(Root, path))) { EditorSceneManager.OpenScene(path); EditorApplication.EnterPlaymode(); }
            return;
        }
        if (routine == null || !EditorApplication.isPlaying) return;
        if (EditorApplication.timeSinceStartup < waitUntil) return;
        if (stack.Count == 0) stack.Push(routine);
        var top = stack.Peek();
        bool more;
        try { more = top.MoveNext(); }
        catch (Exception e) { Fail("Test crashed", e.GetType().Name + ": " + e.Message); stack.Clear(); Finish(); return; }
        if (!more)
        {
            stack.Pop();
            if (stack.Count == 0) Finish();
            return;
        }
        if (top.Current is IEnumerator inner) { stack.Push(inner); return; }   // nested step (e.g. Settle)
        float w = top.Current is float f ? f : 0.1f;
        waitUntil = EditorApplication.timeSinceStartup + w;
    }

    static void OnPlayMode(PlayModeStateChange s)
    {
        if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunKey, false)) return;
        SessionState.SetBool(RunKey, false);
        log.Clear(); pass = fail = 0;
        stack.Clear();
        routine = Run();
        waitUntil = EditorApplication.timeSinceStartup + 1.5;
    }

    static void Finish()
    {
        routine = null;
        stack.Clear();
        string head = DateTime.Now.ToString("HH:mm:ss") + (fail == 0 ? " PASSED " : " FAILED ") + pass + " ok, " + fail + " failed";
        File.WriteAllText(Status, head + "\n" + string.Join("\n", log));
        Debug.Log("[StoryQA] " + head + "\n" + string.Join("\n", log));
        EditorApplication.ExitPlaymode();
    }

    static void Ok(string what) { pass++; log.Add("  ok   " + what); }
    static void Fail(string what, string why = "") { fail++; log.Add("  FAIL " + what + (why != "" ? " -> " + why : "")); }
    static void Note(string what) => log.Add("  ..   " + what);
    static void Check(bool c, string what, string why = "") { if (c) Ok(what); else Fail(what, why); }

    static bool Busy => (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) || OHPopup.IsOpen
                        || ScreenFader.IsTransitioning || CampusStoryDirector.IsOpeningCutsceneRunning;

    // click through dialogue and cards until nothing is showing (or the time runs out)
    static IEnumerator Settle(float seconds, bool yesToCards = true)
    {
        double end = EditorApplication.timeSinceStartup + seconds;
        int quiet = 0;
        while (EditorApplication.timeSinceStartup < end)
        {
            var dm = DialogueManager.Instance;
            if (dm != null && dm.IsDialogueRunning && !dm.IsCutsceneEventRunning) dm.AdvanceDialogue();
            else if (OHPopup.IsOpen) OHPopup.Current.Close(yesToCards);
            else CloseSignup();
            quiet = Busy ? 0 : quiet + 1;
            if (quiet >= 8) yield break;
            yield return 0.25f;
        }
    }

    static string Save => PlayerPrefs.GetString("nyp_oh_progress_guest", "");
    static Transform Player => GameObject.FindWithTag("Player")?.transform;

    static IEnumerator Run()
    {
        Note("waiting for the game to load");
        for (int i = 0; i < 60 && (FrontEndUI.Instance == null || QuestManager.Instance == null); i++) yield return 0.25f;
        Check(FrontEndUI.Instance != null && QuestManager.Instance != null, "home screen and quest manager loaded");
        if (FrontEndUI.Instance == null || QuestManager.Instance == null) yield break;
        AuditButtons("home screen");

        // ---- fresh guest ----
        AccountManager.LogOut();
        QuestManager.Instance.LoadProgress("guest");
        QuestManager.Instance.ResetProgress();
        GuidedTutorial.ResetForNewVisitor();
        CampusStoryDirector.ResetForNewVisitor();
        CampusClueSystem.ResetForNewVisitor();
        EndGameFlow.ResetState();
        // the editor is the official flavour (no guest button), so start the guest game the way the demo build does
        AccountManager.PlayAsGuest();
        typeof(FrontEndUI).GetMethod("StartGame", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(FrontEndUI.Instance, new object[] { null });
        for (int i = 0; i < 6; i++) { if (i % 2 == 0) Note("t+" + (i * 0.5f) + "s " + StoryState()); yield return 0.5f; }
        Check(CampusStoryDirector.IsOpeningCutsceneRunning, "opening cutscene starts for a new guest");
        Check(!CampusStoryDirector.IsQuestHudUnlocked, "quest list hidden during the opening");

        double t0 = EditorApplication.timeSinceStartup;
        int lines = 0;
        while (CampusStoryDirector.IsOpeningCutsceneRunning && EditorApplication.timeSinceStartup - t0 < 240)
        {
            var dm = DialogueManager.Instance;
            if (dm != null && dm.IsDialogueRunning && !dm.IsCutsceneEventRunning) { dm.AdvanceDialogue(); lines++; }
            else if (OHPopup.IsOpen) OHPopup.Current.Close(true);
            yield return 0.3f;
        }
        Check(!CampusStoryDirector.IsOpeningCutsceneRunning, "opening cutscene finishes",
              "still running after " + (int)(EditorApplication.timeSinceStartup - t0) + "s");
        yield return Settle(20);
        Note("opening took " + (int)(EditorApplication.timeSinceStartup - t0) + "s, " + lines + " clicks");
        Check(!CampusStoryDirector.IsFullTeleportUnlocked, "teleports locked until Nimbus is met");
        AuditButtons("map");

        // ---- map teleport must be locked before Nimbus ----
        var mm = UnityEngine.Object.FindFirstObjectByType<MinimapManager>(FindObjectsInactive.Include);
        var mps = mm != null ? mm.GetComponent<MapPanelStyle>() : null;
        var tpMethod = typeof(MapPanelStyle).GetMethod("TeleportToPicked", BindingFlags.NonPublic | BindingFlags.Instance);
        Check(mm != null && mps != null, "big map + room buttons present");
        if (mm != null && mps != null)
        {
            mm.ToggleMap(); yield return 1f;
            Check(mm.MapOpen, "map opens");
            var before = Player != null ? Player.position : Vector3.zero;
            mm.ShowRoom(Mathf.Min(2, mm.allRooms.Count - 1)); yield return 0.5f;
            tpMethod?.Invoke(mps, null); yield return 0.8f;
            Check(OHPopup.IsOpen && Player != null && (Player.position - before).sqrMagnitude < 1f, "map teleport says 'talk to Nimbus first' before meeting him");
            if (OHPopup.IsOpen) OHPopup.Current.Close(false);
            if (mm.MapOpen) mps.Close();
            yield return 0.5f;
        }

        // ---- meet Nimbus ----
        var nimbus = GameObject.Find("NPC - Lobby Guide");
        var nt = nimbus != null ? nimbus.GetComponent<DialogueTrigger>() : null;
        Check(nt != null, "lobby Nimbus found");
        if (nt != null) { nt.StartConversation(); yield return 0.5f; yield return Settle(60); }
        Check(CampusStoryDirector.IsQuestHudUnlocked && CampusStoryDirector.IsFullTeleportUnlocked, "talking to Nimbus unlocks quests + teleports");
        Check(PlayerPrefs.GetInt("nyp_oh_met_nimbus_guest", 0) == 1, "meeting Nimbus is saved (no replay after refresh)");

        // the closed quest menu's tab must stay on screen (the "Open Quests" callout points at it) - PC and phone size
        var qp = UnityEngine.Object.FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null && qp.slider != null && qp.expandTab != null)
        {
            if (!qp.IsCollapsed) qp.Collapse();
            yield return 1.5f;
            Check(TabOnScreen(qp), "closed quest menu: its open tab is visible (PC size)", TabWhere(qp));
            var keep = qp.slider.localScale;
            qp.slider.localScale = new Vector3(1.2f, 1.2f, 1);          // phone size
            yield return 1.5f;
            Check(TabOnScreen(qp), "closed quest menu: its open tab is visible (phone size)", TabWhere(qp));
            qp.slider.localScale = keep;
            qp.Expand(); yield return 1f;
            Check(!qp.IsCollapsed && TabOnScreen(qp, false), "quest menu opens again after closing");
        }
        else Note("quest panel not found");

        // ---- map teleport now works ----
        if (mm != null && mps != null)
        {
            mm.ToggleMap(); yield return 1f;
            int idx = mm.allRooms.FindIndex(r => r != null && r.roomName != WinnerRoom.AreaName && MapTeleportPoint.For(r.roomName) != null
                                                  && Player != null && (MapTeleportPoint.For(r.roomName).Position - Player.position).magnitude > 8f);
            if (idx >= 0)
            {
                string room = mm.allRooms[idx].roomName;
                mm.ShowRoom(idx); yield return 0.5f;
                tpMethod?.Invoke(mps, null); yield return 4f;
                float d = Player != null ? (Player.position - MapTeleportPoint.For(room).Position).magnitude : 99f;
                Check(d < 4f, "map 'Teleport to " + room + "' moves the player", "ended " + d.ToString("0.0") + " away");
            }
            else Note("no far-away room to test teleport with");
            if (mm.MapOpen) mps.Close();
            yield return Settle(10);
        }

        // ---- the four quests ----
        var qm = QuestManager.Instance;
        var nav = QuestNavigator.Instance;
        var mains = qm.quests.Where(q => q.type == QuestType.Main && !QuestManager.IsOptional(q)).ToList();
        Note("main quests: " + string.Join(", ", mains.Select(q => q.questName)));
        var harness = qm.quests.Find(q => q.questName == "Harness Game");
        Check(harness != null && QuestManager.IsOptional(harness), "Harness Game is a bonus (not needed for 100%)");
        if (harness != null) Check(!qm.IsUnlocked(harness), "Harness locked until the other three are done");
        foreach (var q in mains.OrderBy(q => q.questName == "Harness Game" ? 1 : 0))
        {
            string name = q.questName;
            Check(qm.IsUnlocked(q), name + ": unlocked when it should be");
            nav.GoToQuest(name); yield return 4f; yield return Settle(10);
            var area = MapArea.ForQuest(name);
            float d = area != null && Player != null ? (Player.position - area.SpawnPosition).magnitude : 99f;
            Check(d < 6f, name + ": quest list teleports to its room", area == null ? "no MapArea" : d.ToString("0.0") + " away");

            nav.OpenMinigame(name);
            for (int i = 0; i < 80 && SceneManager.GetActiveScene().name != q.sceneName; i++) yield return 0.25f;
            Check(SceneManager.GetActiveScene().name == q.sceneName, name + ": minigame scene '" + q.sceneName + "' loads");
            yield return 2f;
            AuditButtons(name);

            QuestNavigator.FinishQuest(name);
            for (int i = 0; i < 80 && SceneManager.GetActiveScene().name != nav.mapSceneName; i++) yield return 0.25f;
            Check(SceneManager.GetActiveScene().name == nav.mapSceneName, name + ": returns to the map");
            yield return 2f;
            bool lastOne = qm.AllMainQuestsDone();
            Check(qm.IsCompleted(name) && Save.Contains(name), name + ": completed and saved", "save = " + Save);
            if (!lastOne) yield return Settle(25);
        }

        // ---- ending ----
        Check(WinnerRoom.Unlocked, "all quests done -> Hall of Fame unlocked");
        for (int i = 0; i < 40 && !OHPopup.IsOpen; i++) { CloseSignup(); if (i % 4 == 0) Note("end t+" + (i / 4) + "s " + EndState()); yield return 0.25f; }
        Check(OHPopup.IsOpen, "'ALL QUESTS COMPLETE' card shows", EndState());
        if (OHPopup.IsOpen) OHPopup.Current.Close(true);   // "Go to Nimbus"
        yield return 3f;
        Check(EndGameFlow.WaitingForNimbus, "now waiting for the player to see Nimbus");
        // the map scene was reloaded after each minigame, so find Nimbus again
        nimbus = GameObject.Find("NPC - Lobby Guide");
        nt = nimbus != null ? nimbus.GetComponent<DialogueTrigger>() : null;
        Check(nt != null, "Nimbus found again for the ending");
        if (nt != null)
        {
            nt.StartConversation(); yield return 0.5f;
            double e0 = EditorApplication.timeSinceStartup;
            while (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning && EditorApplication.timeSinceStartup - e0 < 60)
            { if (!DialogueManager.Instance.IsCutsceneEventRunning) DialogueManager.Instance.AdvanceDialogue(); yield return 0.3f; }
            for (int i = 0; i < 20 && !OHPopup.IsOpen; i++) yield return 0.25f;
            // bonus: Nimbus offers the Harness Game first
            Check(OHPopup.IsOpen && OHPopup.Current.gameObject.name.Contains("BONUS"), "Nimbus offers the bonus Harness Game",
                  OHPopup.IsOpen ? OHPopup.Current.gameObject.name : "no card");
            if (OHPopup.IsOpen && OHPopup.Current.gameObject.name.Contains("BONUS") && harness != null)
            {
                OHPopup.Current.Close(true);   // "Go to Harness Room"
                yield return 4f; yield return Settle(10);
                var harea = MapArea.ForQuest("Harness Game");
                Note("bonus teleport: player " + (Player != null ? Player.position.ToString() : "none") + " spawn " + (harea != null ? harea.SpawnPosition.ToString() : "none"));
                float hd = harea != null && Player != null ? (Player.position - harea.SpawnPosition).magnitude : 99f;
                Check(hd < 6f, "bonus: teleported to the Harness room", hd.ToString("0.0") + " away");
                nav.OpenMinigame("Harness Game");
                for (int i = 0; i < 80 && SceneManager.GetActiveScene().name != harness.sceneName; i++) yield return 0.25f;
                Check(SceneManager.GetActiveScene().name == harness.sceneName, "bonus: Harness minigame loads");
                yield return 2f;
                AuditButtons("Harness Game");
                QuestNavigator.FinishQuest("Harness Game");
                for (int i = 0; i < 80 && SceneManager.GetActiveScene().name != nav.mapSceneName; i++) yield return 0.25f;
                yield return 2f;
                Check(qm.IsCompleted("Harness Game") && Save.Contains("Harness Game"), "bonus: Harness completed and saved");
                for (int i = 0; i < 40 && !OHPopup.IsOpen; i++) { CloseSignup(); yield return 0.25f; }
            }
            Check(OHPopup.IsOpen && OHPopup.Current.gameObject.name.Contains("HALL OF FAME"), "then asks about the Hall of Fame",
                  OHPopup.IsOpen ? OHPopup.Current.gameObject.name : "no card");
            if (OHPopup.IsOpen) OHPopup.Current.Close(true);   // "Go to Hall of Fame"
            yield return 4f;
            Check(EndGameFlow.HallLocked, "Hall of Fame visit starts");
            AuditButtons("Hall of Fame");
        }

        // ---- refresh / reload keeps progress ----
        qm.LoadProgress("guest");
        Check(mains.All(q => qm.IsCompleted(q.questName)) && qm.IsCompleted("Harness Game"), "reload keeps all quests (3 + bonus)");

        // ---- New Visitor wipes it ----
        var pm = UnityEngine.Object.FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include);
        Check(pm != null, "pause menu present");
        if (pm != null)
        {
            yield return Settle(5, false);
            pm.NewVisitor(); yield return 4f;
            Check(!qm.quests.Exists(q => q.completed) && Save.IndexOf("Game", StringComparison.Ordinal) < 0, "New Visitor clears progress", "save = " + Save);
            Check(PlayerPrefs.GetInt("nyp_oh_met_nimbus_guest", 0) == 0 && !CampusStoryDirector.IsQuestHudUnlocked, "New Visitor restarts the story");
            Check(!EndGameFlow.HallLocked && !EndGameFlow.WaitingForNimbus, "New Visitor clears the ending state");
        }
    }

    // the guest "SAVE YOUR PROGRESS" sign-up card: the visitor taps "Maybe later"
    static void CloseSignup()
    {
        var fe = FrontEndUI.Instance;
        if (fe == null || fe.frontEndRoot == null || !fe.frontEndRoot.activeInHierarchy) return;
        var popupField = typeof(FrontEndUI).GetField("inGamePopup", BindingFlags.NonPublic | BindingFlags.Instance);
        if (popupField != null && popupField.GetValue(fe) is bool b && b)
        {
            typeof(FrontEndUI).GetMethod("CloseGamePopup", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(fe, null);
            Note("closed the guest sign-up card (Maybe later)");
        }
    }

    static bool TabOnScreen(QuestPanelUI qp, bool expandTab = true)
    {
        var t = (expandTab ? qp.expandTab : qp.collapseTab);
        if (t == null || !t.activeInHierarchy) return false;
        var c = new Vector3[4]; ((RectTransform)t.transform).GetWorldCorners(c);
        var cv = t.GetComponentInParent<Canvas>().rootCanvas;
        Camera cam = cv.renderMode == RenderMode.ScreenSpaceOverlay ? null : cv.worldCamera;
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, c[0]), b = RectTransformUtility.WorldToScreenPoint(cam, c[2]);
        float visW = Mathf.Min(b.x, Screen.width) - Mathf.Max(a.x, 0);
        return visW >= (b.x - a.x) * 0.6f && b.y > 0 && a.y < Screen.height;   // most of the tab is on screen
    }
    static string TabWhere(QuestPanelUI qp)
    {
        if (qp.expandTab == null || !qp.expandTab.activeInHierarchy) return "tab hidden";
        var c = new Vector3[4]; ((RectTransform)qp.expandTab.transform).GetWorldCorners(c);
        return "tab x " + c[0].x.ToString("0") + ".." + c[2].x.ToString("0") + " of " + Screen.width;
    }

    static object SF(Type t, string f) => t.GetField(f, BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
    static string StoryState()
    {
        var fe = FrontEndUI.Instance;
        var t = typeof(CampusStoryDirector);
        return "front=" + (fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy) + " fade=" + ScreenFader.IsTransitioning
             + " played=" + SF(t, "playedOpeningThisSession") + " running=" + CampusStoryDirector.IsOpeningCutsceneRunning
             + " dlg=" + (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) + " scene=" + SceneManager.GetActiveScene().name
             + " director=" + (CampusStoryDirector.Instance != null) + " done=" + QuestManager.Instance.quests.Count(q => q.completed);
    }
    static string EndState()
    {
        var e = EndGameFlow.Instance;
        var asking = e != null ? typeof(EndGameFlow).GetField("asking", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(e) : null;
        return "inst=" + (e != null) + " pending=" + EndGameFlow.PendingAsk + " announced=" + EndGameFlow.Announced + " asking=" + asking
             + " waiting=" + EndGameFlow.WaitingForNimbus + " popup=" + OHPopup.IsOpen + " dlg=" + (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
             + " front=" + (FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy) + " scene=" + SceneManager.GetActiveScene().name;
    }

    // every active, clickable button should have something listening to it
    static readonly FieldInfo callsField = typeof(UnityEventBase).GetField("m_Calls", BindingFlags.NonPublic | BindingFlags.Instance);
    static void AuditButtons(string where)
    {
        var dead = new List<string>();
        int n = 0;
        foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
        {
            if (!b.gameObject.scene.IsValid() || !b.gameObject.activeInHierarchy || !b.interactable) continue;
            n++;
            int count = b.onClick.GetPersistentEventCount();
            var calls = callsField?.GetValue(b.onClick);
            if (calls != null)
            {
                var rt = calls.GetType().GetField("m_RuntimeCalls", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(calls) as System.Collections.ICollection;
                if (rt != null) count += rt.Count;
            }
            // buttons driven by EventTriggers / IPointerClick scripts count too
            if (count == 0 && b.GetComponents<MonoBehaviour>().Any(m => m is UnityEngine.EventSystems.IPointerClickHandler && !(m is Button))) count = 1;
            if (count == 0 && b.GetComponent<UnityEngine.EventSystems.EventTrigger>() != null) count = 1;
            if (count == 0) dead.Add(NodePath(b.transform));
        }
        Check(dead.Count == 0, where + ": all " + n + " visible buttons are wired", string.Join("; ", dead.Take(8)));
    }

    static string NodePath(Transform t)
    {
        var sb = new StringBuilder(t.name);
        for (var p = t.parent; p != null && sb.Length < 90; p = p.parent) sb.Insert(0, p.name + "/");
        return sb.ToString();
    }
}
