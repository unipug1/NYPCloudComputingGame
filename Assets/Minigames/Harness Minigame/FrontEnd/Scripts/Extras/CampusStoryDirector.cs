using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CampusStoryDirector : MonoBehaviour
{
    public static CampusStoryDirector Instance { get; private set; }
    public static bool IsOpeningCutsceneRunning { get; private set; }

    static bool playedOpeningThisSession;
    GameObject tempMrTanActor;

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
        IsOpeningCutsceneRunning = false;
        if (Instance != null)
        {
            Instance.StopAllCoroutines();
            Instance.CleanupTempActor();
        }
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
        if (playedOpeningThisSession || IsOpeningCutsceneRunning) return;

        var nav = QuestNavigator.Instance;
        string mapScene = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name != mapScene) return;

        var qm = QuestManager.Instance;
        bool hasProgress = qm != null && qm.quests.Exists(q => q.completed);
        if (hasProgress)
        {
            playedOpeningThisSession = true;
            return;
        }

        playedOpeningThisSession = true;
        IsOpeningCutsceneRunning = true;
        StartCoroutine(PlayOpeningCutsceneRoutine());
    }

    IEnumerator PlayOpeningCutsceneRoutine()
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
        yield return new WaitForSecondsRealtime(0.2f);

        DialogueManager dm = null;
        GameObject nimbus = null;
        float settle = 0f;
        while (settle < 2f)
        {
            dm = DialogueManager.Instance;
            nimbus = GameObject.Find("NPC - Lobby Guide");
            if (dm != null && nimbus != null && !dm.IsDialogueRunning) break;
            settle += Time.unscaledDeltaTime;
            yield return null;
        }

        if (dm == null || nimbus == null || dm.IsDialogueRunning)
        {
            IsOpeningCutsceneRunning = false;
            yield break;
        }

        Vector3 nimbusPos = nimbus.transform.position;
        Vector3 tanStart = new Vector3(nimbusPos.x + 5f, nimbusPos.y - 5f, nimbusPos.z);
        Vector3 tanMeet = new Vector3(nimbusPos.x + 2.2f, nimbusPos.y, nimbusPos.z);
        Vector3 tanExit = new Vector3(nimbusPos.x + 5f, nimbusPos.y - 6f, nimbusPos.z);

        SpawnTempMrTan(tanStart);
        dm.RegisterCutsceneActor("NPC - Lobby Guide", nimbus);
        if (tempMrTanActor != null)
            dm.RegisterCutsceneActor("Cutscene_MrTan", tempMrTanActor);

        var lines = BuildOpeningCutscene(nimbusPos, tanMeet, tanExit);
        bool finished = false;
        dm.StartDialogue(lines, () => finished = true);

        while (!finished)
            yield return null;

        CleanupTempActor();
        IsOpeningCutsceneRunning = false;
    }

    void SpawnTempMrTan(Vector3 startPos)
    {
        CleanupTempActor();
        var realTan = GameObject.Find("NPC 3 - Mr. Tan");
        Transform realBody = realTan != null ? realTan.transform.Find("Body") : null;
        SpriteRenderer realSr = realBody != null ? realBody.GetComponent<SpriteRenderer>() : null;
        NpcIdleAnim realAnim = realBody != null ? realBody.GetComponent<NpcIdleAnim>() : null;

        tempMrTanActor = new GameObject("Cutscene_MrTan");
        tempMrTanActor.transform.position = startPos;

        var bodyGo = new GameObject("Body");
        bodyGo.transform.SetParent(tempMrTanActor.transform, false);
        bodyGo.transform.localPosition = realBody != null ? realBody.localPosition : new Vector3(0f, 0.1676f, 0f);

        var sr = bodyGo.AddComponent<SpriteRenderer>();
        if (realSr != null)
        {
            sr.sprite = realSr.sprite;
            sr.sharedMaterial = realSr.sharedMaterial;
            sr.sortingLayerID = realSr.sortingLayerID;
            sr.sortingOrder = realSr.sortingOrder;
        }
        sr.flipX = true;

        if (realAnim != null && realAnim.frames != null && realAnim.frames.Length > 0)
        {
            var anim = bodyGo.AddComponent<NpcIdleAnim>();
            anim.target = sr;
            anim.frames = realAnim.frames;
            anim.framesPerSecond = realAnim.framesPerSecond;
        }

        CharacterContactShadow.AttachToRoot(tempMrTanActor);
    }

    void CleanupTempActor()
    {
        if (DialogueManager.Instance != null)
            DialogueManager.Instance.UnregisterCutsceneActor("Cutscene_MrTan");
        if (tempMrTanActor != null)
        {
            Destroy(tempMrTanActor);
            tempMrTanActor = null;
        }
    }

    public static List<DialogueLine> BuildOpeningCutscene(Vector3 nimbusPos, Vector3 tanMeet, Vector3 tanExit)
    {
        var list = new List<DialogueLine>();

        // pan linearly to nimbus at the lobby booth before greeting
        var line1 = QuestNpcState.Line("Nimbus", "Ugh... hey. Welcome to the NYP SIT Open House booth. You are either super early or we are way behind.");
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraZoom,
            timing = CutsceneEventTiming.BeforeLine,
            value = 5.2f,
            duration = 0.85f,
            waitForCompletion = false
        });
        line1.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(nimbusPos.x, nimbusPos.y),
            duration = 0.9f,
            waitForCompletion = true
        });
        list.Add(line1);

        // mr tan walks up to check on the showcase demos
        var line2 = QuestNpcState.Line("Mr. Tan", "Nimbus. Doors open in ten minutes. Are all the live showcase demos actually ready?", expression: "thinking");
        line2.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(nimbusPos.x + 1.1f, nimbusPos.y),
            duration = 1.0f,
            waitForCompletion = false
        });
        line2.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Cutscene_MrTan",
            targetPosition = new Vector2(tanMeet.x, tanMeet.y),
            duration = 1.25f,
            waitForCompletion = true
        });
        line2.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "Cutscene_MrTan",
            lookDirection = Vector2.left,
            waitForCompletion = false
        });
        line2.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.FaceNpc,
            timing = CutsceneEventTiming.BeforeLine,
            targetName = "NPC - Lobby Guide",
            lookDirection = Vector2.right,
            waitForCompletion = false
        });
        list.Add(line2);

        // mr tan warns about crowds and walks off after the line
        var line3 = QuestNpcState.Line("Mr. Tan", "Crowds are about to pack this building. No crashing screens in front of parents, understood?", expression: "sus");
        line3.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.MoveNpc,
            timing = CutsceneEventTiming.AfterLine,
            targetName = "Cutscene_MrTan",
            targetPosition = new Vector2(tanExit.x, tanExit.y),
            duration = 1.2f,
            waitForCompletion = true
        });
        list.Add(line3);

        // nimbus vents about clubmates and recruits the player
        var line4 = QuestNpcState.Line("Nimbus", "Understood, Mr. Tan... My clubmates over scoped every demo, and a huge traffic spike just knocked the NYP Cloud offline.");
        line4.cutsceneEvents.Add(new DialogueCutsceneEvent
        {
            type = CutsceneEventType.CameraPan,
            timing = CutsceneEventTiming.BeforeLine,
            targetPosition = new Vector2(nimbusPos.x, nimbusPos.y),
            duration = 0.45f,
            waitForCompletion = true
        });
        list.Add(line4);

        list.Add(QuestNpcState.Line("Nimbus", "Booth screens are dead, showcase videos will not upload, BYTE crashed in the Server Room, and Pixel's site is throwing 503 errors."));
        list.Add(QuestNpcState.Line("Nimbus", "Look, you seem sharp. Help me bail us out today? Pick any quest on the left, and keep an eye out for stray clues and lab notes."));

        return list;
    }

    public static List<DialogueLine> GetNimbusBriefing()
    {
        return new List<DialogueLine>
        {
            QuestNpcState.Line("Nimbus", "Still trying to catch my breath here. The NYP Cloud keeps our screens, showcase video, AI guide, and booth site running."),
            QuestNpcState.Line("Nimbus", "Pick any quest on the left to jump straight there, or explore campus for stray clues and lab whiteboard notes."),
            QuestNpcState.Line("Nimbus", "Fix the booth screens, showcase video, and BYTE first. Pixel's website needs all three back online.")
        };
    }

    public static void ApplyAllNpcScriptsInScene()
    {
        // apply complete phase two story script to all main scene quest npcs
        ApplyNpc("NPC - Lobby Guide", GetNimbusBriefing());

        ApplyQuestNpc("Station - Wire Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Network Technician", "Heya, welcome to the network rack! Easy fix here, someone tripped and yanked half these rack cables loose."),
                QuestNpcState.Line("Network Technician", "Servers work like power strips and internet pipes. Without both wired in cleanly, data has nowhere to travel."),
                QuestNpcState.Line("Network Technician", "Match each cable to the right port so our booth screens wake back up. Ready to plug them in?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Network Technician", "No rush at all! Those rack cables are still dangling. Ready to hop back in and wire them up?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Network Technician", "Steady lah, power and network are all green! Every booth screen in the building just lit back up.")
            });

        ApplyQuestNpc("Station - File Transfer",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Archie", "WELCOME TO THE SHOWCASE ROOM! Everything is totally under control, just ignore the giant red upload warnings behind me!"),
                QuestNpcState.Line("Archie", "Okay fine, when the cloud crashed, all our Open House videos and someone's 300 cat photos got stuck mid upload."),
                QuestNpcState.Line("Archie", "Cloud storage is like a shared online locker. Upload a file once to a data centre, and any screen can download it."),
                QuestNpcState.Line("Archie", "Actually, you look like you have solid instincts. Help me push this showcase video up to the cloud?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Archie", "Still blinking red over here! Ready to give that showcase video upload another shot?")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Archie", "YES! Video is live on every screen! Hey, not bad at all, you have definitely got real cloud instincts.")
            });

        ApplyQuestNpc("NPC 1 - Server Admin",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Ray", "Shhh! Keep your voice down, I accidentally locked myself out of the Server Room right when BYTE crashed!"),
                QuestNpcState.Line("Ray", "A massive Open House traffic storm hit our AI servers, and if Mr. Tan finds out I lost my pass, I am toast."),
                QuestNpcState.Line("Ray", "Check BYTE's terminal over there first, then see if you can talk Mr. Tan into letting you inside to reboot it!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Ray", "BYTE is at the terminal nearby, and Mr. Tan is guarding the Server Room door. Please do not mention I lost my pass.")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Ray", "You got BYTE rebooted AND Mr. Tan did not murder me?! Legend. Remind me to buy you iced milo later.")
            });

        ApplyQuestNpc("NPC 2 - AI Assistant",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "[BEEP TRAFFIC STORM OVERLOAD] Core AI workers jammed on Cloud Cluster B. Local terminal only has half a brain right now!"),
                QuestNpcState.Line("BYTE", "AI chatbots do not think inside your phone. The heavy thinking runs on cloud servers, and my node needs a hard reboot."),
                QuestNpcState.Line("BYTE", "Mr. Tan holds the Server Room keycard. Convince him it is an emergency and mention error code ERR_TRAFFIC_STORM!")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "[STATUS STILL CRASHED] Talk to Mr. Tan by the Server Room door. Tell him BYTE threw ERR_TRAFFIC_STORM!")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "[ERR_TRAFFIC_STORM] Boot loop... Talk to Ray the Server Admin first, he knows what went down.")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("BYTE", "[SYSTEM ONLINE] Cloud AI servers are back at 100%! Canteen menu queries no longer return rice poetry. Thank you, human!")
            });

        ApplyQuestNpc("NPC 3 - Mr. Tan",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Another visitor by the Server Room? Doors open any minute and I do not have time for pranks.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "You say BYTE crashed inside and needs a reboot? Nobody enters without a solid reason, so convince me.", expression: "thinking")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Back again? The Server Room door is still locked. Give me one solid reason why I should let you in.", expression: "sus")
            },
            wait: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "Hold on. The Server Room is strictly off limits to Open House visitors.", expression: "sus"),
                QuestNpcState.Line("Mr. Tan", "Check with Ray or BYTE's terminal first if something broke. I am not opening this door without facts.", expression: "neutral")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Mr. Tan", "BYTE is back online and nothing caught fire. Sharp reasoning, just do not touch the breakers on your way out.", expression: "convinced")
            });

        ApplyQuestNpc("Station - Harness Game",
            intro: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Hey, you actually fixed the rest of the cloud while I finished my Chagee. Nice."),
                QuestNpcState.Line("Pixel", "Our booth website is still stuck on Error 503, so we are using an AI website builder in the cloud to rebuild it fast."),
                QuestNpcState.Line("Pixel", "Catch is, AI follows its harness, the rules and instructions you give it. Tell it make it pop and you get popcorn. Ready?")
            },
            reentry: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Website is still throwing 503s while my ice melts. Want to jump back in and fix the prompt?")
            },
            locked: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Yeah, all the warning lights are blinking red, and our booth website just says Error 503."),
                QuestNpcState.Line("Pixel", "Nothing to stress yet though, my site depends on the screens, showcase video, and BYTE. Fix those three first!")
            },
            done: new List<DialogueLine>
            {
                QuestNpcState.Line("Pixel", "Clean layout, zero errors, and not a single popcorn GIF. Honestly, best Open House rescue I have seen.")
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
                text = "You collected Ray's Server Pass Note! Looks like Ray hid his pass under the keyboard and locked himself out. Show this to Mr. Tan!";
                break;
            case "byte_log":
                text = "You collected BYTE's Crash Log Printout! 'FATAL: ERR_TRAFFIC_STORM - Cloud AI Node overloaded during Open House.' Great evidence for Mr. Tan!";
                break;
            default:
                text = "You collected the Open House Traffic Spike Chart! Visitor QR scans spiked 400 percent at 9am right before the NYP Cloud faceplanted.";
                break;
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.025f
            }
        };
    }

    public static List<DialogueLine> GetLabNoteLines(string noteId)
    {
        string text;
        if (noteId == "wire")
        {
            text = "A messy marker sketch on the lab whiteboard reads: 'RULE 1: Servers need BOTH power and network cables. Cut the link and data cannot travel!'";
        }
        else
        {
            text = "Sticky notes cover the lab whiteboard: 'THE CLOUD = real computers in data centres you reach over the internet. Upload once, open on any device!'";
        }
        return new List<DialogueLine>
        {
            new DialogueLine
            {
                speakerName = "Narrator",
                sentence = text,
                displayMode = DialogueDisplayMode.Narrator,
                typingSpeed = 0.025f
            }
        };
    }
}
