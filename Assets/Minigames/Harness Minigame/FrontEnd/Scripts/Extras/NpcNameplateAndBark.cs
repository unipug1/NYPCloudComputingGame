using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// 1. Styles all 3D world-space NPC nameplates ("Name" TextMeshPro + "Backdrop" SpriteRenderer):
//    - Applies our Aseprite pixel nameplate UI (hud_nameplate, 9-sliced cleanly around the text).
//    - Moves the nameplate cleanly DOWN below the NPC's feet so it never covers their face or '!'.
//    - Smoothly fades nameplate opacity down when the player walks close or overlaps it.
// 2. Non-blocking Bark Dialogue system for roaming/ambient NPCs:
//    - Completely replaces DialogueTrigger on roaming NPCs so pressing E NEVER opens the bottom
//      DialogueBox and NEVER freezes player movement.
//    - Uses our crisp bordered pixel bubble (hud_bark_bubble) + non-stretching pointer tail
//      (hud_bark_tail), expands smoothly as the typewriter types out, and plays a soft mini blip SFX.
//    - Actively dodges the Player, Important NPCs, and HUD zones; renders strictly BELOW all HUD UI
//      (sortingOrder = -5) so it NEVER overlaps the Top Bar, Minimap, Quests, or Dialogue.
public class NpcNameplateAndBark : MonoBehaviour
{
    static NpcNameplateAndBark instance;

    struct Plate
    {
        public Transform owner;
        public Transform labelTransform;
        public TextMeshPro tmp;
        public SpriteRenderer bg;
    }
    readonly List<Plate> plates = new List<Plate>();
    readonly List<Transform> importantNpcs = new List<Transform>();
    readonly Dictionary<Transform, string[]> roamerLines = new Dictionary<Transform, string[]>();
    readonly Dictionary<Transform, int> roamerCursor = new Dictionary<Transform, int>();
    Transform player;

    class Bark
    {
        public Transform owner;
        public RectTransform root;
        public RectTransform tailRt;
        public Image bg;
        public TextMeshProUGUI text;
        public string fullText;
        public int shownChars;
        public int visibleTyped;
        public float nextCharAt;
        public float closeAt;
        public bool doneTyping;
        public Vector2 currentPos;
        public bool hasPos;
        public bool tailOnTop;
    }
    readonly Dictionary<Transform, Bark> activeBarks = new Dictionary<Transform, Bark>();
    Canvas barkCanvas;
    Sprite barkSprite;
    Sprite tailSprite;
    TMP_FontAsset pixelFont;
    AudioSource barkAudio;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[NpcNameplateAndBark]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<NpcNameplateAndBark>();
    }

    public static bool IsBarking(Transform npc)
    {
        return instance != null && npc != null && instance.activeBarks.ContainsKey(npc);
    }

    static string CleanNpcDisplayName(string parentObjName, string rawText)
    {
        if (parentObjName == "Station - Wire Game") return "Network Technician";
        if (parentObjName == "Station - File Transfer") return "Archie";
        if (parentObjName == "Station - Harness Game") return "Pixel";
        if (parentObjName == "NPC 1 - Server Admin") return "Ray";
        if (parentObjName == "NPC 2 - AI Assistant") return "BYTE";
        if (parentObjName == "NPC 3 - Mr. Tan") return "Mr. Tan";
        if (parentObjName == "NPC - Lobby Guide") return "Nimbus";

        if (string.IsNullOrEmpty(rawText)) return "";
        int paren = rawText.IndexOf('(');
        if (paren > 0) return rawText.Substring(0, paren).Trim();
        return rawText.Trim();
    }

    void Awake()
    {
        barkAudio = gameObject.AddComponent<AudioSource>();
        barkAudio.playOnAwake = false;
        barkAudio.spatialBlend = 0f;
        AudioMixerRouter.RouteAsSFX(barkAudio);
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void Start() => InitScene();
    void OnSceneLoaded(Scene s, LoadSceneMode m) => InitScene();

    void InitScene()
    {
        plates.Clear();
        importantNpcs.Clear();
        roamerLines.Clear();
        roamerCursor.Clear();
        activeBarks.Clear();
        if (barkCanvas != null) { Destroy(barkCanvas.gameObject); barkCanvas = null; }

        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;
        if (player == null) return;

        pixelFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        barkSprite = Resources.Load<Sprite>("PixelHUD/hud_bark_bubble");
        tailSprite = Resources.Load<Sprite>("PixelHUD/hud_bark_tail");
        var plateSprite = Resources.Load<Sprite>("PixelHUD/hud_nameplate");

        // 1. Style ALL 3D TextMeshPro NPC Nameplates ("Name" + "Backdrop" SpriteRenderer)
        foreach (var tmp in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tmp.name != "Name") continue;
            if (tmp.transform.parent == null) continue;
            if (tmp.GetComponentInParent<TPPadLabel>() != null) continue;
            if (tmp.GetComponentInParent<StoryScreen>() != null) continue;

            Transform parent = tmp.transform.parent;
            bool hasBody = parent.Find("Body") != null;

            // replace minigame titles and bracket roles with clean character names only
            tmp.text = CleanNpcDisplayName(parent.name, tmp.text);

            // Move cleanly DOWN below the NPC's feet (was y=0 right across their face!)
            tmp.transform.localPosition = new Vector3(0f, hasBody ? -0.92f : -0.72f, 0f);

            if (pixelFont != null) tmp.font = pixelFont;
            // Slightly tighten long NPC labels so adjacent characters (e.g. Ray & BYTE) never collide
            if (tmp.text.Length > 16) tmp.fontSize = Mathf.Min(tmp.fontSize, 2.75f);
            tmp.color = new Color32(251, 246, 233, 255);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.ForceMeshUpdate();

            var mr = tmp.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 141;

            // Replace plain dark box Backdrop with our 9-sliced Aseprite pixel nameplate!
            SpriteRenderer bgSr = null;
            var bd = tmp.transform.Find("Backdrop");
            if (bd == null)
            {
                var bdGo = new GameObject("Backdrop");
                bdGo.transform.SetParent(tmp.transform, false);
                bgSr = bdGo.AddComponent<SpriteRenderer>();
                bd = bdGo.transform;
            }
            else
            {
                bgSr = bd.GetComponent<SpriteRenderer>();
            }

            if (bgSr != null && plateSprite != null)
            {
                bgSr.sprite = plateSprite;
                bgSr.drawMode = SpriteDrawMode.Sliced;
                bgSr.color = Color.white;
                bgSr.sortingOrder = 140;
                bd.localPosition = new Vector3(0f, 0f, 0.02f);
                bd.localScale = Vector3.one;

                Vector2 pref = tmp.GetPreferredValues(tmp.text);
                float padW = Mathf.Max(1.65f, pref.x + 1.05f);
                float padH = Mathf.Max(0.54f, pref.y + 0.26f);
                bgSr.size = new Vector2(padW, padH);
            }

            plates.Add(new Plate { owner = parent, labelTransform = tmp.transform, tmp = tmp, bg = bgSr });
        }

        // 1b. Resolve any overlapping NPC nameplates (e.g. Ray & BYTE standing side-by-side) cleanly!
        for (int pass = 0; pass < 3; pass++)
        {
            for (int i = 0; i < plates.Count; i++)
            {
                var a = plates[i];
                if (a.labelTransform == null || a.bg == null) continue;
                for (int j = i + 1; j < plates.Count; j++)
                {
                    var b = plates[j];
                    if (b.labelTransform == null || b.bg == null) continue;
                    Vector3 pa = a.labelTransform.position;
                    Vector3 pb = b.labelTransform.position;
                    float reqX = (a.bg.size.x + b.bg.size.x) * 0.5f + 0.26f;
                    float reqY = (a.bg.size.y + b.bg.size.y) * 0.5f + 0.14f;
                    float dx = pb.x - pa.x;
                    float dy = pb.y - pa.y;
                    if (Mathf.Abs(dx) < reqX && Mathf.Abs(dy) < reqY)
                    {
                        float push = (reqX - Mathf.Abs(dx)) * 0.5f;
                        float dir = dx >= 0f ? 1f : -1f;
                        // Push apart horizontally up to 1.05 units; if still overlapping, stagger the right one slightly lower
                        float shift = Mathf.Min(push, 0.95f);
                        a.labelTransform.position = pa + new Vector3(-dir * shift, 0f, 0f);
                        b.labelTransform.position = pb + new Vector3(dir * shift, 0f, 0f);
                        if (push > 0.95f)
                        {
                            b.labelTransform.position += new Vector3(0f, -reqY * 0.92f, 0f);
                        }
                    }
                }
            }
        }

        // 2. Collect Important NPCs so bark bubbles NEVER block them!
        foreach (var inter in FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (inter.GetComponent<NpcRoamer>() != null) continue;
            if (inter.GetComponent<MinigameLauncher>() != null ||
                inter.GetComponent<QuestNpcState>() != null ||
                inter.transform.Find("Body") != null)
            {
                importantNpcs.Add(inter.transform);
            }
        }

        // 3. Wire Roaming NPCs to Bark Dialogue ONLY (disable DialogueTrigger so OG dialogue NEVER opens!)
        var linesField = typeof(DialogueTrigger).GetField("dialogueLines", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var roamer in FindObjectsByType<NpcRoamer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var inter = roamer.GetComponent<Interactable>();
            var trig = roamer.GetComponent<DialogueTrigger>();
            if (inter == null || trig == null) continue;
            if (roamer.GetComponent<MinigameLauncher>() != null || roamer.GetComponent<QuestNpcState>() != null) continue;

            // Harvest this visitor's own fun-fact sentences before decoupling DialogueTrigger
            var harvested = new List<string>();
            if (linesField != null)
            {
                var list = linesField.GetValue(trig) as List<DialogueLine>;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        string s = list[i] != null ? list[i].sentence : null;
                        if (string.IsNullOrWhiteSpace(s)) continue;
                        // Skip generic opener if there are actual fun facts after it
                        if (i == 0 && list.Count > 1 && (s.StartsWith("Hi") || s.StartsWith("Hey") || s.StartsWith("Hello") || s.StartsWith("Oh, hi")))
                            continue;
                        harvested.Add(s.Trim());
                    }
                }
            }
            if (harvested.Count == 0 && OHContent.Facts != null && OHContent.Facts.Length > 0)
                harvested.Add(OHContent.Facts[Mathf.Abs(roamer.GetInstanceID()) % OHContent.Facts.Length]);
            if (harvested.Count == 0)
                harvested.Add("Welcome to NYP Open House! Check out the Cloud Computing booths!");

            var npcT = roamer.transform;
            roamerLines[npcT] = harvested.ToArray();
            roamerCursor[npcT] = 0;

            // Decouple DialogueTrigger COMPLETELY so pressing E never opens the bottom DialogueBox!
            inter.ClearDialogueTrigger();
            trig.enabled = false;

            inter.OnInteract.RemoveAllListeners();
            inter.OnInteract.AddListener(() => TriggerRoamerBark(npcT));
        }
    }

    void TriggerRoamerBark(Transform npc)
    {
        if (npc == null) return;
        string line = "Welcome to NYP Open House!";
        if (roamerLines.TryGetValue(npc, out var arr) && arr != null && arr.Length > 0)
        {
            int idx = roamerCursor.TryGetValue(npc, out var cur) ? cur : 0;
            line = arr[idx % arr.Length];
            roamerCursor[npc] = (idx + 1) % arr.Length;
        }
        ShowBark(npc, line);
    }

    void EnsureBarkCanvas()
    {
        if (barkCanvas != null) return;
        var go = new GameObject("[BarkCanvas]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        barkCanvas = go.GetComponent<Canvas>();
        barkCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        // Strictly BELOW Minimap (0), GameHUDCanvas (10), Gameplay UI (50), Map (345), Pause (500)!
        barkCanvas.sortingOrder = -5;
        var sc = go.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 0.5f;
    }

    public void ShowBark(Transform npc, string line)
    {
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;
        if (npc == null || string.IsNullOrEmpty(line)) return;
        EnsureBarkCanvas();

        if (activeBarks.TryGetValue(npc, out var existing) && existing.root != null)
        {
            Destroy(existing.root.gameObject);
            activeBarks.Remove(npc);
        }

        var go = new GameObject("Bark_" + npc.name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(barkCanvas.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(120f, 68f);

        var img = go.GetComponent<Image>();
        if (barkSprite != null)
        {
            img.sprite = barkSprite;
            img.type = Image.Type.Sliced;
            // Sprite is 16 PPU vs Canvas 100 RPU (6.25x); 1.6f multiplier => crisp 4px-per-art-px (12px total border)!
            img.pixelsPerUnitMultiplier = 1.6f;
            img.color = Color.white;
        }
        else
        {
            img.color = new Color32(251, 246, 233, 255);
        }
        img.raycastTarget = false;

        // Separate crisp pixel speech tail (never stretches with the 9-sliced bubble!)
        RectTransform tailRt = null;
        if (tailSprite != null)
        {
            var tgo = new GameObject("Tail", typeof(RectTransform), typeof(Image));
            tgo.transform.SetParent(rt, false);
            tailRt = tgo.GetComponent<RectTransform>();
            tailRt.anchorMin = tailRt.anchorMax = new Vector2(0.5f, 0f);
            tailRt.pivot = new Vector2(0.5f, 1f);
            tailRt.sizeDelta = new Vector2(24f, 16f);
            tailRt.anchoredPosition = new Vector2(0f, 4f);
            var timg = tgo.GetComponent<Image>();
            timg.sprite = tailSprite;
            timg.color = Color.white;
            timg.raycastTarget = false;
        }

        var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        txtGo.transform.SetParent(rt, false);
        var trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
        // Generous uniform padding strictly inside the pure Cream interior!
        trt.offsetMin = new Vector2(28f, 22f);
        trt.offsetMax = new Vector2(-28f, -22f);

        var tmp = txtGo.GetComponent<TextMeshProUGUI>();
        if (pixelFont != null) tmp.font = pixelFont;
        tmp.fontSize = 24;
        tmp.color = new Color32(11, 15, 28, 255);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        tmp.text = "";

        activeBarks[npc] = new Bark
        {
            owner = npc,
            root = rt,
            tailRt = tailRt,
            bg = img,
            text = tmp,
            fullText = line,
            shownChars = 0,
            visibleTyped = 0,
            nextCharAt = Time.time,
            closeAt = Time.time + 7.5f,
            doneTyping = false,
            hasPos = false,
            tailOnTop = false
        };
    }

    void PlaySoftBarkBlip()
    {
        if (barkAudio == null || AudioListener.volume < 0.01f) return;
        var ga = GameAudio.Instance;
        if (ga == null || ga.dialogueBlip == null) return;
        barkAudio.pitch = Random.Range(1.22f, 1.42f);
        barkAudio.PlayOneShot(ga.dialogueBlip, ga.sfxVolume * 0.16f);
    }

    Vector2 WorldToCanvas(Vector3 worldPos)
    {
        Vector3 sp = Camera.main.WorldToScreenPoint(worldPos);
        float sx = (sp.x / Mathf.Max(1f, (float)Screen.width) - 0.5f) * 1920f;
        float sy = (sp.y / Mathf.Max(1f, (float)Screen.height) - 0.5f) * 1080f;
        return new Vector2(sx, sy);
    }

    float OverlapArea(Rect a, Rect b)
    {
        float x1 = Mathf.Max(a.xMin, b.xMin);
        float x2 = Mathf.Min(a.xMax, b.xMax);
        float y1 = Mathf.Max(a.yMin, b.yMin);
        float y2 = Mathf.Min(a.yMax, b.yMax);
        if (x2 <= x1 || y2 <= y1) return 0f;
        return (x2 - x1) * (y2 - y1);
    }

    void LateUpdate()
    {
        if (player == null) return;

        bool dialogueOpenNow = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;

        // hide npc nameplates during conversations and fade them down when player walks close
        for (int i = plates.Count - 1; i >= 0; i--)
        {
            var pl = plates[i];
            if (pl.owner == null || pl.tmp == null) { plates.RemoveAt(i); continue; }
            if (pl.labelTransform != null && pl.labelTransform.gameObject.activeSelf == dialogueOpenNow)
                pl.labelTransform.gameObject.SetActive(!dialogueOpenNow);
            if (dialogueOpenNow) continue;

            float distBody = Vector2.Distance(player.position, pl.owner.position);
            float distPlate = pl.labelTransform != null ? Vector2.Distance(player.position, pl.labelTransform.position) : distBody;
            float d = Mathf.Min(distBody, distPlate);
            float targetA = d < 1.9f ? 0.22f : (d < 7.5f ? 0.95f : 0.55f);

            var tc = pl.tmp.color;
            tc.a = Mathf.MoveTowards(tc.a, targetA, Time.deltaTime * 4.5f);
            pl.tmp.color = tc;

            if (pl.bg != null)
            {
                var bc = pl.bg.color;
                bc.a = tc.a;
                pl.bg.color = bc;
            }
        }

        // 2. Hide bark canvas during full-screen overlays / normal dialogue / map / popups
        if (barkCanvas != null)
        {
            bool homeOpen = FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy;
            bool dialogueOpen = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
            bool hideBarks = homeOpen || dialogueOpen || PauseMenu.MapOpen || OHPopup.IsOpen;
            if (barkCanvas.gameObject.activeSelf == hideBarks)
                barkCanvas.gameObject.SetActive(!hideBarks);
            if (hideBarks) return;
        }

        // 3. Update expanding Bark bubbles + soft typewriter SFX + smart obstacle/NPC/HUD dodging
        if (activeBarks.Count == 0 || Camera.main == null) return;

        // Precompute screen-space protected boxes for Player & Important NPCs
        Vector2 playerCanvas = WorldToCanvas(player.position + new Vector3(0f, 0.3f, 0f));
        Rect playerBox = new Rect(playerCanvas.x - 62f, playerCanvas.y - 72f, 124f, 144f);

        // HUD keep-out regions (Top bar, Right minimap, Left quest tab)
        Rect topHudBox = new Rect(-960f, 415f, 1920f, 140f);
        Rect minimapHudBox = new Rect(540f, 100f, 440f, 360f);
        Rect questTabBox = new Rect(-960f, -60f, 110f, 300f);

        var toRemove = new List<Transform>();
        foreach (var kv in activeBarks)
        {
            var b = kv.Value;
            if (b.owner == null || b.root == null || Time.time >= b.closeAt ||
                Vector2.Distance(player.position, b.owner.position) > 10.5f)
            {
                toRemove.Add(kv.Key);
                continue;
            }

            // Typewriter expansion + soft mini blip SFX
            if (!b.doneTyping && Time.time >= b.nextCharAt)
            {
                b.shownChars = Mathf.Min(b.fullText.Length, b.shownChars + 1);
                char c = b.fullText[b.shownChars - 1];
                b.text.text = b.fullText.Substring(0, b.shownChars);
                b.nextCharAt = Time.time + (c == '.' || c == ',' || c == '!' || c == '?' ? 0.065f : 0.024f);

                if (!char.IsWhiteSpace(c))
                {
                    b.visibleTyped++;
                    if (b.visibleTyped % 2 == 1) PlaySoftBarkBlip();
                }

                if (b.shownChars >= b.fullText.Length)
                {
                    b.doneTyping = true;
                    b.closeAt = Time.time + 3.6f;
                }
            }

            // Smoothly size bubble around current typed text with comfortable margins
            Vector2 pref = b.text.GetPreferredValues(b.text.text, 340f, 200f);
            Vector2 targetSize = new Vector2(
                Mathf.Clamp(pref.x + 70f, 136f, 420f),
                Mathf.Clamp(pref.y + 54f, 76f, 224f));
            b.root.sizeDelta = Vector2.Lerp(b.root.sizeDelta, targetSize, 1f - Mathf.Exp(-14f * Time.deltaTime));

            // Evaluate candidate positions around the speaking NPC so it NEVER blocks Player, Important NPCs, or HUD!
            Vector2 npcCanvas = WorldToCanvas(b.owner.position + new Vector3(0f, 0.35f, 0f));
            float bw = b.root.sizeDelta.x;
            float bh = b.root.sizeDelta.y;
            float halfH = bh * 0.5f;
            float halfW = bw * 0.5f;

            Vector2[] candidates = new Vector2[]
            {
                new Vector2(npcCanvas.x,              npcCanvas.y + 82f + halfH),       // 0: Above-Center (preferred)
                new Vector2(npcCanvas.x + 115f,       npcCanvas.y + 72f + halfH),       // 1: Above-Right
                new Vector2(npcCanvas.x - 115f,       npcCanvas.y + 72f + halfH),       // 2: Above-Left
                new Vector2(npcCanvas.x,              npcCanvas.y - 86f - halfH),       // 3: Below-Center (flips tail!)
                new Vector2(npcCanvas.x + halfW + 78f, npcCanvas.y + 18f),              // 4: Side-Right
                new Vector2(npcCanvas.x - halfW - 78f, npcCanvas.y + 18f),              // 5: Side-Left
            };

            int bestIdx = 0;
            float bestCost = float.MaxValue;
            Vector2 bestPos = candidates[0];

            for (int ci = 0; ci < candidates.Length; ci++)
            {
                Vector2 cp = candidates[ci];
                cp.x = Mathf.Clamp(cp.x, -920f + halfW, 920f - halfW);
                cp.y = Mathf.Clamp(cp.y, -500f + halfH, 405f - halfH);

                Rect candRect = new Rect(cp.x - halfW, cp.y - halfH, bw, bh);
                float cost = ci * 180f; // slight preference for Above-Center when clear

                // Strong penalty for covering Player (so player NEVER walks underneath it!)
                cost += OverlapArea(candRect, playerBox) * 8.0f;

                // Strong penalty for covering any Important NPC
                for (int ni = 0; ni < importantNpcs.Count; ni++)
                {
                    var imp = importantNpcs[ni];
                    if (imp == null || !imp.gameObject.activeInHierarchy) continue;
                    if (Vector2.Distance(imp.position, b.owner.position) > 9f) continue;
                    Vector2 ic = WorldToCanvas(imp.position + new Vector3(0f, 0.35f, 0f));
                    Rect impBox = new Rect(ic.x - 58f, ic.y - 70f, 116f, 140f);
                    cost += OverlapArea(candRect, impBox) * 7.0f;
                }

                // Strong penalty for overlapping HUD areas
                cost += OverlapArea(candRect, topHudBox) * 10.0f;
                cost += OverlapArea(candRect, minimapHudBox) * 10.0f;
                cost += OverlapArea(candRect, questTabBox) * 6.0f;

                if (cost < bestCost)
                {
                    bestCost = cost;
                    bestIdx = ci;
                    bestPos = cp;
                }
            }

            if (!b.hasPos) { b.currentPos = bestPos; b.hasPos = true; }
            else b.currentPos = Vector2.Lerp(b.currentPos, bestPos, 1f - Mathf.Exp(-10f * Time.deltaTime));
            b.root.anchoredPosition = b.currentPos;

            // Orient & slide tail neatly toward the speaking NPC!
            if (b.tailRt != null)
            {
                bool below = bestIdx == 3 || b.currentPos.y < npcCanvas.y - 10f;
                if (below != b.tailOnTop)
                {
                    b.tailOnTop = below;
                    if (below)
                    {
                        b.tailRt.anchorMin = b.tailRt.anchorMax = new Vector2(0.5f, 1f);
                        b.tailRt.pivot = new Vector2(0.5f, 1f);
                        b.tailRt.localRotation = Quaternion.Euler(0f, 0f, 180f);
                    }
                    else
                    {
                        b.tailRt.anchorMin = b.tailRt.anchorMax = new Vector2(0.5f, 0f);
                        b.tailRt.pivot = new Vector2(0.5f, 1f);
                        b.tailRt.localRotation = Quaternion.identity;
                    }
                }
                float tx = Mathf.Clamp(npcCanvas.x - b.currentPos.x, -halfW + 32f, halfW - 32f);
                b.tailRt.anchoredPosition = new Vector2(tx, below ? -6f : 6f);
            }
        }

        foreach (var k in toRemove)
        {
            if (activeBarks[k].root != null) Destroy(activeBarks[k].root.gameObject);
            activeBarks.Remove(k);
        }
    }
}
