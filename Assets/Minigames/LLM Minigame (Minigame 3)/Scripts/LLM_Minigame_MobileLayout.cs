using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// keeps the llm minigame layout identical to pc on mobile while hiding keyboard hotkey badges
public class LLM_Minigame_MobileLayout : MonoBehaviour
{
    private static bool editorForceMobile = false;

    public static bool IsMobileMode
    {
        get
        {
#if UNITY_EDITOR
            if (editorForceMobile) return true;
#endif
            return Application.isMobilePlatform || BuildFlavor.PhoneControls;
        }
    }

    [Header("optional scene references")]
    [SerializeField] private LLM_Minigame_UIController uiController;

    private readonly List<GameObject> hotkeyBadges = new List<GameObject>();
    private bool lastAppliedMobile = false;

    private void Awake()
    {
        ResolveReferences();
        ApplyLayout(true);
    }

    // the Phone (TAB) and History (CAPS) buttons: bigger, with a name on the key badge so it's clear what they do;
    // on phones the badge stays (name only, no key) instead of hiding
    const float SideButtonScale = 1.25f;

    private void LateUpdate()
    {
        bool mobile = IsMobileMode;
        PolishSideButton("Phone_Button", "TAB", mobile);
        PolishSideButton("Chat_Button", "CAPS", mobile);
    }

    private readonly Dictionary<string, GameObject> sideButtons = new Dictionary<string, GameObject>();

    private void PolishSideButton(string objName, string key, bool mobile)
    {
        if (!sideButtons.TryGetValue(objName, out var go) || go == null)
        {
            go = GameObject.Find(objName);
            if (go == null) return;
            sideButtons[objName] = go;
        }
        var t = go.transform;
        if (t.localScale.x != SideButtonScale) t.localScale = new Vector3(SideButtonScale, SideButtonScale, 1f);

        var badge = t.Find("Hotkey") as RectTransform;
        if (badge == null) return;
        if (!badge.gameObject.activeSelf) badge.gameObject.SetActive(true);
        var label = badge.GetComponentInChildren<TextMeshProUGUI>(true);
        if (label == null) return;

        string name = objName == "Chat_Button" ? "HISTORY" : "PHONE";
        var icon = t.Find("Icon") != null ? t.Find("Icon").GetComponent<Image>() : null;
        if (objName == "Phone_Button" && icon != null && icon.sprite != null && icon.sprite.name.Contains("clipboard")) name = "TYPE";
        string text = mobile ? name : key + "  " + name;
        if (label.text != text)
        {
            label.text = text;
            label.enableWordWrapping = false;
            if (label.fontSize < 17f) { label.enableAutoSizing = false; label.fontSize = 17f; }
            label.ForceMeshUpdate();
            badge.sizeDelta = new Vector2(Mathf.Max(72f, label.preferredWidth + 22f), badge.sizeDelta.y);
        }
    }

    private void Update()
    {
#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F11))
        {
            editorForceMobile = !editorForceMobile;
            ApplyLayout(true);
            if (uiController != null) uiController.RefreshPromptState();
        }
#endif

        if (lastAppliedMobile != IsMobileMode)
        {
            ApplyLayout(true);
        }
    }

    private void ResolveReferences()
    {
        if (uiController == null) uiController = FindFirstObjectByType<LLM_Minigame_UIController>();

        hotkeyBadges.Clear();
        CollectHotkeyChild("Phone_Button");
        CollectHotkeyChild("Chat_Button");
        CollectHotkeyChild("Send_Button");
        for (int i = 1; i <= 3; i++)
        {
            CollectHotkeyChild("Preset_Button_" + i);
        }
    }

    private void CollectHotkeyChild(string objName)
    {
        GameObject go = GameObject.Find(objName);
        if (go == null) return;
        Transform t = go.transform.Find("Hotkey");
        if (t != null) hotkeyBadges.Add(t.gameObject);
    }

    private void ApplyLayout(bool force)
    {
        if (!force && lastAppliedMobile == IsMobileMode) return;

        bool mobile = IsMobileMode;
        lastAppliedMobile = mobile;

        if (uiController != null)
        {
            uiController.SuppressHotkeyPrompt = mobile;
            if (mobile) uiController.UpdateHotkeyPrompt("");
        }

        for (int i = 0; i < hotkeyBadges.Count; i++)
        {
            if (hotkeyBadges[i] == null) continue;
            string owner = hotkeyBadges[i].transform.parent != null ? hotkeyBadges[i].transform.parent.name : "";
            if (owner == "Phone_Button" || owner == "Chat_Button") continue;     // these keep a name badge (LateUpdate)
            hotkeyBadges[i].SetActive(!mobile);
        }
    }
}
