using System.Collections.Generic;
using UnityEngine;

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
            if (hotkeyBadges[i] != null) hotkeyBadges[i].SetActive(!mobile);
        }
    }
}
