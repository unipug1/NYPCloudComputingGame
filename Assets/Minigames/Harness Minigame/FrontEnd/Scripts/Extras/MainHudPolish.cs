using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Handles polished pixel-game HUD transitions, alignment, animated dialogue box, and scene-aware visibility:
//   - Hides the top NYP CLOUD NETWORK bar in LLM_Minigame while keeping Quest pull-tab, Back-to-Map, and Pause (II).
//   - Hides ALL HUD (Top Bar, Minimap, Quests) whenever Home, Dialogue, Full Map, or any Read/Help OHPopup is open.
//   - Centers the 0% text cleanly INSIDE the Cloud Network bar and sizes the top bar backing so Pause (II) never intersects it.
//   - Adds a live rotating Quest Compass Arrow onto the Minimap pointing toward PathGuide.CurrentGuideTarget.
//   - Animates the Normal DialogueBox frame with 3-frame pixel art (hud_dialogue_anim_0/1/2).
public class MainHudPolish : MonoBehaviour
{
    public static MainHudPolish Instance { get; private set; }

    const float SlideSpeed = 10f;

    RectTransform topBar;
    Vector2 topRestPos;
    bool hasTopRest;

    RectTransform topBarBacking;
    RectTransform backToMapBtn;
    bool backBtnHovered;
    RectTransform playerNameRect;
    Vector2 backBtnRestPos;

    RectTransform questSlider;
    Vector2 questRestPos;
    bool hasQuestRest;

    RectTransform minimapRect;
    Vector2 minimapRestPos;
    bool hasMinimapRest;
    bool minimapDecorated;

    RectTransform compassArrow;
    Camera smallMinimapCam;
    GameObject mapKeycapBadge;
    Transform player;

    Image dialogueBoxImg;
    Sprite[] dialogueAnimFrames;

    RectTransform goToNimbusBtn;
    Image goToNimbusImg;
    TMP_Text goToNimbusLabel;
    Sprite[] nimbusBtnFrames;

    RectTransform questOpenHint;
    Image questOpenHintImg;
    TMP_Text questOpenHintLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("[MainHudPolish]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<MainHudPolish>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        hasMinimapRest = false;
        minimapRect = null;
        minimapDecorated = false;
        compassArrow = null;
        mapKeycapBadge = null;
        dialogueBoxImg = null;
        BindHUD();
    }

    void Start()
    {
        dialogueAnimFrames = new Sprite[] {
            Resources.Load<Sprite>("PixelHUD/hud_dialogue_anim_0"),
            Resources.Load<Sprite>("PixelHUD/hud_dialogue_anim_1"),
            Resources.Load<Sprite>("PixelHUD/hud_dialogue_anim_2")
        };
        nimbusBtnFrames = new Sprite[] {
            Resources.Load<Sprite>("PixelHUD/hud_btn_nimbus_0"),
            Resources.Load<Sprite>("PixelHUD/hud_btn_nimbus_1")
        };
        BindHUD();
    }

    void BindHUD()
    {
        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;

        // 1. Persistent GameHUD (Top Bar + QuestSlider)
        if (topBar == null)
        {
            var meter = FindFirstObjectByType<CloudNetworkMeter>(FindObjectsInactive.Include);
            if (meter != null)
            {
                Transform t = meter.transform;
                while (t != null && t.name != "CloudNetworkBar") t = t.parent;
                if (t != null)
                {
                    topBar = t as RectTransform;
                    ApplyPixelHudSkin(topBar.parent);
                    if (topBar != null && !hasTopRest)
                    {
                        topRestPos = topBar.anchoredPosition;
                        hasTopRest = true;
                        topBar.anchoredPosition = topRestPos + new Vector2(0f, 160f);
                    }
                    var qs = topBar.parent != null ? topBar.parent.Find("QuestSlider") as RectTransform : null;
                    if (qs == null)
                    {
                        var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
                        if (qp != null) qs = qp.slider != null ? qp.slider : qp.transform as RectTransform;
                    }
                    if (qs != null && !hasQuestRest)
                    {
                        questSlider = qs;
                        questRestPos = new Vector2(0f, qs.anchoredPosition.y);
                        hasQuestRest = true;
                    }
                }
            }
        }

        // normalize canvas scalers so ui scales proportionally across resolutions and aspect ratios
        var scalers = FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < scalers.Length; i++)
        {
            var sc = scalers[i];
            if (sc != null && sc.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            {
                sc.referenceResolution = new Vector2(1920f, 1080f);
                sc.matchWidthOrHeight = 0.5f;
            }
        }

        // 2. SmallMinimap + Radar Overlay + [M MAP] Keycap + Quest Compass Arrow
        var mm = FindFirstObjectByType<MinimapManager>(FindObjectsInactive.Include);
        if (mm != null && mm.smallMinimap != null)
        {
            var smCamGo = GameObject.Find("SmallMinimapCamera");
            if (smCamGo != null) smallMinimapCam = smCamGo.GetComponent<Camera>();
            minimapRect = mm.smallMinimap.GetComponent<RectTransform>();
            if (minimapRect != null && !hasMinimapRest)
            {
                minimapRestPos = minimapRect.anchoredPosition;
                hasMinimapRest = true;
                minimapRect.anchoredPosition = minimapRestPos + new Vector2(400f, 0f);
            }
            if (!minimapDecorated)
            {
                DecorateMinimap(mm);
                minimapDecorated = true;
            }
        }

        // 3. Find Normal DialogueBox for 3-frame pixel frame animation
        var dm = FindFirstObjectByType<DialogueManager>(FindObjectsInactive.Include);
        if (dm != null)
        {
            foreach (var img in dm.GetComponentsInChildren<Image>(true))
                if (img.gameObject.name == "DialogueBox") { dialogueBoxImg = img; break; }
        }
    }

    void ApplyPixelHudSkin(Transform gameHud)
    {
        if (gameHud == null) return;
        var meterFrame = Resources.Load<Sprite>("PixelHUD/hud_meter_frame");
        var meterFill  = Resources.Load<Sprite>("PixelHUD/hud_meter_fill");
        var cloudIcon  = Resources.Load<Sprite>("PixelHUD/hud_cloud_icon");
        var qPanel     = Resources.Load<Sprite>("PixelHUD/hud_quests_panel");
        var qTab       = Resources.Load<Sprite>("PixelHUD/hud_quests_tab");
        var backBtnSpr = Resources.Load<Sprite>("PixelHUD/hud_btn_back");

        RectTransform barEmptyRt = null;
        RectTransform barFillRt = null;
        TMP_Text percentTxt = null;

        // stretch top bar backing full width edge to edge under game hud
        if (topBar != null)
        {
            var bk = topBar.Find("TopBarBacking") as RectTransform;
            if (bk == null && topBar.parent != null) bk = topBar.parent.Find("TopBarBacking") as RectTransform;
            if (bk != null)
            {
                if (topBar.parent != null && bk.parent != topBar.parent)
                {
                    bk.SetParent(topBar.parent, false);
                    bk.SetSiblingIndex(0);
                }
                bk.anchorMin = new Vector2(0f, 1f);
                bk.anchorMax = new Vector2(1f, 1f);
                bk.pivot = new Vector2(0.5f, 1f);
                bk.anchoredPosition = Vector2.zero;
                bk.offsetMin = new Vector2(0f, -104f);
                bk.offsetMax = new Vector2(0f, 0f);
                bk.localScale = Vector3.one;
                topBarBacking = bk;
            }

            var pn = topBar.Find("PlayerName") as RectTransform;
            if (pn != null)
            {
                playerNameRect = pn;
                pn.anchorMin = new Vector2(1f, 1f);
                pn.anchorMax = new Vector2(1f, 1f);
                pn.pivot = new Vector2(1f, 0.5f);
                pn.anchoredPosition = new Vector2(-124f, -52f);
                pn.sizeDelta = new Vector2(260f, 44f);
                var pt = pn.GetComponent<TMP_Text>();
                if (pt != null) pt.alignment = TextAlignmentOptions.MidlineRight;
            }
        }

        foreach (var img in gameHud.GetComponentsInChildren<Image>(true))
        {
            string n = img.gameObject.name;
            if (n == "BarEmpty" && meterFrame != null)
            {
                img.sprite = meterFrame; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.25f; img.color = Color.white;
                barEmptyRt = img.rectTransform;
            }
            else if (n == "BarFill" && meterFill != null)
            {
                img.sprite = meterFill; img.color = Color.white;
                barFillRt = img.rectTransform;
            }
            else if (n == "Icon" && img.transform.parent != null && img.transform.parent.name == "CloudNetworkBar" && cloudIcon != null)
            {
                var pbi = img.GetComponent<ProgressBarIcon>();
                if (pbi != null) pbi.enabled = false;
                img.sprite = cloudIcon; img.color = Color.white; img.preserveAspect = true;
            }
            else if (n == "QuestPanel" && qPanel != null)
            {
                img.sprite = qPanel; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.25f; img.color = Color.white;
            }
            else if ((n == "Tab_Collapse" || n == "Tab_Expand") && qTab != null)
            {
                img.sprite = qTab; img.color = Color.white;
            }
            else if (n == "Btn_BackToMap" && backBtnSpr != null)
            {
                img.sprite = backBtnSpr;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 1.45f;
                img.color = Color.white;
                var rtb = img.rectTransform;
                rtb.anchorMin = new Vector2(0f, 0f);
                rtb.anchorMax = new Vector2(0f, 0f);
                rtb.pivot = new Vector2(0f, 0f);
                rtb.localScale = Vector3.one;
                rtb.sizeDelta = new Vector2(344f, 80f);
                rtb.anchoredPosition = new Vector2(30f, 30f);
                backToMapBtn = rtb;
                backBtnRestPos = rtb.anchoredPosition;
                // replace default muddy button hover tint with crisp gold highlight and subtle hover pop
                var backButton = img.GetComponent<Button>();
                if (backButton != null)
                {
                    backButton.transition = Selectable.Transition.ColorTint;
                    var cols = backButton.colors;
                    cols.normalColor = Color.white;
                    cols.highlightedColor = new Color32(255, 232, 165, 255);
                    cols.pressedColor = new Color32(215, 190, 125, 255);
                    cols.selectedColor = Color.white;
                    cols.fadeDuration = 0.06f;
                    backButton.colors = cols;
                }
                var hoverTrig = img.GetComponent<UnityEngine.EventSystems.EventTrigger>();
                if (hoverTrig == null) hoverTrig = img.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
                hoverTrig.triggers.Clear();
                var enterEv = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
                enterEv.callback.AddListener(_ => backBtnHovered = true);
                var exitEv = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit };
                exitEv.callback.AddListener(_ => backBtnHovered = false);
                hoverTrig.triggers.Add(enterEv);
                hoverTrig.triggers.Add(exitEv);
                var bt = img.GetComponentInChildren<TMP_Text>(true);
                if (bt != null)
                {
                    bt.text = "BACK TO MAP";
                    bt.color = new Color32(251, 246, 233, 255);
                    bt.fontSize = 26;
                    bt.fontStyle = FontStyles.Bold;
                    bt.textWrappingMode = TextWrappingModes.NoWrap;
                    bt.alignment = TextAlignmentOptions.Center;
                    var btrt = bt.rectTransform;
                    btrt.anchorMin = Vector2.zero; btrt.anchorMax = Vector2.one;
                    btrt.offsetMin = new Vector2(56f, 0f); btrt.offsetMax = new Vector2(-14f, 0f);
                }
            }
        }

        // Fit BarFill strictly INSIDE BarEmpty's border trough so it NEVER overlaps the outer pixel frame!
        if (barEmptyRt != null && barFillRt != null)
        {
            barFillRt.SetParent(barEmptyRt, false);
            barFillRt.SetSiblingIndex(0);
            barFillRt.anchorMin = Vector2.zero; barFillRt.anchorMax = Vector2.one;
            barFillRt.pivot = new Vector2(0.5f, 0.5f);
            barFillRt.offsetMin = new Vector2(12f, 12f);
            barFillRt.offsetMax = new Vector2(-12f, -12f);
            barFillRt.localScale = Vector3.one;
        }

        // Move 0% (Percent) cleanly CENTERED INSIDE the Cloud Network bar ON TOP of BarFill!
        if (topBar != null && barEmptyRt != null)
        {
            foreach (var t in topBar.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == "Percent") { percentTxt = t; break; }

            if (percentTxt != null)
            {
                percentTxt.transform.SetParent(barEmptyRt, false);
                percentTxt.transform.SetAsLastSibling();
                var prt = percentTxt.rectTransform;
                prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
                prt.pivot = new Vector2(0.5f, 0.5f);
                prt.offsetMin = Vector2.zero; prt.offsetMax = Vector2.zero;
                prt.localScale = Vector3.one;
                percentTxt.alignment = TextAlignmentOptions.Center;
                percentTxt.fontSize = 26;
                percentTxt.color = new Color32(251, 246, 233, 255);
                percentTxt.enableAutoSizing = false;
            }
        }

        EnsureGoToNimbusButton(gameHud);
        EnsureQuestOpenHint(gameHud);
    }

    void EnsureQuestOpenHint(Transform gameHud)
    {
        if (gameHud == null || questOpenHint != null) return;

        Transform existing = gameHud.Find("QuestOpenHintCallout");
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject("QuestOpenHintCallout", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(gameHud, false);
        }

        questOpenHint = go.GetComponent<RectTransform>();
        questOpenHint.anchorMin = new Vector2(0f, 1f);
        questOpenHint.anchorMax = new Vector2(0f, 1f);
        questOpenHint.pivot = new Vector2(0f, 0.5f);
        questOpenHint.sizeDelta = new Vector2(400f, 64f);
        questOpenHint.anchoredPosition = new Vector2(92f, -210f);

        questOpenHintImg = go.GetComponent<Image>();
        Sprite s0 = Resources.Load<Sprite>("PixelHUD/hud_btn_nimbus_0");
        if (s0 != null)
        {
            questOpenHintImg.sprite = s0;
            questOpenHintImg.type = Image.Type.Sliced;
            questOpenHintImg.pixelsPerUnitMultiplier = 0.25f;
            questOpenHintImg.color = Color.white;
        }
        else
        {
            questOpenHintImg.color = new Color32(28, 42, 74, 240);
        }

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() =>
        {
            CampusStoryDirector.DismissQuestOpenPrompt();
            var qp = FindFirstObjectByType<QuestPanelUI>(FindObjectsInactive.Include);
            if (qp != null) qp.Expand();
        });

        questOpenHintLabel = go.GetComponentInChildren<TMP_Text>(true);
        if (questOpenHintLabel == null)
        {
            questOpenHintLabel = OHPopup.Text("Label", questOpenHint, "< OPEN QUESTS TO TELEPORT", 22, new Color32(255, 224, 110, 255), TextAlignmentOptions.Center);
            OHPopup.Place(questOpenHintLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 4f), new Vector2(-12f, -4f));
            questOpenHintLabel.fontStyle = FontStyles.Bold;
            questOpenHintLabel.raycastTarget = false;
        }

        go.SetActive(false);
    }

    void EnsureGoToNimbusButton(Transform gameHud)
    {
        if (gameHud == null || goToNimbusBtn != null) return;

        Transform existing = gameHud.Find("Btn_GoToNimbus");
        GameObject go;
        if (existing != null)
        {
            go = existing.gameObject;
        }
        else
        {
            go = new GameObject("Btn_GoToNimbus", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(gameHud, false);
        }

        goToNimbusBtn = go.GetComponent<RectTransform>();
        goToNimbusBtn.anchorMin = new Vector2(1f, 0f);
        goToNimbusBtn.anchorMax = new Vector2(1f, 0f);
        goToNimbusBtn.pivot = new Vector2(1f, 0f);
        goToNimbusBtn.sizeDelta = new Vector2(340f, 78f);
        goToNimbusBtn.anchoredPosition = new Vector2(-32f, 32f);

        goToNimbusImg = go.GetComponent<Image>();
        Sprite s0 = Resources.Load<Sprite>("PixelHUD/hud_btn_nimbus_0");
        if (s0 != null)
        {
            goToNimbusImg.sprite = s0;
            goToNimbusImg.type = Image.Type.Sliced;
            goToNimbusImg.pixelsPerUnitMultiplier = 0.25f;
            goToNimbusImg.color = Color.white;
        }
        else
        {
            goToNimbusImg.color = new Color32(28, 42, 74, 255);
        }

        var btn = go.GetComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() =>
        {
            if (ScreenFader.IsTransitioning || PauseMenu.IsPaused || OHPopup.IsOpen) return;
            if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;
            EndGameFlow.TeleportToNimbus();
        });

        goToNimbusLabel = go.GetComponentInChildren<TMP_Text>(true);
        if (goToNimbusLabel == null)
        {
            goToNimbusLabel = OHPopup.Text("Label", goToNimbusBtn, "GO TO NIMBUS", 28, new Color32(255, 224, 110, 255), TextAlignmentOptions.Center);
            OHPopup.Place(goToNimbusLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(12f, 6f), new Vector2(-12f, -6f));
            goToNimbusLabel.fontStyle = FontStyles.Bold;
            goToNimbusLabel.raycastTarget = false;
        }

        go.SetActive(false);
    }

    void DecorateMinimap(MinimapManager mm)
    {
        if (minimapRect == null) return;

        var maskT = minimapRect.Find("Minimap Mask");
        if (maskT != null)
        {
            var raw = maskT.GetComponentInChildren<RawImage>(true);
            if (raw != null) raw.color = new Color(0.86f, 0.93f, 1f, 1f);

            if (maskT.Find("RadarTintOverlay") == null)
            {
                var ov = new GameObject("RadarTintOverlay", typeof(RectTransform), typeof(Image));
                ov.transform.SetParent(maskT, false);
                var rt = ov.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                var img = ov.GetComponent<Image>();
                img.color = new Color(0.06f, 0.14f, 0.28f, 0.22f);
                img.raycastTarget = false;
            }
        }

        // open full map when minimap is clicked or tapped
        var btn = minimapRect.GetComponent<Button>();
        if (btn == null) btn = minimapRect.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() =>
        {
            if (mm != null && !OHPopup.IsOpen && !PauseMenu.IsPaused)
            {
                mm.ToggleMap();
            }
        });

        // keycap badge shown on desktop and hidden on mobile
        if (minimapRect.Find("MapKeycapBadge") == null)
        {
            var keycapSpr = Resources.Load<Sprite>("PixelHUD/hud_keycap");
            var badge = new GameObject("MapKeycapBadge", typeof(RectTransform), typeof(Image));
            badge.transform.SetParent(minimapRect, false);
            var brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = brt.anchorMax = brt.pivot = Vector2.zero;
            brt.sizeDelta = new Vector2(92f, 36f);
            brt.anchoredPosition = new Vector2(8f, -14f);

            var bImg = badge.GetComponent<Image>();
            if (keycapSpr != null) { bImg.sprite = keycapSpr; bImg.type = Image.Type.Sliced; bImg.color = Color.white; }
            else bImg.color = new Color32(11, 15, 28, 255);
            bImg.raycastTarget = false;

            var lbl = OHPopup.Text("Label", brt, "M  MAP", 20, new Color32(245, 192, 74, 255), TextAlignmentOptions.Center);
            OHPopup.Place(lbl.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            lbl.fontStyle = FontStyles.Bold;
            lbl.raycastTarget = false;
            mapKeycapBadge = badge;
        }
        else
        {
            mapKeycapBadge = minimapRect.Find("MapKeycapBadge").gameObject;
        }

        // Quest Compass Arrow inside minimap pointing directly toward tracked quest!
        if (minimapRect.Find("QuestCompassArrow") == null)
        {
            var arrowSpr = Resources.Load<Sprite>("PixelHUD/hud_compass_arrow");
            var ago = new GameObject("QuestCompassArrow", typeof(RectTransform), typeof(Image));
            ago.transform.SetParent(minimapRect, false);
            compassArrow = ago.GetComponent<RectTransform>();
            compassArrow.anchorMin = compassArrow.anchorMax = new Vector2(0.5f, 0.5f);
            compassArrow.sizeDelta = new Vector2(36f, 36f);
            var aImg = ago.GetComponent<Image>();
            if (arrowSpr != null) { aImg.sprite = arrowSpr; aImg.preserveAspect = true; aImg.color = Color.white; }
            else aImg.color = new Color32(245, 192, 74, 255);
            aImg.raycastTarget = false;
            ago.SetActive(false);
        }
        else
        {
            compassArrow = minimapRect.Find("QuestCompassArrow") as RectTransform;
        }
    }

    void LateUpdate()
    {
        if (topBar == null) BindHUD();

        string scene = SceneManager.GetActiveScene().name;
        bool inLLM = scene == "LLM_Minigame";
        bool homeOpen = FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy;
        bool dialogueOpen = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        bool mapOpen = PauseMenu.MapOpen;
        bool popupOpen = OHPopup.IsOpen;

        bool hideAllHud = homeOpen || dialogueOpen || mapOpen || popupOpen;
        bool mobile = MobileControls.IsMobileActive;
        Vector4 safePad = GetSafeAreaPadding(mobile);

        if (mapKeycapBadge != null && mapKeycapBadge.activeSelf == mobile)
        {
            mapKeycapBadge.SetActive(!mobile);
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float k = 1f - Mathf.Exp(-SlideSpeed * dt);

        // top bar and full width backing hidden in llm minigame and shifted by safe area
        if (topBarBacking != null)
        {
            if (inLLM)
            {
                if (topBarBacking.gameObject.activeSelf) topBarBacking.gameObject.SetActive(false);
            }
            else
            {
                if (!topBarBacking.gameObject.activeSelf) topBarBacking.gameObject.SetActive(true);
                float backingH = 104f + safePad.w;
                if (!Mathf.Approximately(topBarBacking.sizeDelta.y, backingH) || !Mathf.Approximately(topBarBacking.sizeDelta.x, 0f))
                    topBarBacking.sizeDelta = new Vector2(0f, backingH);
                Vector2 bTarget = !hideAllHud ? Vector2.zero : new Vector2(0f, backingH + 20f);
                topBarBacking.anchoredPosition = Vector2.Lerp(topBarBacking.anchoredPosition, bTarget, k);
            }
        }

        if (playerNameRect != null)
        {
            playerNameRect.anchoredPosition = new Vector2(-124f - safePad.z, -52f);
        }

        if (backToMapBtn != null)
        {
            float baseScale = mobile ? 1.16f : 1f;
            float targetScale = backBtnHovered ? baseScale * 1.05f : baseScale;
            Vector3 desiredScale = new Vector3(targetScale, targetScale, 1f);
            backToMapBtn.localScale = Vector3.Lerp(backToMapBtn.localScale, desiredScale, k);
            backToMapBtn.anchoredPosition = backBtnRestPos + new Vector2(safePad.x, safePad.y);
        }

        if (topBar != null && hasTopRest)
        {
            if (inLLM)
            {
                if (topBar.gameObject.activeSelf) topBar.gameObject.SetActive(false);
            }
            else
            {
                if (!topBar.gameObject.activeSelf) topBar.gameObject.SetActive(true);
                topBar.localScale = Vector3.one;
                Vector2 mobileTopRest = topRestPos + new Vector2(0f, -safePad.w);
                Vector2 target = !hideAllHud ? mobileTopRest : (mobileTopRest + new Vector2(0f, 160f));
                topBar.anchoredPosition = Vector2.Lerp(topBar.anchoredPosition, target, k);
            }
        }

        // keep minimap comfortably larger on mobile and clear of top bar and interact button
        if (minimapRect != null && hasMinimapRest && minimapRect.gameObject.activeInHierarchy)
        {
            minimapRect.localScale = mobile ? new Vector3(0.96f, 0.96f, 1f) : Vector3.one;
            Vector2 activeMinimapRest = mobile
                ? new Vector2(-180f - safePad.z, -286f - safePad.w)
                : minimapRestPos;
            Vector2 target = !hideAllHud ? activeMinimapRest : (activeMinimapRest + new Vector2(440f, 0f));
            minimapRect.anchoredPosition = Vector2.Lerp(minimapRect.anchoredPosition, target, k);
        }

        // hide quest menu during minigames and before talking to lobby nimbus
        string activeMapName = QuestNavigator.Instance != null ? QuestNavigator.Instance.mapSceneName : "newmap";
        bool inMapScene = scene == activeMapName;
        if (questSlider != null && hasQuestRest)
        {
            bool wantQuest = inMapScene && !hideAllHud && CampusStoryDirector.IsQuestHudUnlocked;
            if (questSlider.gameObject.activeSelf != wantQuest)
                questSlider.gameObject.SetActive(wantQuest);
            questSlider.localScale = mobile ? new Vector3(1.08f, 1.08f, 1f) : Vector3.one;
            questSlider.anchoredPosition = new Vector2(questSlider.anchoredPosition.x, mobile ? (questRestPos.y - safePad.w) : questRestPos.y);
        }

        // show one time pointing callout beside quest tab after talking to nimbus
        if (questOpenHint != null)
        {
            bool showHint = inMapScene && !hideAllHud && CampusStoryDirector.IsQuestHudUnlocked && CampusStoryDirector.ShowQuestOpenPrompt;
            if (questOpenHint.gameObject.activeSelf != showHint)
                questOpenHint.gameObject.SetActive(showHint);

            if (showHint)
            {
                float bobX = Mathf.Sin(Time.unscaledTime * 5.2f) * 8f;
                float baseX = mobile ? (102f + safePad.x) : 88f;
                float baseY = mobile ? (-210f - safePad.w) : -210f;
                questOpenHint.anchoredPosition = new Vector2(baseX + bobX, baseY);
                questOpenHint.localScale = mobile ? new Vector3(1.05f, 1.05f, 1f) : Vector3.one;

                int flashIdx = Mathf.FloorToInt(Time.unscaledTime * 2.4f) % 2;
                if (questOpenHintImg != null && nimbusBtnFrames != null && nimbusBtnFrames.Length == 2 && nimbusBtnFrames[flashIdx] != null)
                {
                    if (questOpenHintImg.sprite != nimbusBtnFrames[flashIdx])
                    {
                        questOpenHintImg.sprite = nimbusBtnFrames[flashIdx];
                        questOpenHintImg.type = Image.Type.Sliced;
                        questOpenHintImg.pixelsPerUnitMultiplier = 0.25f;
                    }
                }
                if (questOpenHintLabel != null)
                {
                    questOpenHintLabel.color = flashIdx == 0
                        ? new Color32(255, 224, 110, 255)
                        : new Color32(17, 25, 46, 255);
                }
            }
        }

        // point yellow minimap arrow directly at target when visible inside minimap
        if (compassArrow != null)
        {
            var tgt = PathGuide.CurrentGuideTarget;
            bool showArrow = !hideAllHud && player != null && tgt.HasValue && !PathGuide.IsNearTarget;
            compassArrow.gameObject.SetActive(showArrow);
            if (showArrow)
            {
                bool insideView = false;
                if (smallMinimapCam != null && minimapRect != null)
                {
                    Vector3 vp = smallMinimapCam.WorldToViewportPoint(tgt.Value);
                    if (vp.z > 0f && vp.x >= 0.08f && vp.x <= 0.92f && vp.y >= 0.08f && vp.y <= 0.92f)
                    {
                        float halfW = minimapRect.rect.width * 0.5f;
                        float halfH = minimapRect.rect.height * 0.5f;
                        float bob = Mathf.Sin(Time.unscaledTime * 6f) * 5f;
                        compassArrow.anchoredPosition = new Vector2((vp.x - 0.5f) * halfW * 2f, (vp.y - 0.5f) * halfH * 2f + 22f + bob);
                        compassArrow.localRotation = Quaternion.Euler(0f, 0f, 180f);
                        insideView = true;
                    }
                }

                if (!insideView)
                {
                    Vector2 dir = ((Vector2)tgt.Value - (Vector2)player.position).normalized;
                    float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                    compassArrow.localRotation = Quaternion.Euler(0f, 0f, angle);
                    compassArrow.anchoredPosition = dir * 118f;
                }
            }
        }

        // 4. Animate Normal DialogueBox 3-frame pixel border while dialogue is visible
        if (dialogueBoxImg != null && dialogueBoxImg.gameObject.activeInHierarchy &&
            dialogueAnimFrames != null && dialogueAnimFrames.Length > 0 && dialogueAnimFrames[0] != null)
        {
            int fi = Mathf.FloorToInt(Time.unscaledTime * 3.5f) % dialogueAnimFrames.Length;
            if (dialogueBoxImg.sprite != dialogueAnimFrames[fi])
            {
                dialogueBoxImg.sprite = dialogueAnimFrames[fi];
                dialogueBoxImg.type = Image.Type.Sliced;
                dialogueBoxImg.pixelsPerUnitMultiplier = 0.25f;
            }
        }

        // show flashing go to nimbus button once all four quests are complete and waiting for nimbus
        if (goToNimbusBtn != null)
        {
            string mapName = QuestNavigator.Instance != null ? QuestNavigator.Instance.mapSceneName : "newmap";
            bool showNimbusBtn = EndGameFlow.WaitingForNimbus && !hideAllHud && !inLLM && scene == mapName;
            if (goToNimbusBtn.gameObject.activeSelf != showNimbusBtn)
                goToNimbusBtn.gameObject.SetActive(showNimbusBtn);

            if (showNimbusBtn)
            {
                if (mobile)
                {
                    // top right beside minimap on mobile so it never blocks the interact button
                    goToNimbusBtn.anchorMin = new Vector2(1f, 1f);
                    goToNimbusBtn.anchorMax = new Vector2(1f, 1f);
                    goToNimbusBtn.pivot = new Vector2(1f, 1f);
                    goToNimbusBtn.sizeDelta = new Vector2(320f, 74f);
                    goToNimbusBtn.anchoredPosition = new Vector2(-372f - safePad.z, -148f - safePad.w);
                }
                else
                {
                    // bottom right on desktop and laptop
                    goToNimbusBtn.anchorMin = new Vector2(1f, 0f);
                    goToNimbusBtn.anchorMax = new Vector2(1f, 0f);
                    goToNimbusBtn.pivot = new Vector2(1f, 0f);
                    goToNimbusBtn.sizeDelta = new Vector2(340f, 78f);
                    goToNimbusBtn.anchoredPosition = new Vector2(-32f, 32f);
                }

                int flashIdx = Mathf.FloorToInt(Time.unscaledTime * 2.5f) % 2;
                if (goToNimbusImg != null && nimbusBtnFrames != null && nimbusBtnFrames.Length == 2 && nimbusBtnFrames[flashIdx] != null)
                {
                    if (goToNimbusImg.sprite != nimbusBtnFrames[flashIdx])
                    {
                        goToNimbusImg.sprite = nimbusBtnFrames[flashIdx];
                        goToNimbusImg.type = Image.Type.Sliced;
                        goToNimbusImg.pixelsPerUnitMultiplier = 0.25f;
                    }
                }
                if (goToNimbusLabel != null)
                {
                    goToNimbusLabel.color = flashIdx == 0
                        ? new Color32(255, 224, 110, 255)
                        : new Color32(17, 25, 46, 255);
                }
                float pulse = 1f + 0.035f * Mathf.Sin(Time.unscaledTime * 6f);
                goToNimbusBtn.localScale = new Vector3(pulse, pulse, 1f);
            }
        }
    }

    Vector4 GetSafeAreaPadding(bool mobile)
    {
        if (!mobile || Screen.width <= 0 || Screen.height <= 0) return Vector4.zero;
        Rect safe = Screen.safeArea;
        float left = (safe.xMin / Screen.width) * 1920f;
        float bottom = (safe.yMin / Screen.height) * 1080f;
        float right = ((Screen.width - safe.xMax) / Screen.width) * 1920f;
        float top = ((Screen.height - safe.yMax) / Screen.height) * 1080f;
        return new Vector4(left, bottom, right, top);
    }
}
