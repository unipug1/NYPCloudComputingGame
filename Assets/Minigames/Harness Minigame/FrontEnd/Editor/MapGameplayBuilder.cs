#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

// Tools > Gameplay > Build Map Gameplay (newmap)
// Makes the team's new map (newmap) the playable hub. Safe to run again: everything it adds
// lives under "Gameplay (generated)" and is rebuilt each time. The map itself is not touched.
//  - copies the team's prototype Player (sprite-sheet animations, DoorTransition chevron wipe),
//    the minimap canvas/manager/cameras and the 2D light from MinimapTest
//  - one MapZone + minimap RoomData per room, worked out from the tilemaps
//  - Lobby guide NPC, Server Admin (server down), AI Assistant (-> LLM minigame)
//  - quest stations: File Transfer, Wire Game, Harness Game (+ quest panel teleport spots)
//  - dialogue box + interact prompt UI
public static class MapGameplayBuilder
{
    const string SCENE = "Assets/Scenes/newmap.unity";
    const string PROTO = "Assets/Scenes/MinimapTest.unity";       // team's player/door/minimap prototype
    const string ART = "Assets/Minigames/Harness Minigame/FrontEnd/Art/";
    const string ROOT_NAME = "Gameplay (generated)";
    const int MINIMAP_LAYER = 6;

    static Sprite box, circle;
    static TMP_FontAsset font;
    static int baseOrder = 10;        // sorting order for characters (taken from the player)

    class Room
    {
        public string id, name;
        public GameObject root;
        public List<Tilemap> floors = new List<Tilemap>();
        public Bounds bounds;
        public List<Vector3> cells = new List<Vector3>();   // walkable cell centres
        public Vector3 step = Vector3.one;                   // world size of one cell
        public Vector3 centroid;
        public readonly List<Vector3> taken = new List<Vector3>();
    }

    static List<Tilemap> blockers = new List<Tilemap>();
    static List<Room> rooms = new List<Room>();

    [MenuItem("Tools/Gameplay/Build Map Gameplay (newmap)")]
    public static void Build() => Build(SCENE);

    // also used by Tools > Map > Build Sector Map on its own scene
    // Re-applies only Denni's map changes on top of a scene someone else edited by hand (e.g. Wei Li's newmap),
    // instead of rebuilding the whole "Gameplay (generated)" group (that would undo their hand edits:
    // pixel billboards, moved quest spawn points, dialogue UI, lighting...).
    // Rebuilds only: the Hall of Fame contents (posters, booth students, course props) and the roaming visitors,
    // and tidies stray floor tiles. Everything else in the scene is left exactly as it was.
    [MenuItem("Tools/Open House/Apply Denni fixes (keep hand edits)")]
    public static void ApplyOnTop()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != SCENE) scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        var gen = scene.GetRootGameObjects().FirstOrDefault(r => r.name == ROOT_NAME);
        var hallLayout = scene.GetRootGameObjects().Select(r => r.GetComponent<TrophyHallLayout>()).FirstOrDefault(l => l != null);
        if (gen == null || hallLayout == null) { Debug.LogError("[Gameplay] Patch: no '" + ROOT_NAME + "' or Trophy Hall layout in " + scene.path); return; }
        PrepareSprites();
        font = TMP_Settings.defaultFontAsset;
        var playerGo = gen.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).FirstOrDefault(g => g.CompareTag("Player"));
        var psr = playerGo != null ? playerGo.GetComponentInChildren<SpriteRenderer>() : null;
        if (psr != null) baseOrder = psr.sortingOrder;
        // every NPC uses the player's sprite size + anchor (the player already uses its sheet here, so copy its import settings)
        if (psr != null && psr.sprite != null)
        {
            charPPU = psr.sprite.pixelsPerUnit;
            charPivot = new Vector2(psr.sprite.pivot.x / psr.sprite.rect.width, psr.sprite.pivot.y / psr.sprite.rect.height);
        }
        foreach (var sheet in System.IO.Directory.GetFiles(CHAR_ART, "*-idle.png"))
            SheetFrames(System.IO.Path.GetFileName(sheet), 4, 1);       // re-imports any sheet that isn't the player's size

        bodies.Clear();
        kept.Clear();
        TidyMap(scene);
        FloorsUnderShadows(scene);
        ReadRooms(scene);
        var lobby = rooms.FirstOrDefault(r => r.id == "sit_lvl3_lobby") ?? Find("lobby") ?? rooms[0];
        var winner = Find("winnerroom");
        var guide = gen.transform.Find("NPC - Lobby Guide");
        if (winner == null || guide == null) { Debug.LogError("[Gameplay] Patch: winner room or lobby guide missing"); return; }

        var rebuild = new System.Text.RegularExpressions.Regex(
            @"^(NPC - Winner Host|Hall of Fame Banner|Trophy - |Rug \d|Palm [LR]$|Hall Poster - |Plant B[LR]$|Hall of Fame Board|World Map$|Sign - |Course - |Booth - |Pad - Back to Lobby|C\d\d (prop [LR]|plant)$|Roaming Visitor)");
        // things placed by hand keep their spot
        Vector3? landing = null;
        var host = gen.transform.Find("NPC - Winner Host");
        if (host != null) { kept[host.name] = host.position; var l = host.Find("Winner Room Landing (move me)"); if (l != null) landing = l.position; }
        var doomed = new List<GameObject>();
        foreach (Transform c in gen.transform)
        {
            if (rebuild.IsMatch(c.name))
            {
                if (c.name.StartsWith("Roaming Visitor")) kept[c.name] = c.position;
                doomed.Add(c.gameObject);
            }
            else foreach (var r in rooms) if (r.bounds.Contains(new Vector3(c.position.x, c.position.y, r.bounds.center.z))) r.taken.Add(c.position);
        }
        foreach (var d in doomed) Object.DestroyImmediate(d);

        TrophyHall(gen, lobby, winner, hallLayout, guide.position);
        RoamingVisitors(gen);
        var newHost = gen.transform.Find("NPC - Winner Host");
        var newLand = newHost != null ? newHost.Find("Winner Room Landing (move me)") : null;
        if (newLand != null && landing.HasValue) newLand.position = landing.Value;


        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Gameplay] Patch applied: rebuilt " + doomed.Count + " hall/visitor objects, kept every other hand edit");
    }

    public static void Build(string scenePath)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        PrepareSprites();
        font = TMP_Settings.defaultFontAsset;

        // NPCs / visitors you moved by hand keep their spot: remember where each one stands before rebuilding
        // (to reset them all, delete "Gameplay (generated)" and build again)
        kept.Clear();
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == ROOT_NAME)
                foreach (Transform c in r.transform)
                    if ((c.name.StartsWith("NPC") || c.name.StartsWith("Roaming Visitor") || c.GetComponent<DialogueTrigger>() != null)
                        && !c.name.StartsWith("Booth - "))      // Hall of Fame students: always placed by the builder (the hall is rebuilt too)
                        kept[c.name] = c.position;
        foreach (var r in scene.GetRootGameObjects())
            if (r.name == ROOT_NAME || r.name == "QuestAreas") Object.DestroyImmediate(r);
        var gen = new GameObject(ROOT_NAME);

        // ---------- rooms from the tilemaps ----------
        bodies.Clear();
        MakeWinnerRoom(scene);
        TidyMap(scene);
        FloorsUnderShadows(scene);
        ReadRooms(scene);
        if (rooms.Count == 0) { Debug.LogError("[Gameplay] No rooms (Grid objects) found in " + scenePath); return; }
        var lobby = rooms.FirstOrDefault(r => r.id == "sit_lvl3_lobby") ?? Find("lobby") ?? rooms[0];
        var winner = Find("winnerroom");

        // ---------- copy the team's prototype pieces ----------
        var copied = CopyFromPrototype(scene, gen);
        var player = copied.player;
        if (player == null) { Debug.LogError("[Gameplay] No player found in " + PROTO); return; }
        var sr = player.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) baseOrder = sr.sortingOrder;
        UsePlayerAnimations(player, sr);

        // ---------- player ----------
        // spawn: top-left of the lobby (west end of the north corridor)
        var topLeft = lobby.cells.Count > 0
            ? lobby.cells.Where(c => c.y > lobby.bounds.max.y - 5f).OrderBy(c => c.x).First() + new Vector3(3f, 0)
            : lobby.centroid;
        var spawn = FreeSpot(lobby, topLeft, 2f);
        lobby.taken.Add(spawn);
        player.transform.position = spawn;
        var startMarker = new GameObject("Player Start");          // the pause menu's reset sends the player back here
        startMarker.transform.SetParent(gen.transform, false);
        startMarker.transform.position = spawn;
        player.tag = "Player";
        if (player.GetComponent<ZoneTracker>() == null) player.AddComponent<ZoneTracker>();
        PlayerMinimapIcon(player.transform, sr);

        // ---------- UI: interact prompt + dialogue box ----------
        var (interactionUI, dialogueManager) = MakeDialogueUI(gen);
        var pi = player.GetComponent<PlayerInteraction>();
        if (pi == null) pi = player.AddComponent<PlayerInteraction>();
        var pso = new SerializedObject(pi);
        pso.FindProperty("interactionUI").objectReferenceValue = interactionUI;
        pso.FindProperty("dialogueManager").objectReferenceValue = dialogueManager;
        pso.ApplyModifiedPropertiesWithoutUndo();

        // ---------- NPCs ----------
        var guide = MakeNpc(gen, "NPC - Lobby Guide", "Nimbus", new Color32(255, 204, 64, 255),
            FreeSpot(lobby, LobbyCentre(lobby), 2.5f),
            new[]
            {
                ("Nimbus", "Hi, welcome to NYP Open House! I'm Nimbus, a student ambassador from the School of Information Technology."),
                ("Nimbus", "Bad timing though... so many visitors scanned our QR codes at once that a Traffic Storm crashed the NYP Cloud."),
                ("Nimbus", "No cloud means no booth screens, no showcase video, no AI guide and no website. On Open House day!"),
                ("Nimbus", "You look like you know your way around tech. Want to be our Junior Cloud Engineer for today?"),
                ("Nimbus", "Click a quest on the left and I'll send you straight there. WASD to walk, E to talk, M for the map, Esc to pause."),
                ("Nimbus", "Fix all 4 and you unlock the Hall of Fame. Ray, our Server Admin in the " + NameOf("north_east", "North East Room") + ", needs help the most. Good luck!"),
            });
        lobby.taken.Add(guide.transform.position);
        guide.AddComponent<GuideProgress>();
        // after the last quest: "meet Nimbus in the lobby" - the guide path leads here, and finishing the chat
        // brings up the Hall of Fame / end game choice (EndGameFlow)
        var meet = guide.AddComponent<MapArea>();
        meet.areaName = lobby.name;
        meet.questName = EndGameFlow.MeetNimbus;
        var finish = guide.AddComponent<NimbusFinish>();
        UnityEventTools.AddPersistentListener(DialogueCompletedEvent(guide.GetComponent<DialogueTrigger>()), finish.Talked);

        var ne = Find("north_east") ?? Find("north");
        if (ne != null)
        {
            // LLM Game is told in order: Ray (what happened) -> BYTE (what it needs) -> Mr. Tan (the minigame)
            var admin = MakeNpc(gen, "NPC 1 - Server Admin", "Ray (Server Admin)", new Color32(255, 128, 64, 255),
                FreeSpot(ne, ne.centroid + new Vector3(-3f, 0), 2.5f),
                new[]
                {
                    ("Ray", "AAAH! A visitor! Sorry, sorry. It's been a long morning. The Traffic Storm knocked out our AI cloud service."),
                    ("Ray", "Normally our AI runs on servers in the cloud. You type a question, the cloud does the heavy thinking, and the answer comes back in seconds."),
                    ("Ray", "But since the crash, our AI Assistant has been... confused. Someone asked it for the canteen menu and it wrote a poem about rice."),
                    ("Ray", "BYTE needs a reboot, but its servers are in the server room and Mr. Tan won't let anyone in during Open House."),
                    ("Ray", "Talk to BYTE first, then talk your way past Mr. Tan. Tell him the truth about the crash - he hates made-up stories."),
                });
            ne.taken.Add(admin.transform.position);
            var rayState = Story(admin, "LLM Game", null, new[]
            {
                ("Ray", "You got past Mr. Tan AND rebooted BYTE? It just explained the Cybersecurity diploma to a whole family. Not one rice poem!"),
            });
            InOrder(admin, rayState, 0, 1, null);
            AddQuestArea(admin, ne, "LLM Game");      // the quest list / arrow sends visitors to Ray first

            var ai = MakeNpc(gen, "NPC 2 - AI Assistant", "BYTE (AI Assistant)", new Color32(80, 220, 140, 255),
                FreeSpot(ne, admin.transform.position + new Vector3(3f, 0), 2.5f),
                new[]
                {
                    ("BYTE", "Hello! I am BYTE, the booth's AI Assistant. I live in the cloud. Well... I did. Now I mostly live in error.log."),
                    ("BYTE", "The crash scrambled me. Someone asked for the canteen menu and I wrote a poem about rice. Not my finest moment."),
                    ("BYTE", "My servers are behind the server room door, and Mr. Tan is guarding it. Convince him to let you in so we can reboot me!"),
                });
            ne.taken.Add(ai.transform.position);
            var byteState = Story(ai, "LLM Game", null, new[]
            {
                ("BYTE", "Rebooted! Systems normal - I'm answering visitors' course questions at cloud speed again. Thank you, Junior Cloud Engineer!"),
            });
            InOrder(ai, byteState, 1, 2, new[]
            {
                ("BYTE", "H-hello... I'm BYTE, the booth's AI. Everything is... sc-scrambled."),
                ("BYTE", "Ray the Server Admin knows what happened. Please talk to him first!"),
            });

            // Mr. Tan guards the server room and runs the LLM Game (art: Assets/OpenHouse/Art/Characters/teacher-blazer-idle.png)
            var tan = MakeNpc(gen, "NPC 3 - Mr. Tan", "Mr. Tan (Lecturer)", new Color32(120, 140, 200, 255),
                FreeSpot(ne, ai.transform.position + new Vector3(3f, 0), 2.5f),
                new[]
                {
                    ("Mr. Tan", "Hmm. Another visitor at my server room door."),
                    ("Mr. Tan", "Nobody goes in during Open House without a very good reason. Go on then - convince me."),
                });
            ne.taken.Add(tan.transform.position);
            var tanState = Story(tan, "LLM Game", null, new[]
            {
                ("Mr. Tan", "BYTE's back and nothing is on fire. Good work. Still - don't touch anything."),
            });
            InOrder(tan, tanState, 2, 0, new[]
            {
                ("Mr. Tan", "The server room is off limits to visitors, sorry."),
                ("Mr. Tan", "If you need something, Ray the Server Admin is just over there."),
            });
            var tso = new SerializedObject(tan.GetComponent<Interactable>());
            tso.FindProperty("prompt").stringValue = "Talk to Mr. Tan";
            tso.ApplyModifiedPropertiesWithoutUndo();
            var launcher = tan.AddComponent<MinigameLauncher>();
            launcher.questName = "LLM Game";
            UnityEventTools.AddPersistentListener(DialogueCompletedEvent(tan.GetComponent<DialogueTrigger>()), launcher.Launch);
        }

        // ---------- quest stations ----------
        var ftNpc = Station(gen, Find("showcase") ?? lobby, "Station - File Transfer", "File Transfer", new Color32(170, 120, 255, 255), "Download/Upload Game",
            new[]
            {
                ("Archie", "Welcome to the Showcase Room! Or it would be... if any of our showcase files had actually arrived."),
                ("Archie", "When the cloud crashed, every upload got stuck halfway. Project videos, posters, and someone's 300 cat photos."),
                ("Archie", "Cloud storage is like a giant locker you can open from anywhere. Upload a file once, download it on any device."),
                ("Archie", "Help me get the files uploaded and downloaded to the right places before visitors notice all the empty screens!"),
            });
        Story(ftNpc, "Download/Upload Game", null, new[]
        {
            ("Archie", "The video's playing! Visitors are crowding the screens already."),
            ("Archie", "Uploaded once, now it streams on every screen in the building. That's the cloud for you."),
        });
        var wireNpc = Station(gen, Find("south_west") ?? Find("south") ?? lobby, "Station - Wire Game", "Wire Game", new Color32(255, 96, 96, 255), "Wire Game",
            new[]
            {
                ("Ada", "Uh oh... the Traffic Storm scrambled our course-matching algorithm!"),
                ("Ada", "It's meant to recommend the right NYP modules and careers for each student - now it suggests Bubble Tea Mixology to cyber students."),
                ("Ada", "Be the algorithm: RECOMMEND the cards that fit the student and REJECT the rest. Ready to cook?"),
            });
        Story(wireNpc, "Wire Game", null, new[]
        {
            ("Ada", "Every student is getting the right recommendations again. Algorithm fixed!"),
        });
        var harnessNpc = Station(gen, Find("meeting") ?? Find("staff") ?? lobby, "Station - Harness Game", "Harness Game", new Color32(64, 160, 255, 255), "Harness Game",
            new[]
            {
                ("Pixel", "The booth website crashed too. Right now our homepage just says 'Error 503'. Not the vibe."),
                ("Pixel", "Good news: an AI website builder in the cloud can rebuild the whole page in seconds."),
                ("Pixel", "Bad news: AI only does exactly what you tell it. I once asked it to 'make it pop' and it made a website about popcorn."),
                ("Pixel", "The instructions you give an AI are called a harness. Set it up properly and we're back online!"),
            });

        Story(harnessNpc, "Harness Game", new[]
        {
            ("Pixel", "Our booth website is broken too, but it runs on everything else."),
            ("Pixel", "Fix the booth screens, the showcase video and BYTE first. Then come back and we'll rebuild the site together!"),
        }, new[]
        {
            ("Pixel", "The booth website is live again, and the page you built is on it. Not a popcorn website in sight!"),
        });

        // ---------- story screens: show what the Traffic Storm broke, and light up as quests are fixed ----------
        var lc = LobbyCentre(lobby);
        foreach (var off in new[] { new Vector3(-5f, 3f), new Vector3(5f, 3f), new Vector3(0f, -5f) })
            StoryScreenAt(gen, lobby, "Story Screen - Lobby", StoryScreen.Kind.Booth, lc + off);
        var showRoom = Find("showcase");
        if (showRoom != null) StoryScreenAt(gen, showRoom, "Story Screen - Showcase video", StoryScreen.Kind.Showcase, ftNpc.transform.position + new Vector3(2.5f, 1f));
        var wireRoom = Find("south_west") ?? Find("south");
        if (wireRoom != null) StoryScreenAt(gen, wireRoom, "Story Screen - Booth", StoryScreen.Kind.Booth, wireNpc.transform.position + new Vector3(2.5f, 1f));
        var webRoom = Find("meeting") ?? Find("staff");
        if (webRoom != null) StoryScreenAt(gen, webRoom, "Story Screen - Booth website", StoryScreen.Kind.Website, harnessNpc.transform.position + new Vector3(2.5f, 1f));

        // ---------- open-house extras: company billboards, Winner Room, controls help ----------
        Billboards(scene, gen, lobby);
        WinnerRoomContent(gen, lobby, winner, guide.transform.position, spawn);
        var help = new GameObject("Controls Help");
        help.transform.SetParent(gen.transform, false);
        help.AddComponent<ControlsTutorial>().showOnFirstStart = false;     // the guided tutorial covers the first start
        var tut = help.AddComponent<GuidedTutorial>();
        tut.nimbus = guide.transform;

        // ---------- path guide (quest panel -> walking path) ----------
        BakePathGuide(scene, gen);

        // ---------- roaming visitors (after the bake: they don't block the path) ----------
        RoamingVisitors(gen);

        // ---------- only the room you're in is drawn (main camera); the minimap still shows all ----------
        if (gen.GetComponent<RoomView>() == null) gen.AddComponent<RoomView>();

        // ---------- camera + minimap ----------
        SetupCamera(scene, player);
        SetupMinimap(copied, lobby, gen);
        EnsureEventSystem();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = gen;
        Debug.Log("[Gameplay] Built into " + scenePath + ": " + rooms.Count + " rooms (" + string.Join(", ", rooms.Select(r => r.name)) + "). Press Play to test.");
    }

    // ================================================================ rooms
    // Fixes in the team's room tilemaps (not the generated Trophy Hall):
    //  1. stray floor tiles painted far away from their room (they float in the big map and stretch the room's size)
    //  2. furniture / pillar layers without a collider, so the player walked through tables and pillars
    static void TidyMap(Scene scene)
    {
        var dirs = new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
        foreach (var root in scene.GetRootGameObjects().Where(g => g.activeSelf && g.GetComponent<Grid>() != null && g.GetComponent<TrophyHallLayout>() == null))
            foreach (var tm in root.GetComponentsInChildren<Tilemap>(true))
            {
                string n = tm.gameObject.name.ToLower();
                bool floor = (n.Contains("floor") || n.Contains("carpet")) && !n.Contains("wall");   // e.g. "seatingfloor2wall" is a wall
                if (floor)
                {
                    // groups of touching tiles; tiny groups far from the main floor are mistakes
                    tm.CompressBounds();
                    var left = new HashSet<Vector3Int>();
                    foreach (var c in tm.cellBounds.allPositionsWithin) if (tm.HasTile(c)) left.Add(c);
                    var groups = new List<List<Vector3Int>>();
                    while (left.Count > 0)
                    {
                        var start = left.First(); left.Remove(start);
                        var g = new List<Vector3Int> { start }; var q = new Queue<Vector3Int>(); q.Enqueue(start);
                        while (q.Count > 0) { var c = q.Dequeue(); foreach (var d in dirs) if (left.Remove(c + d)) { g.Add(c + d); q.Enqueue(c + d); } }
                        groups.Add(g);
                    }
                    if (groups.Count < 2) continue;
                    var main = groups.OrderByDescending(g => g.Count).First();
                    var mainBox = new BoundsInt(main.Min(c => c.x) - 4, main.Min(c => c.y) - 4, 0, main.Max(c => c.x) - main.Min(c => c.x) + 9, main.Max(c => c.y) - main.Min(c => c.y) + 9, 1);
                    int removed = 0;
                    foreach (var g in groups)
                        if (g != main && g.Count <= 12 && g.All(c => !mainBox.Contains(new Vector3Int(c.x, c.y, 0))))
                            foreach (var c in g) { tm.SetTile(c, null); removed++; }
                    if (removed > 0) { tm.CompressBounds(); EditorUtility.SetDirty(tm); Debug.Log("[Gameplay] Removed " + removed + " stray floor tiles from " + root.name + "/" + tm.gameObject.name); }
                }
                else if (((n == "random" && tm.transform.parent != null && tm.transform.parent.name == "lobby")
                          || (n == "misc" && tm.transform.parent != null && tm.transform.parent.name == "decor"))
                         && tm.GetComponent<TilemapCollider2D>() != null)
                {
                    Object.DestroyImmediate(tm.GetComponent<TilemapCollider2D>());     // added by an earlier build; these are floor decor
                    EditorUtility.SetDirty(tm.gameObject);
                }
                else if (Furniture(n) && tm.GetComponent<TilemapCollider2D>() == null && tm.GetUsedTilesCount() > 0)
                {
                    tm.gameObject.AddComponent<TilemapCollider2D>();
                    EditorUtility.SetDirty(tm.gameObject);
                    Debug.Log("[Gameplay] Added a collider to " + root.name + "/" + tm.gameObject.name + " (players walked through it)");
                }
            }
    }

    // layer names that are clearly solid furniture (not floor decals / mats / wall decor)
    // Character contact shadows draw at sorting order 1 (CharacterContactShadow). Some floor / carpet tilemaps
    // were also at order 1, so the shadow vanished on them. Every floor-type tilemap goes 2 lower (0 -> -2,
    // 1 -> -1): carpets still sit on top of floors, and every floor is now under the shadows. Runs once
    // (already-lowered floors are negative and skipped).
    static void FloorsUnderShadows(Scene scene)
    {
        int moved = 0;
        foreach (var root in scene.GetRootGameObjects().Where(g => g.GetComponent<Grid>() != null))
            foreach (var tr in root.GetComponentsInChildren<TilemapRenderer>(true))
            {
                string n = tr.gameObject.name.ToLower();
                bool floor = (n.Contains("floor") || n.Contains("carpet") || n == "rug") && !n.Contains("wall");
                if (!floor || tr.sortingOrder < 0 || tr.sortingOrder > 1) continue;
                tr.sortingOrder -= 2;
                EditorUtility.SetDirty(tr);
                moved++;
            }
        if (moved > 0) Debug.Log("[Gameplay] Moved " + moved + " floor tilemaps under the character shadows");
    }

    static bool Furniture(string n) =>
        !n.Contains("walldecor") && new[] { "table", "chair", "sofa", "seat", "set", "pillar", "furniture", "desk", "bench", "shelf", "cabinet", "server" }.Any(n.Contains);

    static void ReadRooms(Scene scene)
    {
        rooms.Clear(); blockers.Clear();
        var roots = scene.GetRootGameObjects().Where(g => g.activeSelf && g.GetComponent<Grid>() != null).ToList();
        foreach (var root in roots)
            foreach (var tm in root.GetComponentsInChildren<Tilemap>(true))
            {
                var col = tm.GetComponent<TilemapCollider2D>();
                if (col != null && col.enabled) blockers.Add(tm);
            }

        foreach (var root in roots)
        {
            var room = new Room { id = root.name.ToLower(), name = Pretty(root.name), root = root };
            var all = root.GetComponentsInChildren<Tilemap>(true).Where(t => !blockers.Contains(t)).ToList();
            room.floors = all.Where(t => { var n = t.gameObject.name.ToLower(); return n.Contains("floor") || n.Contains("carpet"); }).ToList();
            if (room.floors.Count == 0) room.floors = all;
            if (room.floors.Count == 0) continue;

            bool first = true;
            var seen = new HashSet<Vector2Int>();
            foreach (var tm in room.floors)
            {
                tm.CompressBounds();
                var cs = tm.layoutGrid != null ? tm.layoutGrid.cellSize : Vector3.one;
                var ls = tm.transform.lossyScale;
                room.step = new Vector3(Mathf.Abs(cs.x * ls.x), Mathf.Abs(cs.y * ls.y), 1);
                foreach (var c in tm.cellBounds.allPositionsWithin)
                {
                    if (!tm.HasTile(c)) continue;
                    var w = tm.GetCellCenterWorld(c); w.z = 0;
                    if (first) { room.bounds = new Bounds(w, room.step); first = false; }
                    else room.bounds.Encapsulate(new Bounds(w, room.step));
                    var key = new Vector2Int(Mathf.RoundToInt(w.x * 4), Mathf.RoundToInt(w.y * 4));
                    if (!seen.Add(key)) continue;
                    if (!Blocked(w)) room.cells.Add(w);
                }
            }
            if (room.cells.Count == 0) continue;
            var sum = Vector3.zero; foreach (var c in room.cells) sum += c;
            room.centroid = sum / room.cells.Count;

            var z = root.GetComponent<MapZone>(); if (z == null) z = root.AddComponent<MapZone>();
            z.zoneName = room.name; z.bounds = room.bounds; z.floors = new List<Tilemap>(room.floors);
            EditorUtility.SetDirty(z);
            rooms.Add(room);
        }
    }

    // middle of the lobby walkway (between the north and south corridors)
    static Vector3 LobbyCentre(Room lobby)
    {
        var want = new Vector3(-118.5f, -7.5f, 0);
        return lobby.bounds.Contains(want) ? want : lobby.centroid;
    }

    static string Pretty(string n)
    {
        n = n.Replace(" (generated)", "").Replace("SIT_LVL3_", "").Replace("SIT Lvl 3 ", "").Replace("_", " ");
        n = System.Text.RegularExpressions.Regex.Replace(n, "([a-z])([A-Z])", "$1 $2");
        return n.Trim();
    }

    static Room Find(string key)
    {
        key = key.ToLower();
        return rooms.FirstOrDefault(r => r.id.Contains(key));
    }

    static string NameOf(string key, string fallback) { var r = Find(key); return r != null ? r.name : fallback; }

    static bool Blocked(Vector3 w)
    {
        foreach (var b in blockers) if (b != null && b.HasTile(b.WorldToCell(w))) return true;
        return false;
    }

    static bool Walkable(Vector3 w)
    {
        if (Blocked(w)) return false;
        foreach (var r in rooms) foreach (var f in r.floors) if (f.HasTile(f.WorldToCell(w))) return true;
        return false;
    }

    // walkable spot (with walkable neighbours) nearest to 'near', away from things already placed
    static Vector3 FreeSpot(Room room, Vector3 near, float minGap)
    {
        Vector3 best = room.centroid; float bestD = float.MaxValue; bool found = false;
        var s = room.step;
        foreach (var w in room.cells.OrderBy(c => (c - near).sqrMagnitude).Take(4000))
        {
            float d = Vector2.Distance(w, near);
            if (d >= bestD) break;
            if (room.taken.Exists(t => Vector2.Distance(t, w) < minGap)) continue;
            bool ok = true;
            for (int dx = -1; dx <= 1 && ok; dx++)
                for (int dy = -1; dy <= 1 && ok; dy++)
                    if ((dx != 0 || dy != 0) && !Walkable(w + new Vector3(dx * s.x, dy * s.y, 0))) ok = false;
            if (!ok) continue;
            best = w; bestD = d; found = true;
        }
        if (!found) Debug.LogWarning("[Gameplay] No open floor found in " + room.name + " - using its centre.");
        best.z = 0;
        return best;
    }

    // ================================================================ open-house extras
    const string WINNER_ROOT = "SIT_LVL3_WinnerRoom";
    static bool IsWinner(Room r) => r.id.Contains("winnerroom");

    // Winner Room: if the map has a room called SIT_LVL3_WinnerRoom (a Grid you made yourself) it's used as is.
    // Otherwise a copy of the Meeting Room is put below the map (only reachable by teleport).
    static void MakeWinnerRoom(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        foreach (var g in roots.Where(g => g.name == WINNER_ROOT + " (generated)")) Object.DestroyImmediate(g);
        if (roots.Any(g => g != null && g.name == WINNER_ROOT && g.GetComponent<Grid>() != null)) return;
        var src = roots.FirstOrDefault(g => g != null && g.GetComponent<Grid>() != null && g.name.ToLower().Contains("meeting"));
        if (src == null) { Debug.LogWarning("[Gameplay] No Meeting Room to copy for the Winner Room."); return; }
        var copy = Object.Instantiate(src);
        copy.name = WINNER_ROOT + " (generated)";
        copy.transform.position = src.transform.position + new Vector3(0, -100, 0);
        foreach (var c in copy.GetComponents<MapZone>()) Object.DestroyImmediate(c);
        foreach (var c in copy.GetComponents<RoomData>()) Object.DestroyImmediate(c);
    }

    static void WinnerRoomContent(GameObject gen, Room lobby, Room winner, Vector3 guidePos, Vector3 lobbySpawn)
    {
        if (winner == null) return;
        var hallLayout = winner.root.GetComponent<TrophyHallLayout>();
        if (hallLayout != null) { TrophyHall(gen, lobby, winner, hallLayout, guidePos); return; }
        var b = winner.bounds;

        // host + landing spot (QuestNavigator sends you here after the last quest)
        var host = MakeNpc(gen, "NPC - Winner Host", "Nimbus", new Color32(255, 204, 64, 255),
            FreeSpot(winner, new Vector3(b.center.x, b.max.y - 3f), 2.5f),
            new[]
            {
                ("Nimbus", "YOU DID IT! The Traffic Storm is gone and the whole NYP Cloud is back online!"),
                ("Nimbus", "Files upload again, the AI makes sense again, and the booth website is back. That was all cloud computing."),
                ("Nimbus", "Every booth in this room is a course at NYP's School of Information Technology. Have a chat with them!"),
                ("Nimbus", "And sign up before you leave, so we can send you your e-certificate. See you at NYP!"),
            });
        winner.taken.Add(host.transform.position);
        var area = host.AddComponent<MapArea>();
        area.areaName = WinnerRoom.AreaName;
        area.questName = WinnerRoom.AreaName;
        var land = new GameObject("Winner Room Landing (move me)");
        land.transform.SetParent(host.transform, true);
        land.transform.position = FreeSpot(winner, host.transform.position + new Vector3(0, -2f, 0), 1.0f);
        area.spawnPoint = land.transform;
        var welcome = host.AddComponent<WinnerRoomWelcome>();
        welcome.area = new Bounds(new Vector3(b.center.x, b.center.y, 0), new Vector3(b.size.x, b.size.y, 100));

        // one booth per SIT course, down both sides of the room
        var spots = new[]
        {
            new Vector3(b.min.x + 2.5f, b.max.y - 5f), new Vector3(b.min.x + 2.5f, b.center.y), new Vector3(b.min.x + 2.5f, b.min.y + 3f),
            new Vector3(b.max.x - 2.5f, b.max.y - 5f), new Vector3(b.max.x - 2.5f, b.center.y), new Vector3(b.max.x - 2.5f, b.min.y + 3f),
        };
        for (int i = 0; i < OHContent.Courses.Length && i < spots.Length; i++)
        {
            var c = OHContent.Courses[i];
            var npc = MakeNpc(gen, "Booth - " + c.name, c.name, c.color, FreeSpot(winner, spots[i], 2.5f),
                new[]
                {
                    ("Diploma in " + c.name + " (" + c.code + ")", c.blurb),
                    ("Diploma in " + c.name + " (" + c.code + ")", "Want to know more? Ask the NYP student helpers at the booth, or visit nyp.edu.sg!"),
                });
            winner.taken.Add(npc.transform.position);
            var so = new SerializedObject(npc.GetComponent<Interactable>());
            so.FindProperty("prompt").stringValue = "About " + c.name;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // exit pad back to the lobby
        var exitPos = FreeSpot(winner, new Vector3(b.center.x, b.min.y + 2f), 2f);
        var exit = Pad(gen, "Pad - Back to Lobby", "Back to Lobby", exitPos, new Color32(90, 200, 255, 255));
        var arrive = new GameObject("Arrival");
        arrive.transform.SetParent(exit.transform, true);
        arrive.transform.position = FreeSpot(lobby, guidePos + new Vector3(0, -2f, 0), 1f);
        var zt = exit.AddComponent<ZoneTeleporter>();
        zt.targetZoneName = lobby.name; zt.arrivalPoint = arrive.transform;
        Hook(exit, "Back to the Lobby", zt.Go);

        // (no lobby portal any more: the Hall of Fame is reached through the end-of-game choice, EndGameFlow)
    }

    // portal in the lobby, next to Nimbus (locked until every quest is done)
    static void LobbyPortal(GameObject gen, Room lobby, Vector3 guidePos, Transform land)
    {
        var portalPos = FreeSpot(lobby, guidePos + new Vector3(3f, 0), 2f);
        lobby.taken.Add(portalPos);
        var portal = Pad(gen, "Pad - Winner Room", "Winner Room", portalPos, new Color32(255, 204, 64, 255));
        var wp = portal.AddComponent<WinnerPortal>();
        wp.arrivalPoint = land;
        Hook(portal, "Enter the Winner Room", wp.Go);
    }

    // Winner Room built by Tools > Open House > Build Trophy Hall: trophy hall + a room per course
    static readonly (string quest, string title, string text)[] Trophies =
    {
        ("Wire Game", "Algorithm Chef Trophy", "You fixed the course-matching algorithm.\n\nA recommendation algorithm compares a person's profile with the tags on every item and suggests the best matches - on cloud servers, for millions of people at once."),
        ("Download/Upload Game", "File Transfer Trophy", "You sent a file all the way to the cloud.\n\nUpload Screen > Network > Server > Cloud. Once it's in the cloud, any device you sign in on can download it."),
        ("LLM Game", "AI Trophy", "You talked your way past Mr. Tan and got BYTE rebooted.\n\nAI chatbots run on powerful servers in the cloud - your phone only sends the question and shows the answer."),
        ("Harness Game", "Harness Trophy", "You rebuilt the booth website with AI.\n\nA harness is the set of instructions that makes an AI do exactly what you want. Good instructions, good results."),
    };

    static void TrophyHall(GameObject gen, Room lobby, Room winner, TrophyHallLayout L, Vector3 guidePos)
    {
        var gold = new Color32(255, 204, 64, 255);

        // host in the hall + landing spot (QuestNavigator sends you here after the last quest)
        var host = MakeNpc(gen, "NPC - Winner Host", "Nimbus", gold, L.World(L.host),
            new[]
            {
                ("Nimbus", "You did it! Every cloud service is back online and the Open House is saved!"),
                ("Nimbus", "Welcome to the Hall of Fame. Those four trophies are yours - walk up to one and press E to see what you learned."),
                ("Nimbus", "Each doorway leads to a course at NYP's School of Information Technology. Go explore!"),
                ("Nimbus", "Before you leave, sign up so we can send your Junior Cloud Engineer e-certificate. See you at NYP!"),
            });
        winner.taken.Add(host.transform.position);
        var area = host.AddComponent<MapArea>();
        area.areaName = WinnerRoom.AreaName;
        area.questName = WinnerRoom.AreaName;
        var land = new GameObject("Winner Room Landing (move me)");
        land.transform.SetParent(host.transform, true);
        land.transform.position = L.World(L.arrival);
        area.spawnPoint = land.transform;
        var b = winner.bounds;
        host.AddComponent<WinnerRoomWelcome>().area = new Bounds(new Vector3(b.center.x, b.center.y, 0), new Vector3(b.size.x, b.size.y, 100));

        // hall banner
        var banner = Label(gen.transform, "Hall of Fame Banner", "HALL OF FAME  -  NYP CLOUD RESTORED", gold);
        banner.transform.position = L.World(new Vector2(L.hall.x + L.hall.width / 2f, L.hall.yMax + 1.2f));

        // the 4 quest trophies (press E: what you learned)
        for (int i = 0; i < Trophies.Length && i < L.trophies.Length; i++)
        {
            var (quest, title, text) = Trophies[i];
            var pos = L.World(L.trophies[i]);
            var go = new GameObject("Trophy - " + quest);
            go.transform.SetParent(gen.transform, false);
            go.transform.position = pos;
            var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 1.6f;
            var art = PixelArt(Npc("trophy"));
            var sr = MakeSprite(go.transform, "Trophy", art != null ? art : box, art != null ? Color.white : (Color)gold, baseOrder);
            sr.transform.localPosition = new Vector3(0, -0.5f, 0);
            var feet = sr.gameObject.AddComponent<BoxCollider2D>(); feet.size = new Vector2(0.8f, 0.5f); feet.offset = new Vector2(0, 0.25f);
            sr.gameObject.AddComponent<NpcDepth>().baseOrder = baseOrder;
            var lbl = Label(go.transform, "Name", title.Replace(" Trophy", ""), gold);
            lbl.transform.localPosition = new Vector3(0, 1.5f, 0);
            var ip = go.AddComponent<InfoPoint>();
            ip.topic = InfoPoint.Topic.Custom; ip.customTitle = title; ip.customText = text; ip.customColor = gold;
            ip.image = art;
            Hook(go, "Look at the " + title, ip.Open);
            winner.taken.Add(pos);
        }

        // hall decor (all from Assets/Map): a carpet runway under the trophies, palms, a Hall of Fame board
        for (int i = 0; i < L.trophies.Length; i++)
            Prop(gen.transform, "Rug " + (i + 1), "rug", L.World(new Vector2(L.trophies[i].x, L.trophies[i].y - 1.5f)), PropLayer.Floor);
        Prop(gen.transform, "Palm L", "palm", L.World(new Vector2(L.hall.x + 1f, L.hall.yMax - 2f)), PropLayer.Wall, true);
        Prop(gen.transform, "Palm R", "palm", L.World(new Vector2(L.hall.xMax - 1f, L.hall.yMax - 2f)), PropLayer.Wall, true);
        // company posters on stands along the front of the hall (same companies + cards as the lobby billboards);
        // gaps left for the doorway below (x 11-15) and the pad back to the lobby (x 18)
        var posterX = new[] { 2.6f, 6.9f, 20.9f, 24.0f };
        for (int i = 0; i < OHContent.Companies.Length && i < posterX.Length; i++)
        {
            var stand = L.World(new Vector2(L.hall.x + posterX[i], L.hall.y + 0.9f));
            CompanyBoard(gen, OHContent.Companies[i], stand, "Hall Poster - ", 2.0f, 0.82f, true);
            winner.taken.Add(stand);
        }
        var fame = Prop(gen.transform, "Hall of Fame Board", "board", L.World(new Vector2(L.hall.x + 7f, L.hall.yMax - 2f)), PropLayer.Wall, true);
        InfoOn(fame, 2f, "Hall of Fame", "Read the Hall of Fame board",
            "Every visitor who brings the NYP Cloud back online earns a place here as a <b>Junior Cloud Engineer</b>.\n\n" +
            "What you did today is what real cloud engineers do every day:\n" +
            "• fixed a recommendation algorithm (Algorithm Chef)\n• moved files safely to the cloud (File Transfer)\n" +
            "• got an AI running on cloud servers (LLM Game)\n• used AI to rebuild a website (Harness Game)\n\n" +
            "Walk through the doorways to see which School of IT diploma lets you do this for real.", gold, winner);
        var globe = Prop(gen.transform, "World Map", "worldmap", L.World(new Vector2(L.hall.xMax - 7f, L.hall.yMax - 2f)), PropLayer.Wall, true);
        InfoOn(globe, 2f, "The cloud is everywhere", "Look at the world map",
            "Cloud providers like AWS, Microsoft Azure, Google Cloud and Alibaba Cloud run data centres all over the world - including here in Singapore.\n\n" +
            "Your files and apps are copied to more than one place, so one data centre going down doesn't lose anything.", gold, winner);

        // one room per SIT course: sign at the doorway, its own student, and course props (press E on the
        // one with the info icon for the full course card)
        for (int i = 0; i < OHContent.Courses.Length && i < L.courseRooms.Length; i++)
        {
            var c = OHContent.Courses[i];
            var r = L.courseRooms[i];
            if (L.doorSigns != null && i < L.doorSigns.Length)
            {
                var sign = Label(gen.transform, "Sign - " + c.code, c.name + " (" + c.code + ")", c.color);
                sign.transform.position = L.World(L.doorSigns[i]);
            }

            // props: the main one (with the info icon) in the middle of the back wall, extras in the corners
            // (corners, not 1.5 in: a 4-wide main prop and 2-wide side props used to overlap)
            var set = CourseProps(c.code);
            float cx = r.x + r.width / 2f;
            // a room BELOW the hall has its doorway at the top, so its props stand along the bottom wall instead
            bool below = r.yMax <= L.hall.y;
            var wallLayer = below ? PropLayer.Front : PropLayer.Wall;
            float PropY(string key) => below ? r.y : r.yMax - PropH(key);
            var main = Prop(gen.transform, "Course - " + c.code, set.main, L.World(new Vector2(cx, PropY(set.main))), wallLayer, true);
            winner.taken.Add(main.transform.position);
            if (set.left != null) winner.taken.Add(Prop(gen.transform, c.code + " prop L", set.left, L.World(new Vector2(r.x + 1f, PropY(set.left))), wallLayer, true).transform.position);
            if (set.right != null) winner.taken.Add(Prop(gen.transform, c.code + " prop R", set.right, L.World(new Vector2(r.xMax - 1f, PropY(set.right))), wallLayer, true).transform.position);
            // a plant in the corner away from the doorway
            bool doorOnLeft = r.x > L.hall.xMax;
            float plantX = r.y >= L.hall.yMax ? r.xMax - 1f : below ? r.xMax - 1f : doorOnLeft ? r.xMax - 1f : r.x + 1f;
            float plantY = below ? r.yMax - 3f : r.y;
            Prop(gen.transform, c.code + " plant", "plant", L.World(new Vector2(plantX, plantY)), PropLayer.Front, true);

            var mainIp = main.AddComponent<InfoPoint>();
            mainIp.topic = (InfoPoint.Topic)i;
            var trig = main.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 2.2f; trig.offset = new Vector2(0, 0.5f);
            var iconArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/OpenHouse/Art/info_icon.png");
            var icon = MakeSprite(main.transform, "Icon", iconArt != null ? iconArt : circle, iconArt != null ? Color.white : c.color, baseOrder + 2);
            icon.transform.localPosition = new Vector3(0, PropH(set.main) + 0.6f, 0);
            mainIp.icon = icon.transform;
            // caption just in front of it: what this is + what to do
            var cap = Label(main.transform, "Caption", set.label + "  -  press E", c.color);
            cap.transform.localPosition = new Vector3(0, -0.45f, 0);
            Hook(main, "About " + c.name, mainIp.Open);

            // the room's student (each course has its own look)
            // off to one side and well in front of the props (not standing on the desks / servers), away from the doorway
            bool topOrBelow = r.y >= L.hall.yMax || below;     // doorway in the middle of the bottom / top wall
            float npcX = topOrBelow ? r.x + 1.5f : doorOnLeft ? cx + 1f : cx - 1f;   // the plant is in the other corner
            var npcPos = FreeSpot(winner, L.World(new Vector2(npcX, below ? r.y + 3.6f : r.y + 1.8f)), 1.5f);
            string who = c.name + " student";
            string diploma = c.name.Contains("Programme") ? "the " + c.name : "the Diploma in " + c.name;
            var npc = MakeNpc(gen, "Booth - " + c.name, who, c.color, npcPos,
                new[]
                {
                    (who, "Hi! I'm a student in " + diploma + " (" + c.code + "). " + c.blurb),
                    (who, CourseLine(c.code)),
                    (who, "See the " + set.label + " with the info icon? Press E there to read all about the course, the certs and where it can take you."),
                });
            winner.taken.Add(npc.transform.position);
            var so = new SerializedObject(npc.GetComponent<Interactable>());
            so.FindProperty("prompt").stringValue = "Talk to the " + who;
            so.ApplyModifiedPropertiesWithoutUndo();
            UseSheetCharacter(npc, StudentSheet(c.code));   // course colours on the shirt
        }

        // pad back to the lobby, next to where you arrive
        var exit = Pad(gen, "Pad - Back to Lobby", "Back to Lobby", L.World(L.exitPad) + new Vector3(4f, 0), new Color32(90, 200, 255, 255));
        var arrive = new GameObject("Arrival");
        arrive.transform.SetParent(exit.transform, true);
        arrive.transform.position = FreeSpot(lobby, guidePos + new Vector3(0, -2f, 0), 1f);
        var zt = exit.AddComponent<ZoneTeleporter>();
        zt.targetZoneName = lobby.name; zt.arrivalPoint = arrive.transform;
        Hook(exit, "Back to the Lobby", zt.Go);

        // (no lobby portal any more: the Hall of Fame is reached through the end-of-game choice, EndGameFlow)
    }

    static string Npc(string key) => NPC_ART + key + ".png";

    // ---------------- Hall of Fame props: pieces of the Map's Interiors_free_16x16 sheet ----------------
    const string INTERIORS = "Assets/Map/Tilesets/Modern tiles_Free/Interiors_free/16x16/Interiors_free_16x16.png";
    const string SIT_TILES = "Assets/Map/Tilesets/Tiles Recent 1.png";      // the team's own SIT-style props (lab desks, servers, AI lab sign)
    // name -> sheet + (column, row, width, height) in 16 px cells, counted from the sheet's top-left
    static readonly Dictionary<string, (string sheet, RectInt cells)> PropCells = new Dictionary<string, (string, RectInt)>
    {
        { "pc", (INTERIORS, new RectInt(3, 3, 2, 2)) },          { "pc_white", (INTERIORS, new RectInt(3, 8, 2, 2)) },
        { "globe", (INTERIORS, new RectInt(13, 36, 1, 2)) },     { "board", (INTERIORS, new RectInt(13, 38, 2, 2)) },
        { "worldmap", (INTERIORS, new RectInt(10, 66, 2, 2)) },  { "bookshelf", (INTERIORS, new RectInt(10, 68, 2, 3)) },
        { "plant", (INTERIORS, new RectInt(10, 44, 2, 3)) },     { "palm", (INTERIORS, new RectInt(13, 44, 2, 2)) },
        { "rug", (INTERIORS, new RectInt(7, 15, 4, 3)) },
        { "ai_sign", (SIT_TILES, new RectInt(21, 29, 4, 3)) },   { "robot_poster", (SIT_TILES, new RectInt(29, 29, 4, 3)) },
        { "servers", (SIT_TILES, new RectInt(24, 13, 2, 2)) },   { "net_rack", (SIT_TILES, new RectInt(29, 26, 4, 3)) },
        { "lab_desks", (SIT_TILES, new RectInt(17, 21, 4, 2)) }, { "atm", (SIT_TILES, new RectInt(27, 27, 1, 2)) },
        { "trading", (SIT_TILES, new RectInt(39, 9, 4, 3)) },     { "tv_stand", (SIT_TILES, new RectInt(23, 15, 2, 2)) },
    };
    static Dictionary<string, Dictionary<Vector2Int, Sprite>> sheetCells;
    enum PropLayer { Floor, Wall, Front }      // under everything / behind the player (back wall) / in front (front wall)

    static float PropH(string key) => PropCells[key].cells.height;

    // main = the big prop with the info icon + caption; left/right = smaller props either side.
    // caption says what it is, so visitors know what they're looking at
    static (string main, string left, string right, string label) CourseProps(string code)
    {
        switch (code)
        {
            case "C43": return ("ai_sign", "servers", "pc", "AI Lab");                                   // AI lab sign, AI (GPU) servers, a workstation
            case "C35": return ("trading", "atm", "atm", "Fintech trading desk");                     // trading desk + ATMs
            case "C85": return ("lab_desks", "servers", "pc", "Computer lab");                        // the lab, cloud servers, a PC
            case "C54": return ("net_rack", "servers", "servers", "Security operations centre");     // network rack you defend + servers
            case "C24": return ("board", "globe", "atm", "Business + IT + Engineering");             // try three schools
            case "C75": return ("servers", "pc", "servers", "Cloud data centre");                     // cloud servers + admin PC
            case "C31": return ("tv_stand", "servers", "pc_white", "AI & data engineering lab");      // data dashboard screen, servers, workstation
            default:    return ("bookshelf", "globe", "worldmap", "Explore every area");              // common ICT: try everything first
        }
    }

    static string CourseLine(string code)
    {
        switch (code)
        {
            case "C43": return "Remember BYTE, the AI guide? Building and training AI like that is what we learn here.";
            case "C35": return "The apps behind banks and e-wallets run on the cloud too - we build those.";
            case "C85": return "Websites, apps, networks, cloud - Computing is the all-rounder. Today's quests were a taste of it!";
            case "C54": return "When a Traffic Storm hits for real, it's often an attack. We learn to stop it and find out who did it.";
            case "C24": return "Business, IT or engineering? Here you try all three for a semester, then choose.";
            case "C75": return "Remember the servers you fixed today? Cloud engineers build and run those for real.";
            case "C31": return "BYTE was AI in an app. We put AI into real machines - factories, sensors, robots.";
            default:    return "Can't choose yet? Common ICT lets you try every area first, then pick.";
        }
    }

    // the 4-frame student sheet for a course; courses without their own sheet borrow a similar one
    static string StudentSheet(string code)
    {
        string own = "student-" + code.ToLower() + "-idle.png";
        if (System.IO.File.Exists("Assets/OpenHouse/Art/Characters/" + own)) return own;
        switch (code)
        {
            case "C24": return "student-c36-idle.png";
            case "C75": return "student-c85-idle.png";
            case "C31": return "student-c43-idle.png";
            default:    return "student-cap-idle.png";
        }
    }

    // builds a prop out of its 16 px sheet cells; the GameObject sits at the prop's bottom-centre
    static GameObject Prop(Transform parent, string name, string key, Vector3 feet, PropLayer layer, bool solid = false)
    {
        if (sheetCells == null) sheetCells = new Dictionary<string, Dictionary<Vector2Int, Sprite>>();
        var (sheet, cells) = PropCells[key];
        if (!sheetCells.TryGetValue(sheet, out var interiorCells))
        {
            interiorCells = new Dictionary<Vector2Int, Sprite>();
            foreach (var s in AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>())
            {
                if (s.rect.width != 16 || s.rect.height != 16) continue;
                int h = s.texture.height;
                interiorCells[new Vector2Int((int)s.rect.x / 16, (h - (int)s.rect.y) / 16 - 1)] = s;
            }
            sheetCells[sheet] = interiorCells;
        }
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = feet;
        int order = layer == PropLayer.Floor ? 0 : layer == PropLayer.Wall ? baseOrder - 2 : baseOrder + 3;
        for (int cx = 0; cx < cells.width; cx++)
            for (int cy = 0; cy < cells.height; cy++)
            {
                if (!interiorCells.TryGetValue(new Vector2Int(cells.x + cx, cells.y + cy), out var sp)) continue;
                var sr = MakeSprite(go.transform, "cell", sp, Color.white, order);
                // sheet rows go down, world y goes up; cell sprites have a centre pivot
                sr.transform.localPosition = new Vector3(cx - cells.width / 2f + 0.5f, (cells.height - 1 - cy) + 0.5f, 0);
            }
        if (solid)
        {
            // back-wall props are solid all the way up (you can't get behind them); others only at the base
            float hgt = layer == PropLayer.Wall ? cells.height : 1f;
            var bc = go.AddComponent<BoxCollider2D>();
            bc.size = new Vector2(cells.width - 0.2f, hgt - 0.2f);
            bc.offset = new Vector2(0, hgt / 2f);
        }
        return go;
    }

    static void InfoOn(GameObject prop, float h, string title, string prompt, string text, Color color, Room room)
    {
        var trig = prop.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 2f; trig.offset = new Vector2(0, 0.5f);
        var ip = prop.AddComponent<InfoPoint>();
        ip.topic = InfoPoint.Topic.Custom; ip.customTitle = title; ip.customText = text; ip.customColor = color;
        var iconArt = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/OpenHouse/Art/info_icon.png");
        var icon = MakeSprite(prop.transform, "Icon", iconArt != null ? iconArt : circle, Color.white, baseOrder + 2);
        icon.transform.localPosition = new Vector3(0, h + 0.6f, 0);
        ip.icon = icon.transform;
        Hook(prop, prompt, ip.Open);
        room.taken.Add(prop.transform.position);
    }

    // each course room's student uses one of the Map's own characters (Assets/Map/.../Characters_free)
    const string CHARS = "Assets/Map/Tilesets/Modern tiles_Free/";
    static readonly string[] CourseChars =
    {
        CHARS + "Characters_free/Alex_idle_16x16.png", CHARS + "Characters_free/Amelia_idle_16x16.png",
        CHARS + "Characters_free/Bob_idle_16x16.png", CHARS + "Old/idle_16x16_2.png", null,
    };

    static void UseCourseCharacter(GameObject npc, int i)
    {
        var path = i < CourseChars.Length ? CourseChars[i] : null;
        if (path == null) return;                              // keeps the temp student art
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && ti.filterMode != FilterMode.Point) { ti.filterMode = FilterMode.Point; ti.SaveAndReimport(); }   // crisp pixels
        // the front-facing frame is the 4th one (_3)
        var sp = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(s => s.name.EndsWith("_3"));
        var body = npc.transform.Find("Body");
        if (sp == null || body == null) return;
        var sr = body.GetComponent<SpriteRenderer>();
        sr.sprite = sp;
        float scale = sp.pixelsPerUnit / 16f;                  // these sheets are 100 px per unit: scale to the map's 16
        float w = sp.rect.width / sp.pixelsPerUnit;            // pivot is bottom-left: shift half a width left
        body.localScale = new Vector3(scale, scale, 1);
        body.localPosition = new Vector3(-w * scale / 2f, -0.5f, 0);
        var feet = body.GetComponent<BoxCollider2D>();
        if (feet != null) { feet.size = new Vector2(0.7f, 0.35f) / scale; feet.offset = new Vector2(w / 2f, 0.2f / scale); }
        var name = npc.transform.Find("Name");                 // name tag just above this (shorter) character's head
        if (name != null) name.localPosition = new Vector3(0, 0.75f, 0);
    }

    // a round glowing pad you press E on
    static GameObject Pad(GameObject gen, string objName, string label, Vector3 pos, Color color)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(gen.transform, false);
        go.transform.position = pos;
        var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 1.4f;
        var ring = MakeSprite(go.transform, "Ring", circle, color, baseOrder - 1);
        ring.transform.localScale = new Vector3(1.8f, 1.8f, 1);
        var core = MakeSprite(go.transform, "Core", circle, new Color(1, 1, 1, 0.85f), baseOrder - 1);
        core.transform.localScale = new Vector3(1.1f, 1.1f, 1);
        core.sortingOrder = baseOrder;
        var lbl = Label(go.transform, "Name", label, color);
        lbl.transform.localPosition = new Vector3(0, 1.1f, 0);
        MinimapIcon(go.transform, color, 2.4f);
        return go;
    }

    static void Hook(GameObject go, string prompt, UnityAction action)
    {
        var it = go.AddComponent<Interactable>();
        var so = new SerializedObject(it);
        so.FindProperty("prompt").stringValue = prompt;
        so.FindProperty("interactionArea").objectReferenceValue =
            go.GetComponents<Collider2D>().FirstOrDefault(c => c.isTrigger) ?? go.GetComponent<Collider2D>();
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEventTools.AddPersistentListener(it.OnInteract, action);
        EditorUtility.SetDirty(it);
    }

    // company billboards on the lobby's north corridor wall. To choose the spots yourself, make an empty
    // GameObject called "Billboard Spots" with one child per board (the child sits where the player stands).
    static void Billboards(Scene scene, GameObject gen, Room lobby)
    {
        var spots = new List<Vector3>();
        var custom = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Billboard Spots");
        if (custom != null) foreach (Transform t in custom.transform) spots.Add(t.position);
        if (spots.Count == 0)
        {
            // along the top corridor, spread evenly between the spawn end and the far end
            var top = lobby.cells.Where(c => c.y > lobby.bounds.max.y - 5f).ToList();
            if (top.Count == 0) return;
            float x0 = top.Min(c => c.x) + 10f, x1 = top.Max(c => c.x) - 6f, y = top.Max(c => c.y);
            int n = OHContent.Companies.Length;
            for (int i = 0; i < n; i++) spots.Add(new Vector3(Mathf.Lerp(x0, x1, n == 1 ? 0.5f : i / (float)(n - 1)), y, 0));
        }

        for (int i = 0; i < OHContent.Companies.Length && i < spots.Count; i++)
        {
            var co = OHContent.Companies[i];
            var stand = custom != null ? spots[i] : FreeSpot(lobby, spots[i], 1.5f);
            CompanyBoard(gen, co, stand, "Billboard - ", 2.3f, 1f, false);
            lobby.taken.Add(stand);
        }
    }

    // a company board: hangs on the wall (lobby) or stands on a post (Hall of Fame poster). Press E for the company card.
    static void CompanyBoard(GameObject gen, OHContent.Company co, Vector3 stand, string prefix, float height, float scale, bool post)
    {
        {
            var go = new GameObject(prefix + co.name);
            go.transform.SetParent(gen.transform, false);
            go.transform.position = stand;
            var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 2.2f;

            // the board hangs on the wall just above where you stand
            var board = new GameObject("Board");
            board.transform.SetParent(go.transform, false);
            board.transform.localPosition = new Vector3(0, height, 0);
            board.transform.localScale = new Vector3(scale, scale, 1);
            if (post)
            {
                var pole = MakeSprite(go.transform, "Post", box, new Color32(20, 27, 46, 255), baseOrder - 3);
                pole.transform.localScale = new Vector3(0.14f, height, 1);
                pole.transform.localPosition = new Vector3(0, height / 2f, 0);
            }
            var frame = MakeSprite(board.transform, "Frame", box, new Color32(20, 27, 46, 255), baseOrder - 2);
            frame.transform.localScale = new Vector3(3.4f, 1.9f, 1);
            var face = MakeSprite(board.transform, "Face", box, co.color, baseOrder - 1);
            face.transform.localScale = new Vector3(3.1f, 1.6f, 1);
            var name = new GameObject("Company");
            name.transform.SetParent(board.transform, false);
            var t = name.AddComponent<TextMeshPro>();
            if (font != null) t.font = font;
            t.text = co.name; t.fontSize = 2.4f; t.color = Color.white; t.fontStyle = FontStyles.Bold;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.Normal;
            t.enableAutoSizing = true; t.fontSizeMin = 1.2f; t.fontSizeMax = 2.6f;
            t.rectTransform.sizeDelta = new Vector2(2.9f, 1.4f);
            t.GetComponent<MeshRenderer>().sortingOrder = baseOrder;
            // (no minimap dot for billboards: the minimap only marks you, the people to talk to and the pads)

            // logo: drop <logo>.png into Assets/OpenHouse/Logos/ and rebuild - it goes on the board and the card
            var logo = string.IsNullOrEmpty(co.logo) ? null : LogoSprite(co.logo);
            if (logo != null)
            {
                var plate = MakeSprite(board.transform, "Logo Plate", box, Color.white, baseOrder);
                plate.transform.localPosition = new Vector3(0, 0.22f, 0);
                plate.transform.localScale = new Vector3(2.7f, 0.95f, 1);
                var lsr = MakeSprite(board.transform, "Logo", logo, Color.white, baseOrder + 1);
                var sz = logo.bounds.size;
                float k = Mathf.Min(2.5f / Mathf.Max(0.01f, sz.x), 0.8f / Mathf.Max(0.01f, sz.y));
                lsr.transform.localScale = new Vector3(k, k, 1);
                lsr.transform.localPosition = new Vector3(-logo.bounds.center.x * k, 0.22f - logo.bounds.center.y * k, 0);
                t.rectTransform.sizeDelta = new Vector2(2.9f, 0.5f);
                name.transform.localPosition = new Vector3(0, -0.52f, 0);
                t.fontSizeMax = 1.6f;
            }

            // Wei Li's pixel posters (Resources/PixelHUD/poster_*): same art as the lobby billboards
            var pixel = PixelPoster(co.logo);
            if (pixel != null)
            {
                board.SetActive(false);
                var ps = MakeSprite(go.transform, "Poster", pixel, Color.white, baseOrder - 2);
                ps.transform.localPosition = new Vector3(0, height, 0);
                ps.transform.localScale = new Vector3(0.75f * scale, 0.75f * scale, 1);
            }

            var bb = go.AddComponent<Billboard>();
            bb.companyName = co.name; bb.description = co.blurb; bb.details = co.details; bb.color = co.color; bb.lockSeconds = 3f;
            bb.logo = logo;
            Hook(go, "Read: " + co.name, bb.Open);
        }
    }

    // logo key -> Wei Li's pixel poster (Assets/Resources/PixelHUD/poster_<x>.png)
    static Sprite PixelPoster(string logo)
    {
        string key = logo == "aws" ? "aws" : logo == "azure" ? "azure" : logo == "google-cloud" ? "gcp" : logo == "alibaba-cloud" ? "cloud" : null;
        return key == null ? null : AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Resources/PixelHUD/poster_" + key + ".png");
    }

    const string LOGOS = "Assets/OpenHouse/Logos/";
    // imports Assets/OpenHouse/Logos/<key>.png as a smooth (bilinear) sprite with a centre pivot
    static Sprite LogoSprite(string key)
    {
        string path = LOGOS + key + ".png";
        if (!System.IO.File.Exists(path)) { Debug.Log("[Gameplay] No logo yet: " + path); return null; }
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single))
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.filterMode = FilterMode.Bilinear;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ================================================================ path guide
    static void BakePathGuide(Scene scene, GameObject gen)
    {
        var onMap = rooms.Where(r => !IsWinner(r)).ToList();
        Bounds all = onMap[0].bounds;
        foreach (var r in onMap) all.Encapsulate(r.bounds);
        float cell = rooms.Min(r => Mathf.Min(r.step.x, r.step.y));
        var origin = new Vector2(all.min.x + cell * 0.5f, all.min.y + cell * 0.5f);
        int w = Mathf.CeilToInt(all.size.x / cell), h = Mathf.CeilToInt(all.size.y / cell);
        var walk = new byte[w * h];
        int open = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var p = new Vector3(origin.x + x * cell, origin.y + y * cell, 0);
                bool ok = Walkable(p) && !bodies.Exists(b => Mathf.Abs(b.x - p.x) < 0.75f && Mathf.Abs(b.y - p.y) < 0.75f);
                if (ok) { walk[y * w + x] = 1; open++; }
            }

        var go = new GameObject("Path Guide");
        go.transform.SetParent(gen.transform, false);
        var pg = go.AddComponent<PathGuide>();
        pg.origin = origin; pg.cell = cell; pg.width = w; pg.height = h; pg.walk = walk;
        pg.dotSprite = circle;
        // just above the floor/furniture tiles, below characters + labels
        int top = 0;
        foreach (var tr in Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (tr.gameObject.scene == scene && tr.sortingLayerID == 0) top = Mathf.Max(top, tr.sortingOrder);
        pg.sortingOrder = Mathf.Min(top + 1, baseOrder + 70);
        EditorUtility.SetDirty(pg);
        Debug.Log("[Gameplay] Path guide baked: " + w + "x" + h + " cells, " + open + " walkable.");
    }

    // ================================================================ prototype copy
    class Copied { public GameObject player, canvas, manager; public Camera small, big; }

    static Copied CopyFromPrototype(Scene target, GameObject gen)
    {
        var result = new Copied();
        if (!System.IO.File.Exists(PROTO)) { Debug.LogWarning("[Gameplay] " + PROTO + " not found."); return result; }
        var proto = EditorSceneManager.OpenScene(PROTO, OpenSceneMode.Additive);
        try
        {
            var roots = proto.GetRootGameObjects();
            GameObject pPlayer = roots.FirstOrDefault(g => g.GetComponent<PlayerMovement>() != null);
            GameObject pCanvas = roots.FirstOrDefault(g => g.GetComponent<Canvas>() != null && g.transform.Find("SmallMinimap") != null);
            GameObject pManager = roots.FirstOrDefault(g => g.GetComponent<MinimapManager>() != null);
            Camera pSmall = null, pBig = null;
            foreach (var c in proto.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
            {
                if (c.name == "SmallMinimapCamera") pSmall = c;
                if (c.name == "BigMinimapCamera") pBig = c;
            }
            bool needLight = !target.GetRootGameObjects().Any(g => g.GetComponentsInChildren<Component>(true).Any(c => c != null && c.GetType().Name == "Light2D"));
            GameObject pLight = needLight ? roots.FirstOrDefault(g => g.GetComponents<Component>().Any(c => c != null && c.GetType().Name == "Light2D")) : null;

            // copy them together so references between them (player -> blackout panel,
            // minimap manager -> canvas + cameras) stay connected
            var temp = new GameObject("__copy");
            SceneManager.MoveGameObjectToScene(temp, proto);
            foreach (var go in new[] { pPlayer, pCanvas, pManager, pSmall ? pSmall.gameObject : null, pBig ? pBig.gameObject : null, pLight })
                if (go != null) go.transform.SetParent(temp.transform, true);
            // the light is switched off while copying, so there are never two global lights at once (Unity logs an error)
            if (pLight != null) pLight.SetActive(false);
            var clone = Object.Instantiate(temp);
            SceneManager.MoveGameObjectToScene(clone, target);

            Transform T(string n) => clone.transform.Find(n);
            if (pPlayer) { result.player = T(pPlayer.name).gameObject; result.player.name = "Player"; }
            if (pCanvas) { result.canvas = T(pCanvas.name).gameObject; result.canvas.name = "Minimap + Door Wipe Canvas"; }
            if (pManager) result.manager = T(pManager.name).gameObject;
            if (pSmall) result.small = T(pSmall.name).GetComponent<Camera>();
            if (pBig) result.big = T(pBig.name).GetComponent<Camera>();
            GameObject light = pLight ? T(pLight.name).gameObject : null;
            if (light != null) light.SetActive(true);

            foreach (var go in new[] { result.player, result.canvas, result.manager, light })
                if (go != null) go.transform.SetParent(gen.transform, true);
            var cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(c => c.gameObject.scene == target && c.CompareTag("MainCamera"));
            // earlier builds left their minimap cameras on the main camera: remove them so only one of each renders
            if (cam != null)
                foreach (var old in cam.GetComponentsInChildren<Camera>(true).Where(c => c != cam && (c.name == "SmallMinimapCamera" || c.name == "BigMinimapCamera")).ToList())
                    Object.DestroyImmediate(old.gameObject);
            foreach (var c in new[] { result.small, result.big })
            {
                if (c == null) continue;
                if (cam != null) { c.transform.SetParent(cam.transform, false); c.transform.localPosition = Vector3.zero; }
                else c.transform.SetParent(gen.transform, true);
            }
            Object.DestroyImmediate(clone);
        }
        finally
        {
            EditorSceneManager.CloseScene(proto, true);   // prototype scene is left exactly as it was
        }
        return result;
    }

    // ================================================================ NPCs + stations
    static GameObject MakeNpc(GameObject gen, string objName, string displayName, Color color, Vector3 pos,
        (string who, string line)[] lines)
    {
        var go = Character(gen, objName, displayName, color, pos, 1.4f);
        var trigger = go.AddComponent<DialogueTrigger>();
        var tso = new SerializedObject(trigger);
        tso.FindProperty("triggerMode").enumValueIndex = (int)DialogueTrigger.TriggerMode.External;
        tso.FindProperty("triggerOnlyOnce").boolValue = false;
        tso.ApplyModifiedPropertiesWithoutUndo();
        var list = (List<DialogueLine>)typeof(DialogueTrigger)
            .GetField("dialogueLines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(trigger);
        list.Clear();
        foreach (var (who, line) in lines)
            list.Add(new DialogueLine { speakerName = who, sentence = line, typingSpeed = 0.035f, onLineEndEvent = new UnityEvent() });

        var it = go.AddComponent<Interactable>();
        var so = new SerializedObject(it);
        so.FindProperty("prompt").stringValue = "Talk to " + displayName;
        so.FindProperty("interactionArea").objectReferenceValue = go.GetComponent<CircleCollider2D>();
        so.FindProperty("dialogueTrigger").objectReferenceValue = trigger;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(trigger);
        return go;
    }

    static UnityEvent DialogueCompletedEvent(DialogueTrigger t)
    {
        var f = typeof(DialogueTrigger).GetField("onDialogueCompleted", BindingFlags.NonPublic | BindingFlags.Instance);
        var ev = (UnityEvent)f.GetValue(t);
        if (ev == null) { ev = new UnityEvent(); f.SetValue(t, ev); }
        return ev;
    }

    // a quest station: a short story chat, then its minigame starts
    // plot line: what an NPC says while its quest is locked / after it's fixed (QuestNpcState swaps the lines in play)
    static QuestNpcState Story(GameObject npc, string quest, (string who, string line)[] locked, (string who, string line)[] done)
    {
        var st = npc.AddComponent<QuestNpcState>();
        st.questName = quest;
        if (locked != null) foreach (var (w, l) in locked) st.lockedLines.Add(QuestNpcState.Line(w, l));
        if (done != null) foreach (var (w, l) in done) st.doneLines.Add(QuestNpcState.Line(w, l));
        EditorUtility.SetDirty(st);
        return st;
    }

    // talk-in-order: this NPC needs the visitor at step 'need' (else says 'wait'), and finishing its chat gives step 'give'
    static void InOrder(GameObject npc, QuestNpcState st, int need, int give, (string who, string line)[] wait)
    {
        st.needStep = need; st.giveStep = give;
        if (wait != null) foreach (var (w, l) in wait) st.waitLines.Add(QuestNpcState.Line(w, l));
        if (give > 0) UnityEventTools.AddPersistentListener(DialogueCompletedEvent(npc.GetComponent<DialogueTrigger>()), st.ReachStep);
        EditorUtility.SetDirty(st);
    }

    // ---------------- character art (Assets/OpenHouse/Art/Characters, 32x32 frames) ----------------
    const string CHAR_ART = "Assets/OpenHouse/Art/Characters/";
    static float charPPU = 16f;
    static Vector2 charPivot = new Vector2(0.5f, 0f);

    // slices a sheet of 32x32 frames (cols x rows) and returns them row by row, top row first
    static Sprite[] SheetFrames(string file, int cols, int rows)
    {
        string path = CHAR_ART + file;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { Debug.LogWarning("[Gameplay] Missing character art " + path); return null; }
        string bn = System.IO.Path.GetFileNameWithoutExtension(file);
#pragma warning disable 0618
        bool need = ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Multiple
            || Mathf.Abs(ti.spritePixelsPerUnit - charPPU) > 0.01f || ti.filterMode != FilterMode.Point
            || ti.spritesheet == null || ti.spritesheet.Length != cols * rows
            || (ti.spritesheet.Length > 0 && (ti.spritesheet[0].pivot - charPivot).sqrMagnitude > 0.0001f);
        if (need)
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Multiple;
            ti.spritePixelsPerUnit = charPPU; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.alphaIsTransparency = true;
            var metas = new SpriteMetaData[cols * rows];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    metas[r * cols + c] = new SpriteMetaData
                    {
                        name = bn + "_" + r + "_" + c,
                        rect = new Rect(c * 32, (rows - 1 - r) * 32, 32, 32),
                        alignment = (int)SpriteAlignment.Custom,
                        pivot = charPivot,
                    };
            ti.spritesheet = metas;
            ti.SaveAndReimport();
        }
#pragma warning restore 0618
        var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name, s => s);
        var res = new Sprite[cols * rows];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                all.TryGetValue(bn + "_" + r + "_" + c, out res[r * cols + c]);
        return res;
    }

    // player walk cycle from player-four-directions.png: rows = down, left, right, up; column 0 = standing, 1-4 = walking
    static void UsePlayerAnimations(GameObject player, SpriteRenderer sr)
    {
        var pm = player.GetComponent<PlayerMovement>();
        if (pm == null || sr == null) return;
        if (sr.sprite != null)
        {
            // keep the player the same size and anchored the same way as the team's original sprite
            float worldH = sr.sprite.rect.height / sr.sprite.pixelsPerUnit;
            charPPU = 26f / Mathf.Max(0.01f, worldH);     // the character is ~26 px tall inside its 32 px frame
            charPivot = new Vector2(sr.sprite.pivot.x / sr.sprite.rect.width, sr.sprite.pivot.y / sr.sprite.rect.height);
        }
        var fr = SheetFrames("player-four-directions.png", 5, 4);
        if (fr == null || fr.Any(x => x == null)) return;
        var so = new SerializedObject(pm);
        string[] dirs = { "down", "left", "right", "up" };
        for (int d = 0; d < 4; d++)
        {
            so.FindProperty(dirs[d] + ".idle").objectReferenceValue = fr[d * 5];
            var wf = so.FindProperty(dirs[d] + ".walkFrames");
            wf.arraySize = 4;
            for (int i = 0; i < 4; i++) wf.GetArrayElementAtIndex(i).objectReferenceValue = fr[d * 5 + 1 + i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        sr.sprite = fr[0];
        EditorUtility.SetDirty(pm);
    }

    // which idle sheet each story NPC uses (Assets/OpenHouse/Art/Characters; the npc-* and student-c* sheets are
    // recoloured / redrawn from the team's character sheets so every NPC matches the player's style)
    static string SheetFor(string displayName)
    {
        var n = displayName.ToLower();
        if (n.Contains("nimbus")) return "npc-nimbus-idle.png";
        if (n.Contains("byte")) return "npc-byte-idle.png";
        if (n.Contains("mr. tan")) return "teacher-blazer-idle.png";
        if (n.Contains("ray")) return "teacher-clipboard-idle.png";
        if (n.Contains("file transfer") || n.Contains("archie")) return "student-headphones-idle.png";
        if (n.Contains("wire") || n.Contains("technician")) return "teacher-cardigan-idle.png";
        if (n.Contains("harness") || n.Contains("pixel")) return "teacher-bun-idle.png";
        return null;
    }

    // an NPC drawn with one of the 4-frame idle sheets (same style and size as the player)
    static void UseSheetCharacter(GameObject npc, string file)
    {
        if (npc.GetComponentInChildren<NpcIdleAnim>() != null) return;
        var fr = SheetFrames(file, 4, 1);
        var body = npc.transform.Find("Body");
        if (fr == null || fr[0] == null || body == null) return;
        var bsr = body.GetComponent<SpriteRenderer>();
        bsr.sprite = fr[0]; bsr.color = Color.white;
        float h = 32f / charPPU;
        body.localScale = Vector3.one;
        // feet (about 2.5 px above the frame bottom) at the same spot as the other NPCs' feet (y -0.5)
        float feetY = -charPivot.y * h + 2.5f / charPPU;            // feet, relative to the sprite's pivot
        body.localPosition = new Vector3(0, -0.5f - feetY, 0);
        var feet = body.GetComponent<BoxCollider2D>();
        if (feet == null) feet = body.gameObject.AddComponent<BoxCollider2D>();
        feet.size = new Vector2(0.7f, 0.35f); feet.offset = new Vector2(0, feetY + 0.15f);
        if (body.GetComponent<NpcDepth>() == null) body.gameObject.AddComponent<NpcDepth>().baseOrder = baseOrder;
        var anim = body.gameObject.AddComponent<NpcIdleAnim>();
        anim.target = bsr; anim.frames = fr;
        var name = npc.transform.Find("Name");
        if (name != null) name.localPosition = new Vector3(0, -0.5f + 26f / charPPU + 0.3f, 0);
    }

    static GameObject Station(GameObject gen, Room room, string objName, string displayName, Color color, string quest,
        (string who, string line)[] story)
    {
        var pos = FreeSpot(room, room.centroid, 2.5f);
        room.taken.Add(pos);
        var go = MakeNpc(gen, objName, displayName, color, pos, story);
        go.GetComponent<CircleCollider2D>().radius = 1.8f;
        if (go.GetComponentInChildren<NpcIdleAnim>() == null) go.transform.Find("Body").localScale = new Vector3(1.1f, 1.1f, 1);
        var so = new SerializedObject(go.GetComponent<Interactable>());
        so.FindProperty("prompt").stringValue = "Start " + displayName;
        so.ApplyModifiedPropertiesWithoutUndo();
        var launcher = go.AddComponent<MinigameLauncher>();
        launcher.questName = quest;
        UnityEventTools.AddPersistentListener(DialogueCompletedEvent(go.GetComponent<DialogueTrigger>()), launcher.Launch);
        AddQuestArea(go, room, quest);
        return go;
    }

    static readonly List<Vector3> bodies = new List<Vector3>();

    // a TV on a stand (Map sprite from Tiles Recent 1) with a StoryScreen drawn over its display
    static void StoryScreenAt(GameObject gen, Room room, string name, StoryScreen.Kind kind, Vector3 near)
    {
        var pos = FreeSpot(room, near, 1.6f);
        room.taken.Add(pos);
        bodies.Add(pos);
        var go = Prop(gen.transform, name, "tv_stand", pos, PropLayer.Wall, false);
        foreach (var sr in go.GetComponentsInChildren<SpriteRenderer>()) sr.sortingOrder = 0;
        var group = go.AddComponent<SortingGroup>(); group.sortingOrder = baseOrder - 1;
        var col = go.AddComponent<BoxCollider2D>(); col.size = new Vector2(1.1f, 0.35f); col.offset = new Vector2(0, 0.2f);

        var ss = go.AddComponent<StoryScreen>();
        ss.kind = kind; ss.baseOrder = baseOrder;
        ss.display = MakeSprite(go.transform, "Display", box, Color.black, 1);
        ss.display.transform.localPosition = new Vector3(-0.03f, 1.5f, 0);
        ss.display.transform.localScale = new Vector3(1.4f, 0.72f, 1);
        ss.bar = MakeSprite(go.transform, "Bar", box, new Color(1f, 1f, 1f, 0.85f), 2);
        ss.bar.transform.localPosition = new Vector3(0, 1.2f, 0);
        ss.bar.transform.localScale = new Vector3(0.5f, 0.06f, 1);
        var tgo = new GameObject("Text");
        tgo.transform.SetParent(go.transform, false);
        tgo.transform.localPosition = new Vector3(-0.03f, 1.52f, 0);
        var t = tgo.AddComponent<TextMeshPro>();
        if (font != null) t.font = font;
        t.fontSize = 1.6f; t.color = Color.white; t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
        t.enableAutoSizing = true; t.fontSizeMin = 0.5f; t.fontSizeMax = 1.6f;
        t.rectTransform.sizeDelta = new Vector2(1.3f, 0.66f);
        t.GetComponent<MeshRenderer>().sortingOrder = 3;
        ss.text = t;
    }

    static readonly Dictionary<string, Vector3> kept = new Dictionary<string, Vector3>();

    static GameObject Character(GameObject gen, string objName, string displayName, Color color, Vector3 pos, float talkRadius)
    {
        if (kept.TryGetValue(objName, out var moved)) pos = moved;      // placed by hand last time
        bodies.Add(pos);
        var go = new GameObject(objName);
        go.transform.SetParent(gen.transform, false);
        go.transform.position = pos;
        var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = talkRadius;
        var art = NpcSprite(displayName);
        var body = MakeSprite(go.transform, "Body", art != null ? art : box, art != null ? Color.white : color, baseOrder);
        if (art != null)
        {
            // temp pixel character (Assets/OpenHouse/Art/NPC), feet at the spot; only the feet are solid,
            // so the player bumps into the NPC but can walk past its head
            body.transform.localPosition = new Vector3(0, -0.5f, 0);
            body.transform.localScale = Vector3.one;
            var feet = body.gameObject.AddComponent<BoxCollider2D>();
            feet.size = new Vector2(0.7f, 0.35f); feet.offset = new Vector2(0, 0.2f);
            body.gameObject.AddComponent<NpcDepth>().baseOrder = baseOrder;
        }
        else
        {
            body.transform.localScale = new Vector3(0.9f, 0.9f, 1);
            body.gameObject.AddComponent<BoxCollider2D>();      // solid: you bump into it
        }
        var lbl = Label(go.transform, "Name", displayName, Color.white);
        lbl.transform.localPosition = new Vector3(0, art != null ? 1.3f : 1f, 0);
        MinimapIcon(go.transform, new Color32(255, 220, 60, 255), 2.4f);
        var sheet = SheetFor(displayName);                     // same pixel style as the player (Art/Characters)
        if (sheet != null) UseSheetCharacter(go, sheet);
        return go;
    }

    // temp NPC art: Assets/OpenHouse/Art/NPC/npc_<name>.png (swap the PNGs for real art, same names)
    const string NPC_ART = "Assets/OpenHouse/Art/NPC/";
    static Sprite NpcSprite(string displayName)
    {
        var n = displayName.ToLower();
        string key = n.Contains("nimbus") ? "npc_guide" : n.Contains("byte") ? "npc_byte" : n.Contains("ray") ? "npc_ray"
            : n.Contains("file transfer") || n.Contains("archie") ? "npc_archie" : n.Contains("wire") || n.Contains("technician") ? "npc_technician"
            : n.Contains("harness") || n.Contains("pixel") ? "npc_pixel" : "npc_student";
        return PixelArt(NPC_ART + key + ".png");
    }

    // import a PNG as a 16 px-per-unit pixel sprite with its pivot at the bottom (feet)
    static Sprite PixelArt(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return null;
        if (ti.textureType != TextureImporterType.Sprite || ti.spritePixelsPerUnit != 16 || ti.filterMode != FilterMode.Point)
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 16; ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            var st = new TextureImporterSettings(); ti.ReadTextureSettings(st);
            st.spriteAlignment = (int)SpriteAlignment.BottomCenter; ti.SetTextureSettings(st);
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // quest panel click -> wipe to a spot next to this object
    static void AddQuestArea(GameObject go, Room room, string quest)
    {
        var area = go.AddComponent<MapArea>();
        area.areaName = room.name;
        area.questName = quest;
        var sp = new GameObject("Quest Spawn Point (move me)");
        sp.transform.SetParent(go.transform, true);
        sp.transform.position = FreeSpot(room, go.transform.position + new Vector3(0, -1.3f, 0), 1.0f);
        area.spawnPoint = sp.transform;
    }

    // ================================================================ dialogue + prompt UI
    static (InteractionUI, DialogueManager) MakeDialogueUI(GameObject gen)
    {
        var canvasGO = new GameObject("Gameplay UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(gen.transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 50;   // above HUD (10), below home screen (200)
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
        var panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ART + "Panels/dark_panel.png");

        // interact prompt (bottom centre)
        var btnRT = UIRect("InteractButton", canvasGO.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(640, 72));
        var btnImg = btnRT.gameObject.AddComponent<Image>();
        btnImg.sprite = panelSprite; btnImg.type = Image.Type.Sliced; btnImg.pixelsPerUnitMultiplier = 0.25f;
        var btn = btnRT.gameObject.AddComponent<Button>(); btn.targetGraphic = btnImg;
        var promptLabel = UIText("Label", btnRT, "Talk (E / tap)", 30, Color.white, TextAlignmentOptions.Center);
        promptLabel.textWrappingMode = TextWrappingModes.NoWrap;
        promptLabel.enableAutoSizing = true; promptLabel.fontSizeMin = 18; promptLabel.fontSizeMax = 30;
        Stretch(promptLabel.rectTransform, 16);

        // dialogue box (bottom, full width)
        var root = UIRect("DialogueRoot", canvasGO.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 40), new Vector2(-240, 270));
        root.pivot = new Vector2(0.5f, 0); root.anchoredPosition = new Vector2(0, 40);
        var cg = root.gameObject.AddComponent<CanvasGroup>();
        var boxRT = UIRect("DialogueBox", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var boxImg = boxRT.gameObject.AddComponent<Image>();
        boxImg.sprite = panelSprite; boxImg.type = Image.Type.Sliced; boxImg.pixelsPerUnitMultiplier = 0.25f;
        var nameT = UIText("SpeakerName", boxRT, "", 36, new Color32(255, 210, 90, 255), TextAlignmentOptions.TopLeft);
        Anchor(nameT.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(48, -28), new Vector2(-96, 50));
        var lineT = UIText("DialogueText", boxRT, "", 32, Color.white, TextAlignmentOptions.TopLeft);
        lineT.rectTransform.anchorMin = Vector2.zero; lineT.rectTransform.anchorMax = Vector2.one;
        lineT.rectTransform.offsetMin = new Vector2(48, 50); lineT.rectTransform.offsetMax = new Vector2(-48, -90);
        var cont = UIText("ContinuePrompt", boxRT, "E / click  >>", 24, new Color32(170, 190, 230, 255), TextAlignmentOptions.BottomRight);
        cont.rectTransform.anchorMin = cont.rectTransform.anchorMax = new Vector2(1, 0);
        cont.rectTransform.pivot = new Vector2(1, 0); cont.rectTransform.sizeDelta = new Vector2(320, 40);
        cont.rectTransform.anchoredPosition = new Vector2(-40, 22);
        root.gameObject.SetActive(false);

        var ui = canvasGO.AddComponent<InteractionUI>();
        var dmGO = new GameObject("DialogueManager");
        dmGO.transform.SetParent(gen.transform, false);
        var dm = dmGO.AddComponent<DialogueManager>();
        var dso = new SerializedObject(dm);
        dso.FindProperty("cinematicRoot").objectReferenceValue = root.gameObject;
        dso.FindProperty("cinematicCanvasGroup").objectReferenceValue = cg;
        dso.FindProperty("cinematicRootRect").objectReferenceValue = root;
        dso.FindProperty("dialogueBoxRect").objectReferenceValue = boxRT;
        dso.FindProperty("cinematicNameText").objectReferenceValue = nameT;
        dso.FindProperty("cinematicSentenceText").objectReferenceValue = lineT;
        dso.FindProperty("cinematicContinuePrompt").objectReferenceValue = cont.gameObject;
        dso.FindProperty("continuePromptRect").objectReferenceValue = cont.rectTransform;
        dso.ApplyModifiedPropertiesWithoutUndo();

        var uso = new SerializedObject(ui);
        uso.FindProperty("interactButton").objectReferenceValue = btn;
        uso.FindProperty("promptLabel").objectReferenceValue = promptLabel;
        uso.FindProperty("dialogueManager").objectReferenceValue = dm;
        uso.ApplyModifiedPropertiesWithoutUndo();
        btnRT.gameObject.SetActive(false);
        return (ui, dm);
    }

    // ================================================================ camera + minimap
    static void SetupCamera(Scene scene, GameObject player)
    {
        var cam = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(c => c.gameObject.scene == scene && c.CompareTag("MainCamera"));
        if (cam == null) { Debug.LogWarning("[Gameplay] No Main Camera in the map."); return; }
        var follow = cam.GetComponent<CameraFollow>(); if (follow == null) follow = cam.gameObject.AddComponent<CameraFollow>();
        var so = new SerializedObject(follow);
        so.FindProperty("target").objectReferenceValue = player.transform;
        so.ApplyModifiedPropertiesWithoutUndo();
        var p = player.transform.position;
        cam.transform.position = new Vector3(p.x, p.y, cam.transform.position.z);
        cam.cullingMask &= ~(1 << MINIMAP_LAYER);      // minimap icons only show on the minimap
        EditorUtility.SetDirty(cam);
    }

    static void SetupMinimap(Copied c, Room lobby, GameObject gen)
    {
        // a RoomData per room, so the map dropdown + "you are here" use the new map
        var datas = new List<RoomData>();
        Bounds all = lobby.bounds;
        foreach (var r in rooms.OrderBy(r => r == lobby ? 0 : 1))
        {
            if (!IsWinner(r)) all.Encapsulate(r.bounds);      // the Winner Room sits off the map
            var rd = r.root.GetComponent<RoomData>(); if (rd == null) rd = r.root.AddComponent<RoomData>();
            rd.roomName = r.name;
            rd.cameraPosition = new Vector3(r.bounds.center.x, r.bounds.center.y, 0);
            float fit = Mathf.Max(r.bounds.extents.y, r.bounds.extents.x * 0.6f) + 2f;
            rd.defaultZoom = fit; rd.minZoom = 4; rd.maxZoom = Mathf.Max(fit * 2.5f, 40);
            r.root.GetComponent<MapZone>().minimapRoom = rd;
            EditorUtility.SetDirty(rd); EditorUtility.SetDirty(r.root);
            datas.Add(rd);

            // "Teleport here" spot for the big map: your own "TP ..." object in the room if there is one
            var tp = new GameObject("Teleport Point - " + r.name);
            tp.transform.SetParent(gen.transform, false);
            tp.transform.position = FreeSpot(r, r.centroid, 1f);
            var mtp = tp.AddComponent<MapTeleportPoint>();
            mtp.roomName = r.name;
            mtp.target = r.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("TP"));
        }

        foreach (var cam in new[] { c.small, c.big })
        {
            if (cam == null) continue;
            cam.cullingMask = (1 << 0) | (1 << MINIMAP_LAYER);   // the real map + icons
            EditorUtility.SetDirty(cam);
        }
        if (c.small != null) c.small.orthographicSize = 14;

        var mm = c.manager != null ? c.manager.GetComponent<MinimapManager>() : null;
        if (mm == null) { Debug.LogWarning("[Gameplay] No MinimapManager copied - minimap skipped."); return; }
        mm.allRooms = datas;
        if (mm.GetComponent<MapPanelStyle>() == null) mm.gameObject.AddComponent<MapPanelStyle>();   // nicer big map (M)
        mm.currentRoom = datas[0];
        mm.worldMin = new Vector2(all.min.x, all.min.y);
        mm.worldMax = new Vector2(all.max.x, all.max.y);
        if (mm.smallMinimap != null)
        {
            mm.smallMinimap.SetActive(true);
            var rt = mm.smallMinimap.GetComponent<RectTransform>();
            if (rt != null) { rt.sizeDelta = new Vector2(320, 320); rt.anchoredPosition = new Vector2(-180, -310); }   // below the player name
        }
        EditorUtility.SetDirty(mm);
    }

    static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>(FindObjectsInactive.Include) != null) return;
        var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
        var t = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (t != null) es.AddComponent(t); else es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
    }

    // ================================================================ small helpers
    static void PrepareSprites()
    {
        foreach (var (file, ppu) in new[] { ("box.png", 16f), ("circle.png", 32f) })
        {
            var path = ART + "Gameplay/" + file;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { Debug.LogWarning("[Gameplay] Missing " + path); continue; }
            if (ti.textureType != TextureImporterType.Sprite || ti.spriteImportMode != SpriteImportMode.Single
                || !Mathf.Approximately(ti.spritePixelsPerUnit, ppu) || ti.filterMode != FilterMode.Point)
            {
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = ppu; ti.filterMode = FilterMode.Point;
                ti.textureCompression = TextureImporterCompression.Uncompressed; ti.mipmapEnabled = false;
                ti.SaveAndReimport();
            }
        }
        box = AssetDatabase.LoadAssetAtPath<Sprite>(ART + "Gameplay/box.png");
        circle = AssetDatabase.LoadAssetAtPath<Sprite>(ART + "Gameplay/circle.png");
    }

    static SpriteRenderer MakeSprite(Transform parent, string name, Sprite s, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.color = c; sr.sortingOrder = order;
        return sr;
    }

    static TextMeshPro Label(Transform parent, string name, string text, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        if (font != null) t.font = font;
        t.text = text; t.fontSize = 3; t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.rectTransform.sizeDelta = new Vector2(8, 1);
        t.GetComponent<MeshRenderer>().sortingOrder = baseOrder + 81;
        var bg = MakeSprite(go.transform, "Backdrop", box, new Color(0, 0, 0, 0.55f), baseOrder + 80);
        bg.transform.localScale = new Vector3(0.22f * text.Length + 0.3f, 0.42f, 1);
        return t;
    }

    // the player on the minimap: a bigger copy of the player's own sprite instead of a dot
    static void PlayerMinimapIcon(Transform player, SpriteRenderer src)
    {
        if (src == null || src.sprite == null) { MinimapIcon(player, new Color32(255, 70, 70, 255), 3f); return; }
        var old = player.Find("MinimapIcon"); if (old) Object.DestroyImmediate(old.gameObject);
        var go = new GameObject("MinimapIcon");
        go.transform.SetParent(src.transform, false);
        go.layer = MINIMAP_LAYER;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = src.sprite;
        sr.sortingLayerID = src.sortingLayerID;
        sr.sortingOrder = baseOrder + 101;
        float h = src.sprite.rect.height / src.sprite.pixelsPerUnit;
        float k = 2.6f / Mathf.Max(0.01f, h);                    // about 2.6 units tall (twice the real player), so it reads on the small map
        var ls = src.transform.lossyScale;
        go.transform.localScale = new Vector3(k / Mathf.Max(0.01f, ls.x), k / Mathf.Max(0.01f, ls.y), 1);
        go.AddComponent<MinimapMirror>().source = src;
    }

    // background visitors wandering around (art: Assets/OpenHouse/Art/Characters/visitor-*.png)
    static void RoamingVisitors(GameObject gen)
    {
        var where = new (string key, int count)[]
        {
            ("lobby", 8), ("showcase", 5), ("south_west", 5), ("north_east", 5), ("meeting", 4), ("staff", 4), ("winner", 6),
        };
        // visitors + students in different outfits (existing character sheets only)
        // girls and boys take turns; the name always matches the look (girl art gets a girl's name)
        string[] boyLooks = { "visitor-1", "visitor-2", "visitor-3", "visitor-4", "visitor-5", "visitor-6", "student-cap", "student-headphones" };
        string[] girlLooks = { "visitor-girl-1", "visitor-girl-2", "visitor-girl-3", "visitor-girl-4", "visitor-girl-5", "visitor-girl-6" };
        int boys = 0, girls = 0;
        var rnd = new System.Random(7);
        int n = 0;
        foreach (var (key, count) in where)
        {
            var room = Find(key);
            if (room == null || room.cells.Count == 0) continue;
            for (int i = 0; i < count; i++)
            {
                var near = room.cells[rnd.Next(room.cells.Count)];
                var pos = FreeSpot(room, near, 2.2f);
                room.taken.Add(pos);
                bool girl = n % 2 == 1;
                string look = girl ? girlLooks[girls % girlLooks.Length] : boyLooks[boys % boyLooks.Length];
                string who = girl ? GirlNames[girls % GirlNames.Length] : BoyNames[boys % BoyNames.Length];
                if (girl) girls++; else boys++;
                var fr = SheetFrames(look + "-idle.png", 4, 1);
                n++;
                if (fr == null || fr[0] == null) continue;
                var go = new GameObject("Roaming Visitor " + n);
                go.transform.SetParent(gen.transform, false);
                go.transform.position = kept.TryGetValue(go.name, out var movedTo) ? movedTo : pos;
                float h = 32f / charPPU;
                var body = MakeSprite(go.transform, "Body", fr[0], Color.white, baseOrder);
                body.transform.localScale = Vector3.one;
                body.transform.localPosition = new Vector3(0, -(-charPivot.y * h + 2.5f / charPPU), 0);
                body.gameObject.AddComponent<NpcDepth>().baseOrder = baseOrder;
                var anim = body.gameObject.AddComponent<NpcIdleAnim>();
                anim.target = body; anim.frames = fr; anim.framesPerSecond = 5f;
                var r = go.AddComponent<NpcRoamer>();
                r.body = body;
                r.radius = key == "lobby" ? 6f : key == "winner" ? 4.5f : 3.5f;

                // press E for a quick fun fact (the visitor stops walking while you're close)
                var rb = go.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Kinematic;
                var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 1.6f;
                var f1 = FunFacts[rnd.Next(FunFacts.Length)];
                var f2 = FunFacts[rnd.Next(FunFacts.Length)];
                if (f2 == f1) f2 = FunFacts[(System.Array.IndexOf(FunFacts, f1) + 7) % FunFacts.Length];
                AddChat(go, trig, "Talk to " + who, new[]
                {
                    (who, VisitorHellos[rnd.Next(VisitorHellos.Length)]),
                    (who, f1),
                    (who, f2),
                });
            }
        }
    }

    static void AddChat(GameObject go, CircleCollider2D area, string prompt, (string who, string line)[] lines)
    {
        var trigger = go.AddComponent<DialogueTrigger>();
        var tso = new SerializedObject(trigger);
        tso.FindProperty("triggerMode").enumValueIndex = (int)DialogueTrigger.TriggerMode.External;
        tso.FindProperty("triggerOnlyOnce").boolValue = false;
        tso.ApplyModifiedPropertiesWithoutUndo();
        var list = (List<DialogueLine>)typeof(DialogueTrigger)
            .GetField("dialogueLines", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(trigger);
        list.Clear();
        foreach (var (who, line) in lines)
            list.Add(new DialogueLine { speakerName = who, sentence = line, typingSpeed = 0.03f, onLineEndEvent = new UnityEvent() });
        var it = go.AddComponent<Interactable>();
        var so = new SerializedObject(it);
        so.FindProperty("prompt").stringValue = prompt;
        so.FindProperty("interactionArea").objectReferenceValue = area;
        so.FindProperty("dialogueTrigger").objectReferenceValue = trigger;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(trigger);
    }

    static readonly string[] BoyNames =
    {
        "Wei Jie", "Marcus", "Daniel", "Ethan", "Arjun", "Hafiz", "Jun Hao", "Ryan", "Kai", "Irfan", "Ben",
        "Ravi", "Shawn", "Joel", "Dinesh", "Faris", "Kumar", "Hakim", "Darren", "Vincent", "Elijah",
    };

    static readonly string[] GirlNames =
    {
        "Aisha", "Priya", "Hui Min", "Siti", "Mei Ling", "Chloe", "Nurul", "Grace", "Zoe", "Farah",
        "Jia Hui", "Amirah", "Xin Yi", "Rachel", "Yi Xuan", "Natalie", "Aqilah", "Sophia", "Kavya",
    };

    static readonly string[] VisitorHellos =
    {
        "Oh, hi! I'm here for the Open House too. Did you know...",
        "Hey! I just learnt something cool at one of the booths.",
        "Hi there! Fun fact time - I've been collecting these all day.",
        "Hello! My friend told me this one, it blew my mind.",
        "Hi! Want to hear something random I learnt today?",
    };

    // background chatter for the roaming visitors (keep these short; fact-check before the Open House)
    static readonly string[] FunFacts =
    {
        "The 'cloud' is really just lots of computers in data centres around the world, working together.",
        "Singapore is one of Asia's biggest data centre hubs.",
        "AWS, Microsoft Azure, Google Cloud and Alibaba Cloud all have data centres in Singapore.",
        "Some data centres use sea water or cold outside air to keep their servers cool and save energy.",
        "The first computer 'bug' was a real moth, found stuck inside a computer in 1947.",
        "Email is older than the World Wide Web - the first email was sent in 1971.",
        "The very first website went online in 1991, and you can still visit it today.",
        "Most of the internet traffic between countries travels through cables on the sea floor.",
        "When you back up a photo to the cloud, it's usually stored in more than one place, in case a server breaks.",
        "A long passphrase like 'purple-kopi-rainbow-desk' is harder to crack than a short, messy password.",
        "AI chatbots run on huge clusters of GPUs in the cloud - your phone only sends the question and shows the answer.",
        "In 1980, a 2.5 GB hard drive was about the size of a fridge and weighed around 250 kg.",
        "The QWERTY keyboard layout was designed for typewriters back in the 1870s.",
        "Cloud services let a tiny startup rent the same kind of servers that giant companies use.",
        "Streaming a video means a server far away sends it to you in tiny pieces, really, really fast.",
        "A 'server' is just a computer whose job is to serve things - websites, files or games - to other computers.",
        "Turning on two-factor authentication stops most account break-ins, even if someone knows your password.",
        "NYP's School of Information Technology has diplomas in AI, cybersecurity, fintech and computing.",
    };

    static void MinimapIcon(Transform parent, Color c, float size)
    {
        var old = parent.Find("MinimapIcon"); if (old) Object.DestroyImmediate(old.gameObject);
        var sr = MakeSprite(parent, "MinimapIcon", circle, c, baseOrder + 100);
        sr.gameObject.layer = MINIMAP_LAYER;
        var ls = parent.lossyScale;
        sr.transform.localScale = new Vector3(size / Mathf.Max(0.01f, ls.x), size / Mathf.Max(0.01f, ls.y), 1);
    }

    static RectTransform UIRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.anchoredPosition = pos; rt.sizeDelta = size;
        return rt;
    }

    static void Anchor(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = new Vector2(0, 1); rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt, float pad)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(pad, 0); rt.offsetMax = new Vector2(-pad, 0);
    }

    static TextMeshProUGUI UIText(string name, Transform parent, string text, float size, Color color, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text; t.fontSize = size; t.color = color; t.alignment = align;
        t.textWrappingMode = TextWrappingModes.Normal; t.raycastTarget = false;
        return t;
    }
}
#endif

// drop a file called MapPatch.request in the project folder to run "Apply Denni fixes (keep hand edits)"
[InitializeOnLoad]
static class MapPatchTrigger
{
    static MapPatchTrigger() { EditorApplication.update += Poll; }
    static void Poll()
    {
        string req = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "MapPatch.request");
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !System.IO.File.Exists(req)) return;
        System.IO.File.Delete(req);
        MapGameplayBuilder.ApplyOnTop();
    }
}
