#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using TMPro;

// builds the revamped pixel art harness minigame scene and clones the shared dialogue manager
public static class HarnessUIBuilder
{
    const string SCENE = "Assets/Scenes/Harness_Minigame.unity";
    const string MAIN_SCENE = "Assets/Scenes/newmap.unity";
    const string OLD_PREFIX = "OLD ";

    static readonly Color Navy = Hex("#141B2E");
    static readonly Color Cream = Hex("#FBF6E9");
    static readonly Color Ink = Hex("#1A2238");
    static readonly Color Amber = Hex("#F5C04A");
    static readonly Color Emerald = Hex("#3DDC97");
    static readonly Color Red = Hex("#E8505B");
    static readonly Color Cyan = Hex("#7AD0FF");
    static readonly Color Muted = Hex("#AEB8DA");

    static TMP_FontAsset headFont;
    static TMP_FontAsset bodyFont;

    [MenuItem("Tools/Harness/1. Fix Import Settings")]
    public static void FixImportSettings()
    {
        string folder = "Assets/Resources/HarnessUI";
        if (!AssetDatabase.IsValidFolder(folder)) return;

        int changed = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.spritePixelsPerUnit = 16;

            // configure crisp 9 slice borders matching our aseprite sprite frames
            string fn = System.IO.Path.GetFileNameWithoutExtension(path);
            if (fn == "harness_browser_frame") ti.spriteBorder = new Vector4(12, 10, 12, 16);
            else if (fn == "harness_phone_bezel") ti.spriteBorder = new Vector4(8, 14, 8, 14);
            else if (fn == "harness_panel_dark") ti.spriteBorder = new Vector4(10, 10, 10, 10);
            else if (fn.StartsWith("harness_card_")) ti.spriteBorder = new Vector4(8, 8, 8, 8);
            else if (fn.StartsWith("harness_btn_") || fn == "harness_pill_header") ti.spriteBorder = new Vector4(8, 6, 8, 6);

            ti.SaveAndReimport();
            changed++;
        }
        Debug.Log("[Harness] Imported " + changed + " custom HarnessUI pixel sprites.");
    }

    [MenuItem("Tools/Harness/Rebuild Harness scene (all buttons wired)")]
    public static void RebuildScene()
    {
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
        EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        FixImportSettings();

        string url = null;
        foreach (var old in Object.FindObjectsByType<HarnessMinigame>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!string.IsNullOrEmpty(old.websiteUrl) && !old.websiteUrl.Contains("your-friends-site")) url = old.websiteUrl;
            var top = old.transform.root.gameObject;
            if (top.name == "HarnessCanvas") { Object.DestroyImmediate(top); continue; }
            if (!top.name.StartsWith(OLD_PREFIX)) top.name = OLD_PREFIX + top.name + " (safe to delete)";
            top.SetActive(false);
        }

        // remove any previous dialogue canvas or manager before cloning a fresh copy from newmap
        var oldDlg = GameObject.Find("DialogueCanvas");
        if (oldDlg != null) Object.DestroyImmediate(oldDlg);
        foreach (var oldDm in Object.FindObjectsByType<DialogueManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Object.DestroyImmediate(oldDm.gameObject);

        var hm = Build();
        if (url != null) hm.websiteUrl = url;
        var scene = EditorSceneManager.GetActiveScene();
        CloneOriginalDialogueFromMainScene(scene);
        EditorUtility.SetDirty(hm);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = hm.gameObject;
        Debug.Log("[Harness] Revamped Harness scene rebuilt and saved with original DialogueManager.");
    }

    // clones the exact original dialoguemanager and ui root from newmap and remaps all ui references
    static void CloneOriginalDialogueFromMainScene(Scene targetScene)
    {
        Scene mainScene = EditorSceneManager.OpenScene(MAIN_SCENE, OpenSceneMode.Additive);
        try
        {
            DialogueManager srcDm = null;
            foreach (var root in mainScene.GetRootGameObjects())
            {
                srcDm = root.GetComponentInChildren<DialogueManager>(true);
                if (srcDm != null) break;
            }
            if (srcDm == null)
            {
                Debug.LogWarning("[Harness] Could not find DialogueManager in newmap.unity.");
                return;
            }

            var srcSo = new SerializedObject(srcDm);
            var srcCinComp = srcSo.FindProperty("cinematicRootRect").objectReferenceValue as Component;
            if (srcCinComp == null) return;
            Transform srcUiRoot = srcCinComp.transform;

            var dlgCanvasGo = new GameObject("DialogueCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            SceneManager.MoveGameObjectToScene(dlgCanvasGo, targetScene);
            var c = dlgCanvasGo.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = 50;
            var sc = dlgCanvasGo.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920f, 1080f);
            sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            sc.matchWidthOrHeight = 0.5f;

            var clonedUiGo = Object.Instantiate(srcUiRoot.gameObject, dlgCanvasGo.transform, false);
            clonedUiGo.name = srcUiRoot.name;

            var clonedDmGo = Object.Instantiate(srcDm.gameObject);
            clonedDmGo.name = "DialogueManager";
            SceneManager.MoveGameObjectToScene(clonedDmGo, targetScene);
            var clonedDm = clonedDmGo.GetComponent<DialogueManager>();

            var dstSo = new SerializedObject(clonedDm);
            var iter = dstSo.GetIterator();
            bool enter = true;
            while (iter.NextVisible(enter))
            {
                enter = false;
                if (iter.propertyType != SerializedPropertyType.ObjectReference) continue;
                var val = iter.objectReferenceValue;
                if (val == null) continue;

                Transform srcT = null;
                if (val is GameObject go) srcT = go.transform;
                else if (val is Component comp) srcT = comp.transform;
                if (srcT == null) continue;

                if (srcT == srcUiRoot || srcT.IsChildOf(srcUiRoot))
                {
                    string rel = GetRelativePath(srcUiRoot, srcT);
                    Transform mapped = string.IsNullOrEmpty(rel) ? clonedUiGo.transform : clonedUiGo.transform.Find(rel);
                    if (mapped != null)
                    {
                        if (val is GameObject) iter.objectReferenceValue = mapped.gameObject;
                        else iter.objectReferenceValue = mapped.GetComponent(val.GetType());
                    }
                }
            }
            var hudProp = dstSo.FindProperty("hudElementsToHide");
            if (hudProp != null) hudProp.ClearArray();
            dstSo.ApplyModifiedPropertiesWithoutUndo();
        }
        finally
        {
            EditorSceneManager.CloseScene(mainScene, true);
        }
    }

    static string GetRelativePath(Transform root, Transform target)
    {
        if (root == target) return "";
        var parts = new System.Collections.Generic.List<string>();
        Transform cur = target;
        while (cur != null && cur != root)
        {
            parts.Add(cur.name);
            cur = cur.parent;
        }
        parts.Reverse();
        return string.Join("/", parts);
    }

    [MenuItem("Tools/Harness/2. Build Minigame UI (into open scene)")]
    public static void BuildMenu() { Build(); }

    public static HarnessMinigame Build()
    {
        headFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        bodyFont = Resources.Load<TMP_FontAsset>("PixelSkin/PixelifySans SDF");
        if (bodyFont == null) bodyFont = headFont;

        var sprBrowser = Resources.Load<Sprite>("HarnessUI/harness_browser_frame");
        var sprBadge503 = Resources.Load<Sprite>("HarnessUI/harness_503_badge");
        var sprCardNorm = Resources.Load<Sprite>("HarnessUI/harness_card_normal");
        var sprPhoneBezel = Resources.Load<Sprite>("HarnessUI/harness_phone_bezel");
        var sprPanelDark = Resources.Load<Sprite>("HarnessUI/harness_panel_dark");
        var sprPill = Resources.Load<Sprite>("HarnessUI/harness_pill_header");
        var sprBtnAmber = Resources.Load<Sprite>("HarnessUI/harness_btn_amber");
        var sprBtnEm = Resources.Load<Sprite>("HarnessUI/harness_btn_emerald");
        var sprBtnBlue = Resources.Load<Sprite>("HarnessUI/harness_btn_blue");
        var sprBgTile = Resources.Load<Sprite>("PixelSkin/ft_bg_tile");
        var sprScreenEmpty = Resources.Load<Sprite>("Harness/Phone/screen_empty");

        var canvasGO = new GameObject("HarnessCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 0;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem));
            var t = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (t != null) es.AddComponent(t); else es.AddComponent<StandaloneInputModule>();
        }

        // open blueprint tiled grid matching vpc firewall and the pixel theme
        var bgGo = new GameObject("TiledBg", typeof(RectTransform), typeof(RawImage));
        bgGo.transform.SetParent(canvasGO.transform, false);
        var bgRt = (RectTransform)bgGo.transform;
        Fill(bgRt, 0, 0, 0, 0);
        var bgRaw = bgGo.GetComponent<RawImage>();
        if (sprBgTile != null && sprBgTile.texture != null)
        {
            sprBgTile.texture.wrapMode = TextureWrapMode.Repeat;
            bgRaw.texture = sprBgTile.texture;
            bgRaw.uvRect = new Rect(0, 0, 22, 13);
            bgRaw.color = new Color32(185, 200, 235, 255);
        }
        else bgRaw.color = Navy;
        bgRaw.raycastTarget = false;

        var rootRT = Rect("HarnessMinigame", canvasGO.transform, 0, 0, 1920, 1080);
        rootRT.anchorMin = rootRT.anchorMax = new Vector2(0.5f, 0.5f);
        rootRT.pivot = new Vector2(0.5f, 0.5f);
        rootRT.anchoredPosition = Vector2.zero;
        var hm = rootRT.gameObject.AddComponent<HarnessMinigame>();
        hm.startHidden = false;
        hm.questName = "Harness Game";

        // ===================== 1. STORY SCREEN (503 BROWSER + PIXEL DIALOGUE) =====================
        var story = EmptyPanel("StoryPanel", rootRT);
        var browser = SlicedBox("BrowserWindow", story, sprBrowser, 260, 170, 1400, 620, Color.white);
        hm.storyBrowserRect = browser;

        Txt("UrlText", browser, 435, 32, 760, 44, 24, Muted, "openhouse.nyp.edu.sg/sit-booth", bodyFont, TextAlignmentOptions.Left);

        var badgeGo = new GameObject("Badge503", typeof(RectTransform), typeof(Image));
        badgeGo.transform.SetParent(browser, false);
        var badgeRt = (RectTransform)badgeGo.transform;
        badgeRt.anchorMin = badgeRt.anchorMax = new Vector2(0.5f, 1f);
        badgeRt.pivot = new Vector2(0.5f, 1f);
        badgeRt.anchoredPosition = new Vector2(0f, -150f);
        badgeRt.sizeDelta = new Vector2(168f, 126f);
        var badgeImg = badgeGo.GetComponent<Image>();
        badgeImg.sprite = sprBadge503;
        badgeImg.preserveAspect = true;
        badgeImg.raycastTarget = false;
        hm.storyBadgeRect = badgeRt;

        Txt("Code503", browser, 100, 290, 1200, 100, 74, Red, "503", headFont, TextAlignmentOptions.Center);
        Txt("Title503", browser, 100, 405, 1200, 56, 36, Ink, "Service Unavailable", headFont, TextAlignmentOptions.Center);
        Txt("Sub503", browser, 140, 476, 1120, 96, 30, Hex("#4A5578"),
            "Traffic Storm overloaded the NYP Open House booth page right before doors open!", bodyFont, TextAlignmentOptions.Center);

        var fixBtn = PixelBtn("Btn_LetsFixIt", story, sprBtnAmber, 710, 845, 500, 92, "LET'S FIX IT  >", 30, Ink, headFont, hm.GoToBuilder);
        hm.storyFixButtonRect = fixBtn.GetComponent<RectTransform>();

        // ===================== 2. BUILDER SCREEN (NO STATIC BOTTOM RIGHT BOX) =====================
        var builder = EmptyPanel("BuilderPanel", rootRT);
        var buildBox = SlicedBox("BuilderBoard", builder, sprPanelDark, 64, 142, 1210, 880, Color.white);
        Txt("BuilderTitle", buildBox, 40, 24, 1130, 52, 28, Amber, "AI WEBSITE BUILDER  -  HARNESS", headFont, TextAlignmentOptions.Center);

        // row 1 role
        var pRole = SlicedBox("PillRole", buildBox, sprPill, 38, 92, 470, 52, Color.white);
        Txt("Lbl", pRole, 18, 8, 434, 36, 22, Cream, "1. ROLE: who should the AI be?", bodyFont, TextAlignmentOptions.Left);
        string[] roleLabels =
        {
            "Web designer for NYP Open House.\nShort, friendly text.",
            "A dramatic poet",
            "No role (blank)"
        };
        float[] roleX = { 38, 422, 806 };
        hm.roleCards = MakeTextCardRow(buildBox, "Role", sprCardNorm, roleX, 156, 364, 152, roleLabels, hm.SelectRole);

        // row 2 brief (shuffled visual order so correct index 0 sits in middle)
        var pBrief = SlicedBox("PillBrief", buildBox, sprPill, 38, 330, 490, 52, Color.white);
        Txt("Lbl", pBrief, 18, 8, 454, 36, 22, Cream, "2. BRIEF: what should it make?", bodyFont, TextAlignmentOptions.Left);
        string[] briefLabels =
        {
            "Cloud Club booth page:\nLevel 3, 10am-4pm,\na Find Us button",
            "\"Make a website\"",
            "\"Make an online shop\""
        };
        float[] briefX = { 422, 38, 806 };
        hm.briefCards = MakeTextCardRow(buildBox, "Brief", sprCardNorm, briefX, 394, 364, 152, briefLabels, hm.SelectBrief);

        // row 3 rules (shuffled visual order so correct index 0 sits on right)
        var pRules = SlicedBox("PillRules", buildBox, sprPill, 38, 568, 470, 52, Color.white);
        Txt("Lbl", pRules, 18, 8, 434, 36, 22, Cream, "3. RULES: style and limits", bodyFont, TextAlignmentOptions.Left);
        string[] rulesLabels =
        {
            "Phone-friendly, NYP blue,\nbig headline, one button",
            "No rules",
            "\"As flashy as possible\""
        };
        float[] rulesX = { 806, 38, 422 };
        hm.rulesCards = MakeTextCardRow(buildBox, "Rules", sprCardNorm, rulesX, 632, 364, 152, rulesLabels, hm.SelectRules);

        hm.generateButton = PixelBtn("Btn_Generate", buildBox, sprBtnAmber, 38, 798, 1132, 66, "GENERATE PREVIEW", 26, Ink, headFont, hm.Generate).gameObject;
        hm.builderContinueButton = PixelBtn("Btn_ContinueWide", buildBox, sprBtnEm, 38, 798, 1132, 66, "CONTINUE  >", 26, Ink, headFont, hm.GoToRecap).gameObject;
        hm.builderContinueButton.SetActive(false);

        // right side phone preview with pixel bezel and checklist below (zero static pixel box)
        var phoneHost = Rect("PhoneHost", builder, 1364, 152, 430, 690);
        hm.phoneFrameRect = phoneHost;
        var screenGo = new GameObject("PhoneScreen", typeof(RectTransform), typeof(Image));
        screenGo.transform.SetParent(phoneHost, false);
        var sRt = (RectTransform)screenGo.transform;
        sRt.anchorMin = Vector2.zero; sRt.anchorMax = Vector2.one;
        sRt.offsetMin = new Vector2(38f, 82f); sRt.offsetMax = new Vector2(-38f, -72f);
        hm.phoneScreen = screenGo.GetComponent<Image>();
        hm.phoneScreen.sprite = sprScreenEmpty;
        hm.phoneScreen.preserveAspect = false;
        hm.phoneScreen.raycastTarget = false;

        var bezelGo = new GameObject("PhoneBezel", typeof(RectTransform), typeof(Image));
        bezelGo.transform.SetParent(phoneHost, false);
        Fill((RectTransform)bezelGo.transform, 0, 0, 0, 0);
        var bezelImg = bezelGo.GetComponent<Image>();
        bezelImg.sprite = sprPhoneBezel;
        bezelImg.type = Image.Type.Sliced;
        bezelImg.raycastTarget = false;

        Txt("PhoneCaption", builder, 1344, 854, 470, 36, 22, Muted, "Visitor's phone preview", bodyFont, TextAlignmentOptions.Center);
        var checkBox = SlicedBox("ChecklistBox", builder, sprPanelDark, 1324, 896, 510, 126, Color.white);
        hm.checklistText = Txt("Checklist", checkBox, 24, 16, 462, 96, 24, Cream, "", bodyFont, TextAlignmentOptions.Left);

        // ===================== 3. RECAP SCREEN =====================
        var recap = EmptyPanel("RecapPanel", rootRT);
        var recapBox = SlicedBox("RecapBoard", recap, sprPanelDark, 180, 175, 1560, 720, Color.white);
        Txt("RecapTitle", recapBox, 60, 44, 1440, 64, 34, Amber, "YOU JUST BUILT AN AI HARNESS!", headFont, TextAlignmentOptions.Center);
        Txt("RecapSub", recapBox, 100, 118, 1360, 60, 28, Muted, "A good harness gives the AI three clear ingredients:", bodyFont, TextAlignmentOptions.Center);

        MakeRecapCard(recapBox, sprCardNorm, 70, 210, 440, 340, "1. ROLE", "Who the AI should act like\n(e.g. friendly NYP designer).", Cyan);
        MakeRecapCard(recapBox, sprCardNorm, 560, 210, 440, 340, "2. BRIEF", "Exact facts & goal\n(booth time, location, button).", Amber);
        MakeRecapCard(recapBox, sprCardNorm, 1050, 210, 440, 340, "3. RULES", "Style & constraints\n(phone-friendly, NYP blue).", Emerald);

        PixelBtn("Btn_RecapContinue", recapBox, sprBtnEm, 560, 596, 440, 82, "QUICK CHECK  >", 26, Ink, headFont, hm.GoToQuiz);

        // ===================== 4. QUIZ SCREEN =====================
        var quiz = EmptyPanel("QuizPanel", rootRT);
        var quizBox = SlicedBox("QuizBoard", quiz, sprPanelDark, 210, 165, 1500, 790, Color.white);
        Txt("QuizTag", quizBox, 60, 38, 1380, 44, 24, Cyan, "QUICK CHECK", headFont, TextAlignmentOptions.Center);
        Txt("QuizQuestion", quizBox, 90, 96, 1320, 100, 30, Cream,
            "When we picked \"A dramatic poet\" as the Role, the booth page came out poetic and confusing. Why?", bodyFont, TextAlignmentOptions.Center);

        string[] quizOpts =
        {
            "A.  The AI glitched out because of the Traffic Storm.",
            "B.  The AI worked fine \u2014 it just followed the Role instructions we gave it.",
            "C.  The phone screen was too small to render normal words."
        };
        hm.answerCards = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var cBtn = MakeSingleTextCard(quizBox, "Answer_" + "ABC"[i], sprCardNorm, 120, 224 + i * 136, 1260, 114, quizOpts[i], 27, TextAlignmentOptions.Left);
            UnityEventTools.AddIntPersistentListener(cBtn.onClick, hm.Answer, i);
            hm.answerCards[i] = cBtn.image;
        }
        hm.explanationText = Txt("Explanation", quizBox, 120, 646, 940, 112, 24, Cream, "", bodyFont, TextAlignmentOptions.Left);
        hm.quizContinueButton = PixelBtn("Btn_QuizContinue", quizBox, sprBtnEm, 1080, 660, 300, 84, "YOUR TURN  >", 22, Ink, headFont, hm.GoToYourTurn).gameObject;
        hm.quizContinueButton.SetActive(false);

        // ===================== 5. YOUR TURN SCREEN =====================
        var yt = EmptyPanel("YourTurnPanel", rootRT);
        var ytLeft = SlicedBox("YourTurnLeft", yt, sprPanelDark, 64, 146, 1090, 870, Color.white);
        Txt("YTTitle", ytLeft, 36, 22, 1018, 46, 26, Amber, "YOUR TURN  -  DESIGN YOUR OWN HARNESS", headFont, TextAlignmentOptions.Left);

        Txt("T1", ytLeft, 36, 82, 600, 34, 22, Cyan, "1. What is your page about?", bodyFont, TextAlignmentOptions.Left);
        hm.topicCards = MakeTextCardRow(ytLeft, "Topic", sprCardNorm, new float[] { 36, 294, 552, 810 }, 122, 242, 110,
            new[] { "My CCA", "My Hobby", "Dream Business", "An Event" }, hm.SelectTopic);

        Txt("T2", ytLeft, 36, 252, 600, 34, 22, Cyan, "2. Pick a colour theme", bodyFont, TextAlignmentOptions.Left);
        Color[] swCols = { Hex("#2E6FD8"), Hex("#8A4CE0"), Hex("#E8505B"), Hex("#2EAA64") };
        string[] swNames = { "blue", "purple", "red", "green" };
        hm.swatchRings = new GameObject[4];
        for (int i = 0; i < 4; i++)
        {
            float sx = 44 + i * 124;
            var ring = SlicedBox("SwatchRing_" + swNames[i], ytLeft, sprBtnAmber, sx - 8, 294, 96, 96, Color.white);
            ring.GetComponent<Image>().raycastTarget = false;
            ring.gameObject.SetActive(false);
            hm.swatchRings[i] = ring.gameObject;

            var swRt = Rect("Swatch_" + swNames[i], ytLeft, sx, 302, 80, 80);
            var swImg = swRt.gameObject.AddComponent<Image>();
            swImg.color = swCols[i];
            var swBtn = swRt.gameObject.AddComponent<Button>();
            swBtn.targetGraphic = swImg;
            UnityEventTools.AddIntPersistentListener(swBtn.onClick, hm.SelectColour, i);
        }

        Txt("T3", ytLeft, 36, 412, 600, 34, 22, Cyan, "3. Pick a vibe", bodyFont, TextAlignmentOptions.Left);
        hm.vibeCards = MakeTextCardRow(ytLeft, "Vibe", sprCardNorm, new float[] { 36, 376, 716 }, 452, 326, 108,
            new[] { "Clear & Simple", "Fun & Playful", "Bold & Exciting" }, hm.SelectVibe);

        Txt("T4", ytLeft, 36, 582, 700, 34, 22, Cyan, "4. Must-have sections (pick up to 2)", bodyFont, TextAlignmentOptions.Left);
        hm.mustCards = MakeTextCardRow(ytLeft, "Must", sprCardNorm, new float[] { 36, 294, 552, 810 }, 622, 242, 112,
            new[] { "Big Button", "Photo Section", "Contact Info", "Schedule" }, hm.ToggleMust);

        hm.yourTurnError = Txt("ErrorText", ytLeft, 36, 764, 1018, 44, 24, Red, "", bodyFont, TextAlignmentOptions.Center);

        var ytRight = SlicedBox("YourTurnRight", yt, sprPanelDark, 1184, 146, 672, 870, Color.white);
        Txt("PreviewLbl", ytRight, 34, 28, 604, 44, 24, Amber, "YOUR LIVE HARNESS PROMPT", headFont, TextAlignmentOptions.Center);
        var promptBg = SlicedBox("PromptInner", ytRight, sprPill, 32, 92, 608, 570, Color.white);
        hm.templateText = Txt("TemplateText", promptBg, 28, 28, 552, 514, 28, Cream, "", bodyFont, TextAlignmentOptions.TopLeft);
        PixelBtn("Btn_BuildIt", ytRight, sprBtnEm, 32, 706, 608, 96, "BUILD IT FOR REAL  >", 24, Ink, headFont, hm.BuildItForReal);

        // ===================== 6. HANDOFF SCREEN =====================
        var ho = EmptyPanel("HandoffPanel", rootRT);
        var hoBox = SlicedBox("HandoffBoard", ho, sprPanelDark, 230, 165, 1460, 810, Color.white);
        Txt("HoTitle", hoBox, 60, 38, 1340, 56, 32, Emerald, "HARNESS READY TO PUBLISH!", headFont, TextAlignmentOptions.Center);
        Txt("HoSub", hoBox, 80, 104, 1300, 46, 26, Muted, "Copy your prompt, launch a simulated/SUMO publish, or head back to the map.", bodyFont, TextAlignmentOptions.Center);

        var hoPrompt = SlicedBox("HoPromptBox", hoBox, sprPill, 90, 174, 1280, 340, Color.white);
        hm.handoffPromptText = Txt("PromptText", hoPrompt, 32, 26, 1020, 288, 28, Cream, "", bodyFont, TextAlignmentOptions.TopLeft);
        var copyBtn = PixelBtn("Btn_CopyPrompt", hoPrompt, sprBtnBlue, 1076, 256, 176, 58, "COPY", 22, Cream, headFont, hm.CopyPrompt);
        hm.copyLabel = copyBtn.GetComponentInChildren<TMP_Text>();

        PixelBtn("Btn_OpenBuilder", hoBox, sprBtnAmber, 90, 554, 1280, 96, "PUBLISH MY PAGE (SIMULATED OR SUMO)", 24, Ink, headFont, hm.OpenWebsite);
        PixelBtn("Btn_BackToGame", hoBox, sprBtnEm, 90, 676, 1280, 92, "FINISH & RETURN TO CAMPUS  >", 24, Ink, headFont, hm.Close);

        hm.hud = null;
        hm.storyPanel = story.gameObject;
        hm.builderPanel = builder.gameObject;
        hm.recapPanel = recap.gameObject;
        hm.quizPanel = quiz.gameObject;
        hm.yourTurnPanel = yt.gameObject;
        hm.handoffPanel = ho.gameObject;
        foreach (var p in new[] { builder, recap, quiz, yt, ho }) p.gameObject.SetActive(false);

        EditorUtility.SetDirty(hm);
        Selection.activeGameObject = rootRT.gameObject;
        return hm;
    }

    static void MakeRecapCard(RectTransform parent, Sprite cardSpr, float x, float y, float w, float h, string title, string body, Color accent)
    {
        var box = SlicedBox("Recap_" + title, parent, cardSpr, x, y, w, h, Color.white);
        var hdr = Rect("Header", box, 18, 18, w - 36, 58);
        var hImg = hdr.gameObject.AddComponent<Image>();
        hImg.color = Navy;
        hImg.raycastTarget = false;
        Txt("T", hdr, 12, 8, w - 60, 42, 24, accent, title, headFont, TextAlignmentOptions.Center);
        Txt("B", box, 26, 102, w - 52, h - 124, 28, Ink, body, bodyFont, TextAlignmentOptions.Center);
    }

    static Image[] MakeTextCardRow(RectTransform parent, string prefix, Sprite spr, float[] xs, float y, float w, float h, string[] labels, UnityAction<int> onPick)
    {
        var imgs = new Image[xs.Length];
        for (int i = 0; i < xs.Length; i++)
        {
            var b = MakeSingleTextCard(parent, prefix + "_" + i, spr, xs[i], y, w, h, labels[i], 23, TextAlignmentOptions.Center);
            UnityEventTools.AddIntPersistentListener(b.onClick, onPick, i);
            imgs[i] = b.image;
        }
        return imgs;
    }

    static Button MakeSingleTextCard(RectTransform parent, string name, Sprite spr, float x, float y, float w, float h, string text, float fontSize, TextAlignmentOptions align)
    {
        var rt = SlicedBox(name, parent, spr, x, y, w, h, Color.white);
        var img = rt.GetComponent<Image>();
        img.raycastTarget = true;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        var lbl = Txt("Label", rt, 18, 14, w - 36, h - 28, fontSize, Ink, text, bodyFont, align);
        lbl.fontStyle = FontStyles.Bold;
        return btn;
    }

    static Button PixelBtn(string name, RectTransform parent, Sprite spr, float x, float y, float w, float h, string label, float size, Color textCol, TMP_FontAsset font, UnityAction onClick)
    {
        var rt = SlicedBox(name, parent, spr, x, y, w, h, Color.white);
        var img = rt.GetComponent<Image>();
        img.raycastTarget = true;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var cols = btn.colors;
        cols.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        cols.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        btn.colors = cols;
        UnityEventTools.AddPersistentListener(btn.onClick, onClick);
        Txt("Label", rt, 16, 8, w - 32, h - 16, size, textCol, label, font, TextAlignmentOptions.Center);
        return btn;
    }

    static RectTransform EmptyPanel(string name, Transform parent)
    {
        var rt = Rect(name, parent, 0, 0, 1920, 1080);
        Fill(rt, 0, 0, 0, 0);
        return rt;
    }

    static RectTransform SlicedBox(string name, Transform parent, Sprite spr, float x, float y, float w, float h, Color col)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = spr;
        img.type = spr != null ? Image.Type.Sliced : Image.Type.Simple;
        img.color = col;
        img.raycastTarget = false;
        return rt;
    }

    static TMP_Text Txt(string name, Transform parent, float x, float y, float w, float h, float size, Color col, string content, TMP_FontAsset font, TextAlignmentOptions align)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = content;
        t.fontSize = size;
        t.color = col;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.richText = true;
        t.raycastTarget = false;
        t.alignment = align;
        if (font != null) t.font = font;
        return t;
    }

    static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    static void Fill(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(r, t);
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
}
#endif
