using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Esc (or the pause button, top right) opens the pause menu, in every scene. Made in code, nothing to set up.
//  Resume · Controls · Sound on/off · Back to home screen · New visitor (reset everything for the next person)
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu Instance { get; private set; }
    public static bool IsPaused { get; private set; }

    static readonly Color Navy = new Color32(20, 27, 46, 255), Ink = new Color32(11, 15, 28, 255), Cream = new Color32(251, 246, 233, 255),
        Amber = new Color32(245, 192, 74, 255), Track = new Color32(44, 53, 96, 255), Red = new Color32(232, 80, 91, 255), Muted = new Color32(174, 184, 218, 255);

    GameObject panel, confirm, confirmHome, pauseButton, escHintObj;
    RectTransform pauseBtnRect;
    public static bool MapOpen;      // the big map (M) is open: its close button sits where the pause button is
    Slider masterSlider, musicSlider, sfxSlider;
    TextMeshProUGUI masterValText, musicValText, sfxValText;
    float savedTimeScale = 1f;
    PlayerMovement blocked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("[PauseMenu]");
        DontDestroyOnLoad(go);
        go.AddComponent<PauseMenu>();
    }

    void Awake()
    {
        Instance = this;
        Build();
        Show(false);
        RefreshVolumeSliders();
    }

    void Update()
    {
        // hide pause button during home screen pause map or active dialogue
        var fe = FrontEndUI.Instance;
        bool onHome = fe != null && fe.frontEndRoot != null && fe.frontEndRoot.activeInHierarchy;
        bool inDialogue = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        bool transitioning = ScreenFader.IsTransitioning;
        if (pauseButton != null)
        {
            pauseButton.SetActive(!onHome && !IsPaused && !MapOpen && !inDialogue && !transitioning);
            if (pauseBtnRect != null)
            {
                bool mobile = MobileControls.IsMobileActive;
                float padRight = mobile && Screen.width > 0 ? ((Screen.width - Screen.safeArea.xMax) / Screen.width) * 1920f : 0f;
                float padTop = mobile && Screen.height > 0 ? ((Screen.height - Screen.safeArea.yMax) / Screen.height) * 1080f : 0f;
                pauseBtnRect.anchoredPosition = new Vector2(-50f - padRight, -52f - padTop);
                pauseBtnRect.sizeDelta = mobile ? new Vector2(84f, 64f) : new Vector2(72f, 56f);
            }
        }
        if (escHintObj != null && escHintObj.activeSelf == MobileControls.IsMobileActive)
        {
            escHintObj.SetActive(!MobileControls.IsMobileActive);
        }
        if ((onHome || transitioning) && !IsPaused) return;

#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
#else
        bool esc = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (!esc) return;
        if (TypingGuard.IsTyping) { UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null); return; }   // Esc just leaves the text box
        if (confirm.activeSelf) { confirm.SetActive(false); return; }
        if (confirmHome != null && confirmHome.activeSelf) { confirmHome.SetActive(false); return; }
        // esc does not pause over a card or dialogue
        if (!IsPaused && (OHPopup.IsOpen || inDialogue)) return;
        Show(!IsPaused);
    }

    public void Show(bool on)
    {
        if (on == IsPaused && panel.activeSelf == on) return;
        IsPaused = on;
        panel.SetActive(on);
        confirm.SetActive(false);
        if (confirmHome != null) confirmHome.SetActive(false);
        if (on)
        {
            RefreshVolumeSliders();
            savedTimeScale = Time.timeScale > 0 ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            var pm = FindFirstObjectByType<PlayerMovement>();
            if (pm != null && !pm.IsMovementBlocked) { pm.SetMovementBlocked(true); blocked = pm; }
        }
        else
        {
            Time.timeScale = savedTimeScale;
            if (blocked != null) { blocked.SetMovementBlocked(false); blocked = null; }
        }
    }

    // ---------------- actions ----------------
    void Resume() => Show(false);

    void Controls()
    {
        Show(false);
        OHPopup.Show(OHContent.GoalTitle, OHContent.Controls, null, 0f, 0f, "Got it");
    }

    void RefreshVolumeSliders()
    {
        if (masterSlider != null) masterSlider.SetValueWithoutNotify(AudioMixerRouter.MasterVolume);
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(AudioMixerRouter.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(AudioMixerRouter.SfxVolume);
        if (masterValText != null) masterValText.text = Mathf.RoundToInt(AudioMixerRouter.MasterVolume * 100f) + "%";
        if (musicValText != null) musicValText.text = Mathf.RoundToInt(AudioMixerRouter.MusicVolume * 100f) + "%";
        if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(AudioMixerRouter.SfxVolume * 100f) + "%";
    }

    void BackToHome()
    {
        Show(false);
        GoToMapThen(() => { if (FrontEndUI.Instance != null) FrontEndUI.Instance.BackToHome(); });
    }

    // booth use: wipe this visitor's progress, log out, tutorial again for the next person
    public void NewVisitor()     // also used by the "End & reset" choice after signing up
    {
        Show(false);
        // log the visitor out FIRST: resetting while still logged in saved an empty quest list to their
        // account and wiped the progress they had just earned. Their account keeps its progress online.
        AccountManager.LogOut();
        if (QuestManager.Instance != null)
        {
            QuestManager.Instance.LoadProgress("guest");     // the reset below only touches this device's guest slot
            QuestManager.Instance.ResetProgress();
        }
        PlayerPrefs.DeleteKey("nyp_oh_progress_guest");     // quests done as a guest before signing up don't carry to the next visitor
        PlayerPrefs.DeleteKey("nyp_oh_signup_asked");
        PlayerPrefs.DeleteKey(SiteLink.PrefKey);             // the last visitor's website link
        PlayerPrefs.Save();
        GuidedTutorial.ResetForNewVisitor();
        CampusStoryDirector.ResetForNewVisitor();
        CampusClueSystem.ResetForNewVisitor();
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.ClearReturnPositions();
        QuestNpcState.ResetSteps();
        EndGameFlow.ResetState();
        GoToMapThen(() =>
        {
            SendPlayerToStart();
            if (FrontEndUI.Instance != null) FrontEndUI.Instance.BackToHome();
        });
    }

    // the next visitor starts where the game starts: the "Player Start" marker made by Build Map Gameplay
    // (move it in the scene to change the start), or where the player stood when the map first loaded
    static Vector3? firstSpawn;
    static void SendPlayerToStart()
    {
        var pm = FindFirstObjectByType<PlayerMovement>();
        if (pm == null) return;
        var marker = GameObject.Find("Player Start");
        Vector3? target = marker != null ? marker.transform.position : firstSpawn;
        if (target == null) return;
        var pos = target.Value; pos.z = pm.transform.position.z;
        var rb = pm.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.position = pos; rb.linearVelocity = Vector2.zero; }
        pm.transform.position = pos;
        PlayerTeleport.SnapCamera(pos);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void RememberSpawn()
    {
        var pm = FindFirstObjectByType<PlayerMovement>();
        if (pm != null && firstSpawn == null) firstSpawn = pm.transform.position;
    }

    // the home screen lives in the map scene: go there first if we're in a minigame
    void GoToMapThen(System.Action then)
    {
        var nav = QuestNavigator.Instance;
        string map = nav != null ? nav.mapSceneName : "newmap";
        if (SceneManager.GetActiveScene().name == map) { then?.Invoke(); return; }
        void Loaded(Scene s, LoadSceneMode m) { SceneManager.sceneLoaded -= Loaded; then?.Invoke(); }
        SceneManager.sceneLoaded += Loaded;
        if (ScreenFader.Instance != null) ScreenFader.Instance.LoadScene(map, "Back to the map");
        else SceneManager.LoadScene(map);
    }

    // ---------------- UI ----------------
    void Build()
    {
        var root = new GameObject("Pause UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var c = root.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 500;
        var s = root.GetComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;

        var btnSlate = Resources.Load<Sprite>("PixelHUD/hud_btn_slate");
        var panelSpr = Resources.Load<Sprite>("PixelHUD/hud_map_panel");

        // Crisp pixel pause button, vertically centered cleanly INSIDE the top bar (zero intersection!)
        var pb = OHPopup.Rect("Pause Button", root.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-50, -52), new Vector2(72, 56));
        var pbi = pb.gameObject.AddComponent<Image>();
        if (btnSlate != null) { pbi.sprite = btnSlate; pbi.type = Image.Type.Sliced; pbi.pixelsPerUnitMultiplier = 0.25f; pbi.color = Color.white; }
        else pbi.color = new Color32(11, 15, 28, 220);
        var pbb = pb.gameObject.AddComponent<Button>(); pbb.targetGraphic = pbi; pbb.onClick.AddListener(() => { OHPopup.EnsureEventSystem(); Show(true); });
        var pbt = OHPopup.Text("Label", pb, "II", 28, Cream, TextAlignmentOptions.Center); OHPopup.Place(pbt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        pbt.fontStyle = FontStyles.Bold;
        pauseBtnRect = pb;
        pauseButton = pb.gameObject;

        panel = new GameObject("Pause Panel", typeof(RectTransform));
        panel.transform.SetParent(root.transform, false);
        var prt = (RectTransform)panel.transform; prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = prt.offsetMax = Vector2.zero;
        panel.AddComponent<Image>().color = new Color(0, 0, 0, 0.72f);

        var border = OHPopup.Rect("Border", prt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640, 840));
        var cardImg = border.gameObject.AddComponent<Image>();
        if (panelSpr != null) { cardImg.sprite = panelSpr; cardImg.type = Image.Type.Sliced; cardImg.pixelsPerUnitMultiplier = 0.25f; cardImg.color = Color.white; }
        else cardImg.color = Navy;
        var card = OHPopup.Rect("Card", border, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-12, -12));
        var title = OHPopup.Text("Title", card, "PAUSED", 50, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -96), new Vector2(0, -24));
        title.fontStyle = FontStyles.Bold;

        float y = 250;
        Btn(card, "Resume", y, Amber, Ink, Resume); y -= 86;
        Btn(card, "Controls", y, Cream, Ink, Controls); y -= 84;

        // audio mixer volume sliders for all music and sfx
        (masterSlider, masterValText) = BuildVolumeRow(card, "All", y, AudioMixerRouter.MasterVolume, v =>
        {
            AudioMixerRouter.SetMasterVolume(v);
            if (masterValText != null) masterValText.text = Mathf.RoundToInt(v * 100f) + "%";
        });
        y -= 60;
        (musicSlider, musicValText) = BuildVolumeRow(card, "Music", y, AudioMixerRouter.MusicVolume, v =>
        {
            AudioMixerRouter.SetMusicVolume(v);
            if (musicValText != null) musicValText.text = Mathf.RoundToInt(v * 100f) + "%";
        });
        y -= 60;
        (sfxSlider, sfxValText) = BuildVolumeRow(card, "SFX", y, AudioMixerRouter.SfxVolume, v =>
        {
            AudioMixerRouter.SetSfxVolume(v);
            if (sfxValText != null) sfxValText.text = Mathf.RoundToInt(v * 100f) + "%";
        });
        y -= 84;

        Btn(card, "Back to home screen", y, Cream, Ink, () => confirmHome.SetActive(true)); y -= 86;
        Btn(card, "New visitor (reset)", y, Red, Cream, () => confirm.SetActive(true));
        var hint = OHPopup.Text("Hint", card, "Esc to resume", 22, Muted, TextAlignmentOptions.Center);
        OHPopup.Place(hint.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 16), new Vector2(0, 52));
        escHintObj = hint.gameObject;

        // confirm box for the reset
        confirm = new GameObject("Confirm", typeof(RectTransform));
        confirm.transform.SetParent(card, false);
        var crt = (RectTransform)confirm.transform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = crt.offsetMax = Vector2.zero;
        confirm.AddComponent<Image>().color = new Color32(20, 27, 46, 250);
        var q = OHPopup.Text("Question", crt, "Reset for the next visitor?\n\n<size=26><color=#AEB8DA>All quest progress on this device is cleared and you go back to the home screen.</color></size>", 36, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(q.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(40, 0), new Vector2(-40, -60));
        Btn(crt, "Yes, reset", -60, Red, Cream, NewVisitor);
        Btn(crt, "Cancel", -160, Cream, Ink, () => confirm.SetActive(false));

        // confirm box for going back to the home screen (playtesters pressed it by accident)
        confirmHome = new GameObject("ConfirmHome", typeof(RectTransform));
        confirmHome.transform.SetParent(card, false);
        var hrt = (RectTransform)confirmHome.transform; hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one; hrt.offsetMin = hrt.offsetMax = Vector2.zero;
        confirmHome.AddComponent<Image>().color = new Color32(20, 27, 46, 250);
        var hq = OHPopup.Text("Question", hrt, "Are you sure?\n\n<size=26><color=#AEB8DA>You'll leave the game and go back to the home screen.</color></size>", 36, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(hq.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 1), new Vector2(40, 0), new Vector2(-40, -60));
        Btn(hrt, "Yes, go home", -60, Amber, Ink, () => { confirmHome.SetActive(false); BackToHome(); });
        Btn(hrt, "Cancel", -160, Cream, Ink, () => confirmHome.SetActive(false));
        confirmHome.SetActive(false);
    }

    Button Btn(Transform parent, string label, float y, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
    {
        var r = OHPopup.Rect(label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(460, 70));
        var img = r.gameObject.AddComponent<Image>();
        string sprPath = bg == Amber ? "PixelHUD/hud_btn_amber" : (bg == Red ? "PixelHUD/hud_btn_red" : "PixelHUD/hud_btn_cream");
        var spr = Resources.Load<Sprite>(sprPath);
        if (spr != null) { img.sprite = spr; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.25f; img.color = Color.white; }
        else img.color = bg;
        var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img; b.onClick.AddListener(onClick);
        var t = OHPopup.Text("Label", r, label, 30, fg, TextAlignmentOptions.Center);
        OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        t.fontStyle = FontStyles.Bold;
        return b;
    }

    (Slider, TextMeshProUGUI) BuildVolumeRow(Transform parent, string label, float y, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        // build a clean volume row with label slider track amber fill handle and percentage
        var row = OHPopup.Rect("Vol_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(460, 48));

        var lbl = OHPopup.Text("Label", row, label, 24, Cream, TextAlignmentOptions.MidlineLeft);
        OHPopup.Place(lbl.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0), new Vector2(96, 0));
        lbl.fontStyle = FontStyles.Bold;

        var valTxt = OHPopup.Text("Percent", row, Mathf.RoundToInt(initialValue * 100f) + "%", 22, Amber, TextAlignmentOptions.MidlineRight);
        OHPopup.Place(valTxt.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-78, 0), new Vector2(0, 0));
        valTxt.fontStyle = FontStyles.Bold;

        var sliderGo = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderGo.transform.SetParent(row, false);
        var srt = sliderGo.GetComponent<RectTransform>();
        srt.anchorMin = new Vector2(0, 0.5f);
        srt.anchorMax = new Vector2(1, 0.5f);
        srt.pivot = new Vector2(0.5f, 0.5f);
        srt.offsetMin = new Vector2(102, -14);
        srt.offsetMax = new Vector2(-84, 14);

        var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgGo.transform.SetParent(sliderGo.transform, false);
        var bgrt = bgGo.GetComponent<RectTransform>();
        bgrt.anchorMin = new Vector2(0, 0.25f);
        bgrt.anchorMax = new Vector2(1, 0.75f);
        bgrt.offsetMin = bgrt.offsetMax = Vector2.zero;
        bgGo.GetComponent<Image>().color = Track;

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderGo.transform, false);
        var fart = fillArea.GetComponent<RectTransform>();
        fart.anchorMin = new Vector2(0, 0.25f);
        fart.anchorMax = new Vector2(1, 0.75f);
        fart.offsetMin = fart.offsetMax = Vector2.zero;

        var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillGo.transform.SetParent(fillArea.transform, false);
        var frt = fillGo.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = frt.offsetMax = Vector2.zero;
        fillGo.GetComponent<Image>().color = Amber;

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(sliderGo.transform, false);
        var hart = handleArea.GetComponent<RectTransform>();
        hart.anchorMin = Vector2.zero;
        hart.anchorMax = Vector2.one;
        hart.offsetMin = new Vector2(10, 0);
        hart.offsetMax = new Vector2(-10, 0);

        var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleGo.transform.SetParent(handleArea.transform, false);
        var hrt = handleGo.GetComponent<RectTransform>();
        hrt.sizeDelta = new Vector2(22, 32);
        var himg = handleGo.GetComponent<Image>();
        himg.color = Cream;

        var sl = sliderGo.GetComponent<Slider>();
        sl.minValue = 0f;
        sl.maxValue = 1f;
        sl.direction = Slider.Direction.LeftToRight;
        sl.fillRect = frt;
        sl.handleRect = hrt;
        sl.targetGraphic = himg;
        sl.SetValueWithoutNotify(Mathf.Clamp01(initialValue));
        sl.onValueChanged.AddListener(onChanged);

        return (sl, valTxt);
    }
}
