using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CampusStoryDirector : MonoBehaviour
{
    public static CampusStoryDirector Instance { get; private set; }
    public static bool IsOpeningCutsceneRunning { get; private set; }
    public static bool IsQuestHudUnlocked { get; private set; } = true;
    public static bool IsFullTeleportUnlocked { get; private set; } = true;
    public static bool ShowQuestOpenPrompt { get; private set; }

    static bool playedOpeningThisSession;
    static bool playedCorridorTip;
    static bool playedIntersectionCutscene;
    static bool talkedToLobbyNimbus;
    static bool playedHarnessUnlockLine;
    static bool appliedNimbusEnding;
    static string storyPlayerId;      // who the flags above belong to (a different login starts their own story)

    // remembers that this player already met Nimbus, so a page refresh doesn't replay the opening
    static string PlayerId => AccountManager.LoggedIn ? AccountManager.Current.email : "guest";
    static string MetNimbusKey(string id) => "nyp_oh_met_nimbus_" + id;
    static readonly HashSet<string> arrivedStations = new HashSet<string>();

    GameObject tempMrTanActor;
    GameObject tempNimbusActor;
    bool usingSceneCutsceneActors;
    Transform cachedPlayer;
    BoxCollider2D corridorTipTrigger;
    BoxCollider2D intersectionTrigger;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[CampusStoryDirector]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CampusStoryDirector>();
    }

    public static void ResetForNewVisitor()
    {
        playedOpeningThisSession = false;
        playedCorridorTip = false;
        playedIntersectionCutscene = false;
        talkedToLobbyNimbus = false;
        playedHarnessUnlockLine = false;
        appliedNimbusEnding = false;
        storyPlayerId = null;
        PlayerPrefs.DeleteKey(MetNimbusKey("guest"));
        PlayerPrefs.Save();
        arrivedStations.Clear();
        CutTheWiresGame.ResetSessionFlags();
        IsOpeningCutsceneRunning = false;
        IsQuestHudUnlocked = false;
        IsFullTeleportUnlocked = false;
        ShowQuestOpenPrompt = false;
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.ResetForNewVisitor();
        if (Instance != null)
        {
            Instance.StopAllCoroutines();
            Instance.CleanupTempActors();
        }
    }

    public static void DismissQuestOpenPrompt()
    {
        ShowQuestOpenPrompt = false;
    }

    public static void OnLobbyNimbusTalked()
    {
        if (talkedToLobbyNimbus) return;
        talkedToLobbyNimbus = true;
        IsQuestHudUnlocked = true;
        IsFullTeleportUnlocked = true;
        ShowQuestOpenPrompt = true;
        PlayerPrefs.SetInt(MetNimbusKey(PlayerId), 1);
        PlayerPrefs.Save();
        // reveal the quest menu tab and show the one time open prompt after talking to nimbus
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.RevealCollapsedFromLeft();
        // clear nimbus guide objective once player has talked to him in the lobby
        if (QuestNavigator.Instance != null && QuestNavigator.Instance.TrackedQuest == EndGameFlow.MeetNimbus)
            QuestNavigator.Instance.Track(null);
        ApplyNpc("NPC - Lobby Guide", GetNimbusReminderLines());
    }

    void OnEnable()
    {
        FrontEndUI.OnGameStarted += OnGameStarted;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        FrontEndUI.OnGameStarted -= OnGameStarted;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        ApplyAllNpcScriptsInScene();
        TryTriggerIfGameActive();
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        cachedPlayer = null;
        corridorTipTrigger = null;
        intersectionTrigger = null;
        ApplyAllNpcScriptsInScene();
        TryTriggerIfGameActive();
    }

    void TryTriggerIfGameActive()
    {
        var fe = FrontEndUI.Instance;
        if (fe == null || fe.frontEndRoot == null || !fe.frontEndRoot.activeInHierarchy)
        {
            OnGameStarted();
        }
    }

    void OnGameStarted()
    {
        // someone else logged in on this device: their story starts from their own save, not the last player's
        if (storyPlayerId != null && storyPlayerId != PlayerId && !IsOpeningCutsceneRunning)
        {
            playedOpeningThisSession = playedCorridorTip = playedIntersectionCutscene = false;
            talkedToLobbyNimbus = playedHarnessUnlockLine = appliedNimbusEnding = false;
            arrivedStations.Clear();
        CutTheWiresGame.ResetSessionFlags();
        }
        if (playedOpeningThisSession || IsOpeningCutsceneRunning) return;

        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name != mapScene) return;

        var qm = QuestManager.Instance;
        storyPlayerId = PlayerId;
        bool hasProgress = qm != null && qm.quests.Exists(q => q.completed);
        if (hasProgress || PlayerPrefs.GetInt(MetNimbusKey(PlayerId), 0) == 1)
        {
            playedOpeningThisSession = true;
            playedCorridorTip = true;
            playedIntersectionCutscene = true;
            talkedToLobbyNimbus = true;
            IsQuestHudUnlocked = true;
            IsFullTeleportUnlocked = true;
            ShowQuestOpenPrompt = false;
            return;
        }

        // keep quest menu hidden until player talks to nimbus in the lobby
        playedOpeningThisSession = true;
        playedCorridorTip = true;
        IsOpeningCutsceneRunning = true;
        IsQuestHudUnlocked = false;
        IsFullTeleportUnlocked = false;
        ShowQuestOpenPrompt = false;
        StartCoroutine(PlayCorridorOpeningRoutine());
    }

    void Update()
    {
        if (!playedOpeningThisSession || IsOpeningCutsceneRunning) return;
        if (ScreenFader.IsTransitioning) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;
        if (OHPopup.IsOpen || PauseMenu.IsPaused || PauseMenu.MapOpen) return;

        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name != mapScene) return;

        // swap lobby nimbus to relieved ending wrap up once all four main quests are done
        if (EndGameFlow.WaitingForNimbus && !appliedNimbusEnding)
        {
            appliedNimbusEnding = true;
            ApplyNpc("NPC - Lobby Guide", GetNimbusEndingLines());
        }

        // play a short narrator line once the first three quests are done and only harness is left
        var qmCheck = QuestManager.Instance;
        if (!playedHarnessUnlockLine && qmCheck != null && !qmCheck.IsOptional("Harness Game") && qmCheck.FirstThreeMainQuestsDone() && !qmCheck.IsCompleted("Harness Game"))
        {
            playedHarnessUnlockLine = true;
            StartCoroutine(PlayHarnessUnlockLineRoutine());
            return;
        }

        if (cachedPlayer == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayer = p.transform;
        }
        if (cachedPlayer == null) return;

        if (corridorTipTrigger == null)
        {
            var go = GameObject.Find("Trigger_CorridorQuestTip");
            if (go != null) corridorTipTrigger = go.GetComponent<BoxCollider2D>();
        }
        if (intersectionTrigger == null)
        {
            var go = GameObject.Find("Trigger_IntersectionPan");
            if (go != null) intersectionTrigger = go.GetComponent<BoxCollider2D>();
        }

        Vector3 pos = cachedPlayer.position;

        // step two unlock top left quest button after player reaches corridor trigger
        bool hitCorridorTip = corridorTipTrigger != null
            ? corridorTipTrigger.bounds.Contains(new Vector3(pos.x, pos.y, corridorTipTrigger.bounds.center.z))
            : (pos.y > 18f && pos.x > -148.5f);
        if (!playedCorridorTip && hitCorridorTip)
        {
            playedCorridorTip = true;
            StartCoroutine(PlayCorridorQuestTipRoutine());
            return;
        }

        // step three pan down to nimbus when player reaches intersection trigger
        bool hitIntersection = intersectionTrigger != null
            ? intersectionTrigger.bounds.Contains(new Vector3(pos.x, pos.y, intersectionTrigger.bounds.center.z))
            : (pos.x >= -121f && pos.x <= -109f && pos.y >= 17f && pos.y <= 26.5f);
        if (!playedIntersectionCutscene && hitIntersection)
        {
            playedIntersectionCutscene = true;
            StartCoroutine(PlayIntersectionCutsceneRoutine());
            return;
        }

        // trigger once per station arrival greeting when player enters a minigame room
        TryTriggerStationArrival(pos);
    }

    void TryTriggerStationArrival(Vector3 playerPos)
    {
        MapZone playerZone = MapZone.At(playerPos);
        if (playerZone == null) return;

        TryStationArrivalCheck(playerZone, playerPos, "Station - Wire Game", "Wire Game", "Ada",
            new[]
            {
                "Oh hey! Did Bez send you over from the lobby?",
                "The Traffic Storm scrambled our course-matching algorithm. It just told a cybersecurity student to take Bubble Tea Mixology!",
                "Come over to my booth when you are ready. Today, YOU are the algorithm!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "Station - File Transfer", "Download/Upload Game", "Denni",
            new[]
            {
                "Whoa, a visitor! Wait, did Bez send you to help with our showcase video?",
                "Some of our lab PCs just got hacked right in the middle of my cloud upload.",
                "Come over to my desk when you are ready so we can cut those bad cables and save the demo!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "NPC 1 - Server Admin", "LLM Game", "Wei Li",
            new[]
            {
                "Psst! Over here! Did Bez send you to help with WEI LI?",
                "I kinda locked myself out of the Server Room right when WEI LI crashed, and Mr. Tan is right there.",
                "Come talk to me by my spot when you are ready so I can fill you in!"
            });

        TryStationArrivalCheck(playerZone, playerPos, "Station - Harness Game", "Harness Game", "Pixel",
            new[]
            {
                "Heya! Guessing Bez sent you to check on our booth website?",
                "It is throwing Error 503 right now, so we are rebuilding it with an AI harness.",
                "Come over to my table when you are ready and I will walk you through it."
            });
    }

    void TryStationArrivalCheck(MapZone playerZone, Vector3 playerPos, string npcObjName, string questName, string speaker, string[] speech)
    {
        if (arrivedStations.Contains(npcObjName)) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;

        var qm = QuestManager.Instance;
        if (qm != null)
        {
            var q = qm.quests.Find(x => x.questName == questName);
            if (q != null && q.completed)
            {
                arrivedStations.Add(npcObjName);
                return;
            }
        }

        var npc = GameObject.Find(npcObjName);
        if (npc == null || !npc.activeInHierarchy) return;
        if (MapZone.At(npc.transform.position) != playerZone) return;

        arrivedStations.Add(npcObjName);
        StartCoroutine(PlayStationArrivalCutscene(npc, npcObjName, speaker, speech));
    }

    IEnumerator PlayStationArrivalCutscene(GameObject npc, string actorKey, string speaker, string[] speech)
    {
        var dm = DialogueManager.Instance;
        if (dm == null || npc == null || cachedPlayer == null || speech == null || speech.Length == 0) yield break;

        Vector3 npcOrigin = npc.transform.position;
        Vector3 playerPos = cachedPlayer.position;
        Vector3 delta = npcOrigin - playerPos;
        float dist = delta.magnitude;
        Vector3 dir = dist > 0.01f ? (delta / dist) : Vector3.right;
        Vector3 approachPos = dist > 1.7f ? (playerPos + dir * 1.45f) : npcOrigin;
        approachPos.z = npcOrigin.z;
        float walkDur = Mathf.Clamp(Vector2.Distance(npcOrigin, approachPos) / 4.2f, 0.45f, 1.35f);

        dm.RegisterCutsceneActor("Player", cachedPlayer.gameObject);
        dm.RegisterCutsceneActor(actorKey, npc);

        // build obstacle avoiding waypoints to the player and reverse them for the walk back
        var toPlayerWaypoints = PathGuide.FindWalkableWaypoints(npcOrigin, approachPos);
        var returnWaypoints = new List<Vector2>();
        for (int w = toPlayerWaypoints.Count - 2; w >= 0; w--)
            returnWaypoints.Add(toPlayerWaypoints[w]);
        returnWaypoints.Add(new Vector2(npcOrigin.x, npcOrigin.y));

        var lines = new List<DialogueLine>();
        for (int i = 0; i < speech.Length; i++)
        {
            var line = QuestNpcState.Line(speaker, speech[i]);
            if (i == 0 && Vector2.Distance(npcOrigin, approachPos) > 0.25f)
            {
                Vector2 prev = new Vector2(npcOrigin.x, npcOrigin.y);
                for (int w = 0; w < toPlayerWaypoints.Count; w++)
                {
                    Vector2 wp = toPlayerWaypoints[w];
                    float segDist = Vector2.Distance(prev, wp);
                    if (segDist < 0.08f) continue;
                    line.cutsceneEvents.Add(new DialogueCutsceneEvent
                    {
                        type = CutsceneEventType.MoveNpc,
                        timing = CutsceneEventTiming.BeforeLine,
                        targetName = actorKey,
                        targetPosition = wp,
                        duration = Mathf.Clamp(segDist / 4.2f, 0.12f, 1.2f),
                        waitForCompletion = true
                    });
                    prev = wp;
                }
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.BeforeLine,
                    targetName = actorKey,
                    lookDirection = new Vector2(playerPos.x - prev.x, playerPos.y - prev.y),
                    waitForCompletion = false
                });
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.BeforeLine,
                    targetName = "Player",
                    lookDirection = new Vector2(prev.x - playerPos.x, prev.y - playerPos.y),
                    waitForCompletion = false
                });
            }
            if (i == speech.Length - 1 && Vector2.Distance(npcOrigin, approachPos) > 0.25f)
            {
                Vector2 prev = toPlayerWaypoints.Count > 0 ? toPlayerWaypoints[toPlayerWaypoints.Count - 1] : new Vector2(approachPos.x, approachPos.y);
                for (int w = 0; w < returnWaypoints.Count; w++)
                {
                    Vector2 wp = returnWaypoints[w];
                    float segDist = Vector2.Distance(prev, wp);
                    if (segDist < 0.08f) continue;
                    line.cutsceneEvents.Add(new DialogueCutsceneEvent
                    {
                        type = CutsceneEventType.MoveNpc,
                        timing = CutsceneEventTiming.AfterLine,
                        targetName = actorKey,
                        targetPosition = wp,
                        duration = Mathf.Clamp(segDist / 4.2f, 0.12f, 1.2f),
                        waitForCompletion = true
                    });
                    prev = wp;
                }
                line.cutsceneEvents.Add(new DialogueCutsceneEvent
                {
                    type = CutsceneEventType.FaceNpc,
                    timing = CutsceneEventTiming.AfterLine,
                    targetName = actorKey,
                    lookDirection = new Vector2(playerPos.x - npcOrigin.x, playerPos.y - npcOrigin.y),
                    waitForCompletion = false
                });
            }
            lines.Add(line);
        }

        bool done = false;
        dm.StartDialogue(lines, () => done = true, speaker + " greets you and asks you to come over to their station when you are ready.");
        while (!done) yield return null;
    }

    IEnumerator PlayCorridorOpeningRoutine()
    {
        // wait until front end overlay finishes fading out and closing
        float wait = 0f;
        while (wait < 4f)
        {
            var fe = FrontEndUI.Instance;
            bool frontOpen = fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy;
            if (!frontOpen) break;
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return null;

        DialogueManager dm = null;
        GameObject playerGo = null;
        float settle = 0f;
        while (settle < 2f)
        {
            dm = DialogueManager.Instance;
            playerGo = GameObject.FindWithTag("Player");
            if (dm != null && playerGo != null && !dm.IsDialogueRunning) break;
            settle += Time.unscaledDeltaTime;
            yield return null;
        }

        if (dm == null || playerGo == null || dm.IsDialogueRunning)
        {
            IsOpeningCutsceneRunning = false;
            IsQuestHudUnlocked = true;
            IsFullTeleportUnlocked = true;
            yield break;
        }

        // snap camera immediately to top corridor with zero initial pan
        Vector3 corridorCenter = new Vector3(-151.5f, 23.5f, 0f);
        Vector3 playerOffLeft = new Vector3(-162.2f, 23.5f, playerGo.transform.position.z);
        Vector3 playerEntryStop = new Vector3(-154.6f, 23.5f, playerGo.transform.position.z);
        Vector3 nimbusSpot = new Vector3(-148.0f, 24.0f, 0f);
        Vector3 tanSpot = new Vector3(-145.6f, 23.3f, 0f);
        Vector3 exitRight = new Vector3(-138.0f, 23.6f, 0f);

        var rb = playerGo.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.position = playerOffLeft;
        }
        playerGo.transform.position = playerOffLeft;

        var cam = Camera.main != null ? Camera.main.GetComponent<CameraFollow>() : null;
        if (cam != null)
        {
            cam.BeginCutsceneOverride(true);
            cam.SetCutscenePosition(corridorCenter);
            cam.transform.position = new Vector3(corridorCenter.x, corridorCenter.y, cam.transform.position.z);
        }

        SpawnCorridorActors(nimbusSpot, tanSpot);
        dm.RegisterCutsceneActor("Player", playerGo);
        if (tempNimbusActor != null) dm.RegisterCutsceneActor("Cutscene_Nimbus", tempNimbusActor);
        if (tempMrTanActor != null) dm.RegisterCutsceneActor("Cutscene_MrTan", tempMrTanActor);

        var lines = BuildCorridorOpeningLines(playerEntryStop, exitRight);
        bool finished = false;
        dm.StartDialogue(lines, () => finished = true, "Mr. Tan warns Bez that the Open House demos are broken and walks off. Bez notices you and hurries toward the lobby.");

        while (!finished)
            yield return null;

        CleanupTempActors();
        IsOpeningCutsceneRunning = false;
    }

    IEnumerator PlayCorridorQuestTipRoutine()
    {
        var dm = DialogueManager.Instance;
        if (dm == null)
        {
            RevealQuestHud();
            yield break;
        }

        var lines = new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = "You can open the top-left Quest and Teleport menu anytime to check your tasks.",
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };

        bool done = false;
        dm.StartDialogue(lines, () => done = true, "You can open the top-left Quest and Teleport menu anytime to check your tasks.");
        while (!done) yield return null;

        RevealQuestHud();
    }

    void RevealQuestHud()
    {
        IsQuestHudUnlocked = true;
        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
        if (qp != null) qp.RevealCollapsedFromLeft();
    }

    IEnumerator PlayIntersectionCutsceneRoutine()
    {
        var dm = DialogueManager.Instance;
        var nimbus = GameObject.Find("NPC - Lobby Guide");
        if (dm == null || nimbus == null || cachedPlayer == null) yield break;

        Vector3 nimbusPos = nimbus.transform.position;
        Vector3 playerPos = cachedPlayer.position;

        var line = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = "You should go talk to him.",
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.025f
        };
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(nimbusPos.x, nimbusPos.y),
            duration = 1.15f,
            waitForCompletion = true
        });
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.6f,
            waitForCompletion = true
        });
        line.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(playerPos.x, playerPos.y),
            duration = 0.95f,
            waitForCompletion = true
        });

        var line2 = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = "Follow the blue path dots and yellow arrow on your top-right minimap to reach him.",
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.024f
        };

        bool done = false;
        dm.StartDialogue(new List<DialogueLine> { line, line2 }, () => done = true, "You spot Bez down in the lobby. Follow the minimap path to go talk to him.");
        while (!done) yield return null;

        // set minimap pathfinding objective to nimbus in the lobby
        if (QuestNavigator.Instance != null)
            QuestNavigator.Instance.Track(EndGameFlow.MeetNimbus);
    }

    IEnumerator PlayHarnessUnlockLineRoutine()
    {
        var dm = DialogueManager.Instance;
        if (dm == null) yield break;

        var lines = new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = "Only Pixel's Harness station is left. Finish that and the e-certificate is mine!",
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };

        bool done = false;
        dm.StartDialogue(lines, () => done = true, "Only Pixel's Harness station is left before you can claim your e-certificate.");
        while (!done) yield return null;

        if (QuestNavigator.Instance != null)
            QuestNavigator.Instance.Track("Harness Game");
    }

    void SpawnCorridorActors(Vector3 nimbusPos, Vector3 tanPos)
    {
        CleanupTempActors();

        // prefer real scene cutscene objects so sprites render in full color
        var sceneRoot = GameObject.Find("[OpeningCutsceneObjects]");
        if (sceneRoot != null)
        {
            var nT = sceneRoot.transform.Find("Cutscene_Nimbus");
            var tT = sceneRoot.transform.Find("Cutscene_MrTan");
            if (nT != null && tT != null)
            {
                usingSceneCutsceneActors = true;
                tempNimbusActor = nT.gameObject;
                tempMrTanActor = tT.gameObject;
                tempNimbusActor.transform.position = nimbusPos;
                tempMrTanActor.transform.position = tanPos;
                tempNimbusActor.SetActive(true);
                tempMrTanActor.SetActive(true);
                ResetActorBody(tempNimbusActor, false);
                ResetActorBody(tempMrTanActor, true);
                CharacterContactShadow.AttachToRoot(tempNimbusActor);
                CharacterContactShadow.AttachToRoot(tempMrTanActor);
                return;
            }
        }

        usingSceneCutsceneActors = false;
        tempNimbusActor = CloneNpcActor("NPC - Lobby Guide", "Cutscene_Nimbus", nimbusPos, flipX: false);
        tempMrTanActor = CloneNpcActor("NPC 3 - Mr. Tan", "Cutscene_MrTan", tanPos, flipX: true);
    }

    void ResetActorBody(GameObject actor, bool flipX)
    {
        if (actor == null) return;
        actor.layer = 0;
        var body = actor.transform.Find("Body");
        if (body != null)
        {
            body.gameObject.layer = 0;
            var sr = body.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.color = Color.white;
                sr.flipX = flipX;
                sr.sortingOrder = 22;
            }
        }
    }

    GameObject CloneNpcActor(string sourceName, string actorName, Vector3 startPos, bool flipX)
    {
        // find source npc even if inactive or hidden in another room
        GameObject src = GameObject.Find(sourceName);
        if (src == null)
        {
            var allTrigs = FindObjectsByType<DialogueTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < allTrigs.Length; i++)
            {
                if (allTrigs[i] != null && allTrigs[i].gameObject.name == sourceName)
                {
                    src = allTrigs[i].gameObject;
                    break;
                }
            }
        }

        Transform srcBody = src != null ? src.transform.Find("Body") : null;
        SpriteRenderer srcSr = srcBody != null ? srcBody.GetComponent<SpriteRenderer>() : null;
        NpcIdleAnim srcAnim = srcBody != null ? srcBody.GetComponent<NpcIdleAnim>() : null;

        var root = new GameObject(actorName);
        root.layer = 0;
        root.transform.position = startPos;

        var bodyGo = new GameObject("Body");
        bodyGo.layer = 0;
        bodyGo.transform.SetParent(root.transform, false);
        bodyGo.transform.localPosition = srcBody != null ? srcBody.localPosition : new Vector3(0f, 0.1676f, 0f);
        bodyGo.transform.localScale = srcBody != null ? srcBody.localScale : Vector3.one;

        var sr = bodyGo.AddComponent<SpriteRenderer>();
        Sprite picked = srcSr != null ? srcSr.sprite : null;
        if (picked == null && srcAnim != null && srcAnim.frames != null && srcAnim.frames.Length > 0)
            picked = srcAnim.frames[0];
        sr.sprite = picked;
        sr.color = Color.white;
        if (srcSr != null)
        {
            sr.sharedMaterial = srcSr.sharedMaterial;
            sr.sortingLayerID = srcSr.sortingLayerID;
            sr.sortingOrder = Mathf.Max(22, srcSr.sortingOrder);
        }
        else
        {
            sr.sortingOrder = 22;
        }
        sr.flipX = flipX;

        if (srcAnim != null && srcAnim.frames != null && srcAnim.frames.Length > 0)
        {
            var anim = bodyGo.AddComponent<NpcIdleAnim>();
            anim.target = sr;
            anim.frames = srcAnim.frames;
            anim.framesPerSecond = srcAnim.framesPerSecond;
        }

        CharacterContactShadow.AttachToRoot(root);
        return root;
    }

    void CleanupTempActors()
    {
        var dm = DialogueManager.Instance;
        if (dm != null)
        {
            dm.UnregisterCutsceneActor("Cutscene_MrTan");
            dm.UnregisterCutsceneActor("Cutscene_Nimbus");
        }
        if (tempMrTanActor != null)
        {
            if (usingSceneCutsceneActors) tempMrTanActor.SetActive(false);
            else Destroy(tempMrTanActor);
            tempMrTanActor = null;
        }
        if (tempNimbusActor != null)
        {
            if (usingSceneCutsceneActors) tempNimbusActor.SetActive(false);
            else Destroy(tempNimbusActor);
            tempNimbusActor = null;
        }
        usingSceneCutsceneActors = false;
    }

    List<DialogueLine> BuildCorridorOpeningLines(Vector3 playerEntryStop, Vector3 exitRight)
    {
        var list = new List<DialogueLine>();

        // brief beat then player walks in from off screen left while mr tan confronts nimbus
        var line1 = QuestNpcState.Line("Mr. Tan", "Bez. Open House doors open in ten minutes. Why are half our showcase stations still down?", expression: "sus");
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.4f,
            waitForCompletion = true
        });
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Player",
            targetPosition = new Vector2(playerEntryStop.x, playerEntryStop.y),
            duration = 1.35f,
            waitForCompletion = true
        });
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Player",
            lookDirection = Vector2.right,
            waitForCompletion = false
        });
        list.Add(line1);

        list.Add(QuestNpcState.Line("Bez", "I know, Mr. Tan! A huge traffic spike knocked the NYP Cloud offline and everyone is scrambling."));

        // mr tan warns nimbus and walks off right and despawns
        var line3 = QuestNpcState.Line("Mr. Tan", "Crowds are about to pack this building. Get every station working before parents arrive.", expression: "thinking");
        line3.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_MrTan",
            targetPosition = new Vector2(exitRight.x, exitRight.y - 0.3f),
            duration = 1.15f,
            waitForCompletion = true
        });
        line3.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.SetObjectActive,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_MrTan",
            boolValue = false,
            waitForCompletion = false
        });
        list.Add(line3);

        // nimbus sighs then turns left to spot the player
        list.Add(QuestNpcState.Line("Bez", "Ugh... why did my clubmates promise four live cloud demos right before deadline..."));

        var line5 = QuestNpcState.Line("Bez", "WAIT— how long have you been standing there?! Uh, pretend you heard nothing! Meet me at the lobby booth!");
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Cutscene_Nimbus",
            lookDirection = Vector2.left,
            waitForCompletion = false
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.Wait,
            timing = CutsceneEventTiming.BeforeLine,
            duration = 0.28f,
            waitForCompletion = true
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_Nimbus",
            targetPosition = new Vector2(exitRight.x, exitRight.y + 0.4f),
            duration = 1.05f,
            waitForCompletion = true
        });
        line5.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.SetObjectActive,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_Nimbus",
            boolValue = false,
            waitForCompletion = false
        });
        list.Add(line5);

        // pan smoothly onto player then show platform specific movement hint
        string moveHint = MobileControls.IsMobileActive
            ? "Use the bottom-left D-pad to walk down the corridor."
            : "Use WASD or Arrow keys to walk down the corridor.";

        var line6 = new DialogueLine
        {
            speakerName = "Narrator",
            sentence = moveHint,
            displayMode = DialogueDisplayMode.Narrator,
            typingSpeed = 0.024f
        };
        line6.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(playerEntryStop.x, playerEntryStop.y),
            duration = 0.65f,
            waitForCompletion = true
        });
        list.Add(line6);

        return list;
    }

    public static List<DialogueLine> GetNimbusFirstLobbyLines()
    {
        // silent protagonist style conversation where nimbus reacts to player offering help
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "Oh, it is you from the hallway! Sorry about panicking earlier, I am Bez from the Cloud Computing Club."),
            QuestNpcState.Line("Bez", "Wait... you actually know a bit about computers and want to help us fix the showcase?"),
            QuestNpcState.Line("Bez", "Seriously?! You are a lifesaver. Three stations broke around Level 3, plus Pixel's bonus website demo."),
            QuestNpcState.Line("Bez", "Fix the three stations to bring the NYP Cloud back to 100 percent and unlock the Hall of Fame and your Open House e-certificate!"),
            QuestNpcState.Line("Bez", "I unlocked all rooms in your top-left Quest and Teleport menu. Check around campus for clues too!")
        };
    }

    public static List<DialogueLine> GetNimbusEndingLines()
    {
        // relieved ending wrap up played before nimbus finish triggers bonus and hall of fame
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "Wait... hold on. Look at the Cloud Network bar—everything is actually back at 100 percent?!"),
            QuestNpcState.Line("Bez", "The booth screens, showcase videos, and WEI LI are all running cleanly right before the crowds hit!"),
            QuestNpcState.Line("Bez", "I cannot believe you pulled that off. I think I might actually get to take a nap after Open House."),
            QuestNpcState.Line("Bez", "Seriously, thank you so much for saving our showcase today. You definitely belong in NYP SIT!")
        };
    }

    public static List<DialogueLine> GetNimbusBriefing()
    {
        if (EndGameFlow.WaitingForNimbus) return GetNimbusEndingLines();
        return talkedToLobbyNimbus ? GetNimbusReminderLines() : GetNimbusFirstLobbyLines();
    }

    public static List<DialogueLine> GetNimbusReminderLines()
    {
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Bez", "Still catching my breath here! Open the top-left Quest menu to jump straight to any broken station."),
            QuestNpcState.Line("Bez", "Fix the booth screens, showcase video, and WEI LI first. Pixel's website needs all three back online.")
        };
    }

    public static void ApplyAllNpcScriptsInScene()
    {
        var lobbyNimbus = GameObject.Find("NPC - Lobby Guide");
        if (lobbyNimbus != null)
        {
            var trig = lobbyNimbus.GetComponent<DialogueTrigger>();
            if (trig != null)
            {
                if (EndGameFlow.WaitingForNimbus)
                {
                    appliedNimbusEnding = true;
                    trig.SetLines(GetNimbusEndingLines());
                }
                else
                {
                    trig.SetLines(talkedToLobbyNimbus ? GetNimbusReminderLines() : GetNimbusFirstLobbyLines());
                }
                trig.AddCompletionListener(OnLobbyNimbusTalked);
            }
        }

        // casual poly student dialogue that continues naturally after the arrival greeting
        ApplyQuestNpc("Station - Wire Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "Welcome to the Course Advisor booth! I'm Ada, and I run Algorithm Chef."),
                QuestNpcState.Line("Ada", "Visitors tell us what they like, and our algorithm recommends the NYP modules and careers that fit them."),
                QuestNpcState.Line("Ada", "Since the storm hit, it's recommending Scuba Diving to future AI engineers. Not ideal."),
                QuestNpcState.Line("Ada", "Read the student's profile, RECOMMEND the cards that fit their diploma and REJECT the rest. Ready to cook?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "No rush! The conveyor is still full of mixed-up cards. Ready to sort them out?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Ada", "Steady lah! Every student is getting the right modules again. The algorithm is back on track."),
                QuestNpcState.Line("Ada", "It runs on cloud servers, so it can help every visitor at the Open House at once. Go tell Bez!")
            });

        ApplyQuestNpc("Station - File Transfer",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "Awesome, you made it over to my desk! Just ignore the flashing red PCs behind me."),
                QuestNpcState.Line("Denni", "My Open House video was halfway up to the cloud when a few lab PCs got hacked."),
                QuestNpcState.Line("Denni", "If we don't slice every cable touching the hacked PCs, the whole lab network goes down."),
                QuestNpcState.Line("Denni", "Help me cut the hacked PCs loose and keep the healthy ones linked to the server?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "Still blinking red over here! Ready to jump back in and cut those hacked PCs loose?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Denni", "YES! Hacked PCs locked out and my video is live on every screen! Totally planned that."),
                QuestNpcState.Line("Denni", "Okay maybe not, you seriously saved my life here. Solid network instincts!")
            });

        ApplyQuestNpc("NPC 1 - Server Admin",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "Good, you came over. Keep it low, Mr. Tan is right down the hall by the Server Room."),
                QuestNpcState.Line("Wei Li", "A huge Open House traffic storm jammed our AI servers, and my pass is stuck inside the lab."),
                QuestNpcState.Line("Wei Li", "If Mr. Tan finds out I locked myself out of my own showcase, I am completely toast."),
                QuestNpcState.Line("Wei Li", "Check WEI LI's terminal over there first, then see if you can talk Mr. Tan into letting you reboot it!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "WEI LI is at the terminal nearby and Mr. Tan is guarding the Server Room door. Please do not mention my pass.")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Wei Li", "Wait, you got WEI LI rebooted AND Mr. Tan did not murder me?! Actual legend."),
                QuestNpcState.Line("Wei Li", "Remind me to buy you iced milo from the canteen after Open House.")
            });

        ApplyQuestNpc("NPC 2 - AI Assistant",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("WEI LI", "[BEEP TRAFFIC STORM OVERLOAD] Core AI workers jammed on Cloud Cluster B. Running on 2 percent brainpower!"),
                QuestNpcState.Line("WEI LI", "Fun fact: AI chatbots do not think inside your phone. The heavy lifting runs on cloud servers."),
                QuestNpcState.Line("WEI LI", "My server node inside the Server Room needs a quick reboot before visitors ask me for canteen directions."),
                QuestNpcState.Line("WEI LI", "Mr. Tan holds the Server Room keycard. Talk to him and mention error code ERR_TRAFFIC_STORM!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("WEI LI", "[STATUS STILL CRASHED] Talk to Mr. Tan by the Server Room door and tell him I threw ERR_TRAFFIC_STORM!")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("WEI LI", "[ERR_TRAFFIC_STORM] Boot loop... Talk to Wei Li the Server Admin first, he knows what went down.")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("WEI LI", "[SYSTEM ONLINE] Cloud AI servers are back at 100 percent! Canteen queries no longer return rice poetry."),
                QuestNpcState.Line("WEI LI", "Thank you, human! I am ready to guide Open House visitors again.")
            });

        ApplyQuestNpc("NPC 3 - Mr. Tan",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Another visitor standing outside the Server Room? Doors open any minute and I have no time for pranks.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "You are telling me WEI LI crashed inside and Wei Li sent you to help reboot the node?", expression: "thinking"),
                QuestNpcState.Line("Mr. Tan", "Students do not just walk into the SIT Server Room without a clear, logical reason."),
                QuestNpcState.Line("Mr. Tan", "Alright, you have my attention. Convince me why I should unlock this door.", expression: "thinking")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Back again? The Server Room is still locked. Give me one solid reason why I should let you in.", expression: "sus")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Hold on. The Server Room is strictly off limits to Open House visitors.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "Check with Wei Li or WEI LI's terminal first if something actually broke. I need facts.", expression: "neutral")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "WEI LI is back online and nothing caught fire. Sharp reasoning, just do not touch the breakers on your way out.", expression: "convinced")
            });

        ApplyQuestNpc("Station - Harness Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Nice, ready to save our booth site while I finish my Chagee? Respect for fixing the other stations."),
                QuestNpcState.Line("Pixel", "Since the page is stuck on Error 503, we are using an AI website builder in the cloud to rebuild it."),
                QuestNpcState.Line("Pixel", "Catch is, AI follows its harness, which is just the rules and instructions you give it."),
                QuestNpcState.Line("Pixel", "Tell it to make it pop and it literally adds popcorn GIFs. Want to help me write a clean brief?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Website is still throwing 503s while my ice melts. Want to jump back in and fix the prompt?")
            },
            locked: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Yeah, all the warning lights are blinking red and our booth site just says Error 503."),
                QuestNpcState.Line("Pixel", "Nothing to stress yet though, my site depends on the screens, showcase video, and WEI LI. Fix those three first!")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Clean layout, zero errors, and not a single popcorn GIF. Honestly, best Open House rescue ever."),
                QuestNpcState.Line("Pixel", "You should totally join SIT next year so you can carry my lab projects while I nap.")
            });
    }

    static void ApplyNpc(string goName, List<DialogueLine> lines)
    {
        var go = GameObject.Find(goName);
        if (go == null) return;
        var trig = go.GetComponent<DialogueTrigger>();
        if (trig != null) trig.SetLines(lines);
    }

    static void ApplyQuestNpc(
        string goName,
        List<DialogueLine> intro,
        List<DialogueLine> reentry = null,
        List<DialogueLine> wait = null,
        List<DialogueLine> locked = null,
        List<DialogueLine> done = null)
    {
        var go = GameObject.Find(goName);
        if (go == null) return;
        var qns = go.GetComponent<QuestNpcState>();
        if (qns != null)
            qns.SetScriptSets(intro, reentry, wait, locked, done);
        else
            ApplyNpc(goName, intro);
    }

    public static List<DialogueLine> GetCluePickupLines(string clueId)
    {
        string text;
        switch (clueId)
        {
            case "ray_pass":
                text = "You collected Wei Li's Server Pass Note! He hid his pass under the keyboard and locked himself out. Show this to Mr. Tan!";
                break;
            case "byte_log":
                text = "You collected WEI LI's Crash Log Printout! Error code ERR_TRAFFIC_STORM overloaded the Cloud AI Node. Great proof for Mr. Tan!";
                break;
            default:
                text = "You collected the Open House Traffic Spike Chart! Visitor QR scans spiked 400 percent right before the NYP Cloud crashed.";
                break;
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };
    }

    public static List<DialogueLine> GetLabNoteLines(string noteId)
    {
        string text;
        if (noteId == "wire")
        {
            text = "A messy marker sketch on the lab whiteboard reads: Recommendation algorithm = compare what you like with each item's tags. Match? Recommend it. No match? Filter it out!";
        }
        else
        {
            text = "Sticky notes cover the lab whiteboard: The cloud is real computers in data centres over the internet. Upload once, open on any device!";
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.024f
            }
        };
    }
}
