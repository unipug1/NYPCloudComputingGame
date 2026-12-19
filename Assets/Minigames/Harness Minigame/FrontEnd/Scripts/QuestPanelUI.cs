using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Quest list on the left of the screen. Reads QuestManager.Instance.quests, one row per quest:
//   normal  = available        -> click tracks it: a path on the floor leads you there (click again to stop)
//   done    = completed (blue, crossed out)
//   locked  = greyed out until the other quests are done (e.g. Harness)
// In the Hall of Fame (final minutes) the list shows the 5 SIT courses instead: click one to jump
// into that course's room and read its course card.
// Lives under GameSystems, so it survives scene changes and always shows current progress.
public class QuestPanelUI : MonoBehaviour
{
    [System.Serializable]
    public class QuestAction
    {
        public string questName;        // must match the name in QuestManager
        public UnityEvent onSelect;     // optional: runs INSTEAD of loading the quest's scene
    }

    [Header("Layout")]
    public RectTransform slider;        // moves left/right when collapsing (holds panel + tabs)
    public RectTransform panel;         // the quest panel image (height grows with quest count)
    public RectTransform rowContainer;
    public GameObject rowTemplate;      // inactive template row
    public GameObject collapseTab;
    public GameObject expandTab;
    public float rowSpacing = 76f;
    public float panelTopPadding = 136f;
    public float panelBottomPadding = 32f;
    public float collapsedOffset = -376f;

    [Header("Sprites")]
    public Sprite rowNormal;
    public Sprite rowDone;
    public Color lockedTint = new Color(0.55f, 0.55f, 0.6f, 1f);

    [Header("Actions")]
    public bool collapseWhenQuestStarts = true;
    public List<QuestAction> actions = new List<QuestAction>();

    readonly List<Row> rows = new List<Row>();
    readonly List<GameObject> courseRows = new List<GameObject>();
    readonly List<TMP_Text> courseLabels = new List<TMP_Text>();
    bool courseMode;
    const float PhoneScale = 1.2f;
    bool isCollapsed;
    public bool IsCollapsed => isCollapsed;
    float targetX, shownX;
    bool built;
    TMP_Text teleportHintText;

    class Row { public Quest quest; public Image img; public TMP_Text label; public GameObject cursor; public Coroutine flash; }

    void Start()
    {
        // resting expanded position is always zero on the left edge
        shownX = 0f;
        targetX = shownX;
        rowTemplate.SetActive(false);
        // phones: the whole list a bit bigger so it can be read on a small screen
        if (BuildFlavor.PhoneControls)
        {
            slider.localScale = new Vector3(PhoneScale, PhoneScale, 1);   // (the slide offsets already allow for this scale)
        }
        Build();
        Refresh();                                   // real quest names first, then measure them
        var questLabels = new List<TMP_Text>();
        foreach (var r in rows) if (r.label) questLabels.Add(r.label);
        MatchSize(questLabels, 18f, 30f);
        SetCollapsed(!InMap() || !CampusStoryDirector.IsQuestHudUnlocked, true);
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged += Refresh;
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.OnTrackChanged += Refresh;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static bool IsTracked(Row r) => QuestNavigator.Instance != null && QuestNavigator.Instance.TrackedQuest == r.quest.questName;

    void OnDestroy()
    {
        if (QuestManager.Instance != null) QuestManager.Instance.OnQuestsChanged -= Refresh;
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.OnTrackChanged -= Refresh;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    static bool InMap() =>
        QuestNavigator.Instance == null || SceneManager.GetActiveScene().name == QuestNavigator.Instance.mapSceneName;

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        // open quest menu automatically when returning to map from a minigame
        bool shouldOpen = InMap() && CampusStoryDirector.IsQuestHudUnlocked;
        SetCollapsed(!shouldOpen, true);
    }

    public void ResetForNewVisitor()
    {
        // always start a fresh visitor session with the quest menu closed
        SetCollapsed(true, true);
    }

    void OnEnable() { if (built) Refresh(); }

    void Build()
    {
        var qm = QuestManager.Instance;
        if (qm == null) { Debug.LogWarning("[QuestPanel] No QuestManager found."); return; }

        for (int i = 0; i < qm.quests.Count; i++)
        {
            var q = qm.quests[i];
            var go = Instantiate(rowTemplate, rowContainer);
            go.name = "Quest_" + q.questName;
            go.SetActive(true);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -i * rowSpacing);

            var row = new Row
            {
                quest = q,
                img = go.GetComponent<Image>(),
                label = go.GetComponentInChildren<TMP_Text>(true),
                cursor = go.transform.Find("Cursor") ? go.transform.Find("Cursor").gameObject : null
            };
            if (row.cursor) row.cursor.SetActive(false);

            var trig = go.AddComponent<EventTrigger>();
            AddTrigger(trig, EventTriggerType.PointerEnter, () => { if (row.cursor && qm.IsUnlocked(row.quest)) row.cursor.SetActive(true); });
            AddTrigger(trig, EventTriggerType.PointerExit, () => { if (row.cursor) row.cursor.SetActive(IsTracked(row)); });

            go.GetComponent<Button>().onClick.AddListener(() => Select(row));
            rows.Add(row);
        }

        panel.sizeDelta = new Vector2(panel.sizeDelta.x, panelTopPadding + qm.quests.Count * rowSpacing + panelBottomPadding + 28f);
        EnsureTeleportHint();
        BuildCourses();
        built = true;
        Refresh();
    }

    void EnsureTeleportHint()
    {
        if (panel == null || teleportHintText != null) return;
        Transform existing = panel.Find("TeleportHintText");
        if (existing != null)
        {
            teleportHintText = existing.GetComponent<TMP_Text>();
        }
        else
        {
            teleportHintText = OHPopup.Text("TeleportHintText", panel, "Click a quest to teleport", 17, new Color32(255, 224, 110, 235), TextAlignmentOptions.Center);
            var rt = teleportHintText.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(16f, 14f);
            rt.offsetMax = new Vector2(-16f, 44f);
            teleportHintText.fontStyle = FontStyles.Bold;
            teleportHintText.raycastTarget = false;
        }
    }

    // ---------------- Hall of Fame: course list ----------------
    void BuildCourses()
    {
        for (int i = 0; i < OHContent.Courses.Length; i++)
        {
            var c = OHContent.Courses[i];
            int index = i;
            var go = Instantiate(rowTemplate, rowContainer);
            go.name = "Course_" + c.code;
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -i * rowSpacing);
            var img = go.GetComponent<Image>(); if (img) { img.sprite = rowNormal; img.color = Color.white; }
            var label = go.GetComponentInChildren<TMP_Text>(true);
            if (label) { label.text = c.name + " <b>(" + c.code + ")</b>"; label.color = new Color32(20, 24, 40, 255); }
            var cursorT = go.transform.Find("Cursor");
            var cursor = cursorT ? cursorT.gameObject : null;
            if (cursor) cursor.SetActive(false);
            var trig = go.AddComponent<EventTrigger>();
            AddTrigger(trig, EventTriggerType.PointerEnter, () => { if (cursor) cursor.SetActive(true); });
            AddTrigger(trig, EventTriggerType.PointerExit, () => { if (cursor) cursor.SetActive(false); });
            go.GetComponent<Button>().onClick.AddListener(() => GoToCourse(index));
            go.SetActive(false);
            courseRows.Add(go);
            if (label) courseLabels.Add(label);
        }
    }

    void SetCourseMode(bool on)
    {
        courseMode = on;
        foreach (var r in rows) if (r.img) r.img.gameObject.SetActive(!on);
        foreach (var c in courseRows) if (c) c.SetActive(on);
        int count = on ? courseRows.Count : rows.Count;
        panel.sizeDelta = new Vector2(panel.sizeDelta.x, panelTopPadding + count * rowSpacing + panelBottomPadding + 28f);
        if (teleportHintText != null)
            teleportHintText.text = on ? "Pick a course to visit" : (MobileControls.IsMobileActive ? "Tap a quest to teleport" : "Click a quest to teleport");
        if (on)
        {
            SetCollapsed(false, false);
            MatchSize(courseLabels, 20f, 28f);
            if (QuestNavigator.Instance != null) QuestNavigator.Instance.ShowBanner("Pick a course on the left to visit its room!");
        }
        else Refresh();
    }

    // one text size for every row in a list: the biggest size at which the longest name still fits
    // (names may wrap onto 2 lines). Autosize per row made each row a different size.
    static void MatchSize(List<TMP_Text> labels, float min, float max)
    {
        float size = max;
        foreach (var l in labels)
        {
            if (l == null) continue;
            l.textWrappingMode = TextWrappingModes.Normal;
            l.overflowMode = TextOverflowModes.Overflow;
            l.lineSpacing = -18f;
            l.enableAutoSizing = true; l.fontSizeMin = min; l.fontSizeMax = max;
            l.ForceMeshUpdate();
            size = Mathf.Min(size, l.fontSize);
        }
        size = Mathf.Max(min, size - 2f);           // a little room for the bold (followed) and crossed-out versions
        foreach (var l in labels)
        {
            if (l == null) continue;
            l.enableAutoSizing = false; l.fontSize = size;
        }
    }

    // jump next to the course's student in its room, then open the course card
    void GoToCourse(int i)
    {
        var c = OHContent.Courses[i];
        var booth = GameObject.Find("Booth - " + c.name);
        var prop = GameObject.Find("Course - " + c.code);
        var at = booth != null ? booth : prop;
        if (at == null) { if (QuestNavigator.Instance != null) QuestNavigator.Instance.ShowBanner(c.name + " - room not built yet"); return; }
        PlayerTeleport.To(at.transform.position + new Vector3(0, -1.2f, 0), c.name + " (" + c.code + ")", true);
        var info = prop != null ? prop.GetComponent<InfoPoint>() : null;
        if (info != null) StartCoroutine(OpenCardSoon(info));
    }

    IEnumerator OpenCardSoon(InfoPoint info)
    {
        yield return new WaitForSecondsRealtime(1.1f);      // after the teleport wipe
        if (info != null && !OHPopup.IsOpen) info.Open();
    }

    static void AddTrigger(EventTrigger t, EventTriggerType type, UnityAction a)
    {
        var e = new EventTrigger.Entry { eventID = type };
        e.callback.AddListener(_ => a());
        t.triggers.Add(e);
    }

    void Select(Row row)
    {
        if (ScreenFader.IsTransitioning) return;
        if (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning) return;
        CampusStoryDirector.DismissQuestOpenPrompt();
        if (!CampusStoryDirector.IsFullTeleportUnlocked)
        {
            Flash(row, "Talk to Nimbus in the lobby first!");
            return;
        }
        var qm = QuestManager.Instance;
        if (qm == null) return;

        if (!qm.IsUnlocked(row.quest)) { Flash(row, "Clear the other quests first!"); return; }

        var act = actions.Find(a => a.questName == row.quest.questName);
        if (act != null && act.onSelect != null && act.onSelect.GetPersistentEventCount() > 0)
        {
            if (collapseWhenQuestStarts) SetCollapsed(true, false);
            act.onSelect.Invoke();
            return;
        }

        // track it (path guide) - or teleport, if QuestNavigator.teleportOnSelect is on
        if (collapseWhenQuestStarts) SetCollapsed(true, false);
        if (QuestNavigator.Instance != null) QuestNavigator.Instance.GoToQuest(row.quest.questName);
    }

    void Flash(Row row, string msg)
    {
        if (row.flash != null) StopCoroutine(row.flash);
        row.flash = StartCoroutine(FlashRoutine(row, msg));
    }

    IEnumerator FlashRoutine(Row row, string msg)
    {
        row.label.text = msg;
        yield return new WaitForSecondsRealtime(1.5f);
        row.flash = null;
        Refresh();
    }

    // shorter names on the list so the text can be bigger (the quest keeps its real name everywhere else)
    static string Shown(string questName) => QuestManager.Shown(questName);

    public void Refresh()
    {
        var qm = QuestManager.Instance;
        if (qm == null) return;
        foreach (var r in rows)
        {
            bool done = r.quest.completed;
            bool locked = !qm.IsUnlocked(r.quest);
            r.img.sprite = done ? rowDone : rowNormal;
            r.img.color = locked ? lockedTint : Color.white;
            bool tracked = IsTracked(r);
            if (r.cursor) r.cursor.SetActive(tracked);      // arrow stays on the quest you're following
            string name = Shown(r.quest.questName) + (QuestManager.IsOptional(r.quest) ? " <size=70%>BONUS</size>" : "");
            if (r.flash == null)
                r.label.text = done ? "<s>" + name + "</s>"
                             : tracked ? "<b>" + name + "</b>"
                                                          : name;
            r.label.color = done ? new Color32(168, 238, 205, 255) : locked ? new Color32(60, 62, 75, 255) : new Color32(20, 24, 40, 255);
        }
    }

    // ---------------- collapse / expand ----------------
    public void Collapse()
    {
        if (ScreenFader.IsTransitioning || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)) return;
        SetCollapsed(true, false);
    }
    public void Expand()
    {
        if (ScreenFader.IsTransitioning || (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)) return;
        CampusStoryDirector.DismissQuestOpenPrompt();
        SetCollapsed(false, false);
    }

    void SetCollapsed(bool collapsed, bool instant)
    {
        isCollapsed = collapsed;
        float scaleX = slider != null ? Mathf.Max(0.5f, slider.localScale.x) : 1f;
        targetX = collapsed ? shownX + collapsedOffset * scaleX : shownX;
        collapseTab.SetActive(!collapsed);
        expandTab.SetActive(collapsed);
        if (instant && slider != null) slider.anchoredPosition = new Vector2(targetX, slider.anchoredPosition.y);
    }

    public void RevealCollapsedFromLeft()
    {
        // force quest menu into collapsed hidden mode before sliding the tab and callout into view
        SetCollapsed(true, true);
        if (slider != null)
        {
            if (!slider.gameObject.activeSelf) slider.gameObject.SetActive(true);
            float scaleX = Mathf.Max(0.5f, slider.localScale.x);
            slider.anchoredPosition = new Vector2(-540f * scaleX, slider.anchoredPosition.y);
            targetX = collapsedOffset * scaleX;
        }
    }

    void Update()
    {
        if (built && EndGameFlow.HallLocked != courseMode) SetCourseMode(EndGameFlow.HallLocked);
        if (teleportHintText != null && !courseMode)
        {
            string expected = MobileControls.IsMobileActive ? "Tap a quest to teleport" : "Click a quest to teleport";
            if (teleportHintText.text != expected) teleportHintText.text = expected;
        }
        if (slider == null) return;

        float scaleX = Mathf.Max(0.5f, slider.localScale.x);
        float desiredX;
        if (!CampusStoryDirector.IsQuestHudUnlocked)
        {
            if (!isCollapsed) SetCollapsed(true, true);
            desiredX = -540f * scaleX;
        }
        else
        {
            desiredX = isCollapsed ? collapsedOffset * scaleX : 0f;
        }
        targetX = desiredX;

        var p = slider.anchoredPosition;
        if (!Mathf.Approximately(p.x, targetX))
            slider.anchoredPosition = new Vector2(Mathf.MoveTowards(p.x, targetX, 2400f * Time.unscaledDeltaTime), p.y);
    }
}
