using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// True while the player is typing in a text box (LLM chat, sign-up / login, ...), so game hotkeys
// (M map, H help, E talk, Esc pause, WASD walk) don't fire when those letters are typed.
public static class TypingGuard
{
    public static bool IsTyping
    {
        get
        {
            var es = EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            if (go == null) return false;
            var tmp = go.GetComponent<TMP_InputField>();
            if (tmp != null && tmp.isFocused) return true;
            var legacy = go.GetComponent<InputField>();
            return legacy != null && legacy.isFocused;
        }
    }
}
