using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// A "? HINT" button for a minigame screen, for new players who don't know what to do.
// It also gives the hint by itself if the player is stuck (no progress for 'idleSeconds').
// The game decides what the hint says/highlights (show) and when the button is shown (available);
// it calls Progress() whenever the player gets something right.
public class MinigameHint : MonoBehaviour
{
    Func<bool> available;
    Action show;
    float idleSeconds = 20f;
    float lastProgress;
    bool autoShown;
    GameObject button;

    public static MinigameHint Create(Transform canvas, Vector2 anchor, Vector2 pos, Func<bool> available, Action show, float idleSeconds = 20f)
    {
        var host = new GameObject("Hint", typeof(RectTransform));
        host.transform.SetParent(canvas, false);
        var h = host.AddComponent<MinigameHint>();
        h.available = available; h.show = show; h.idleSeconds = idleSeconds;
        h.lastProgress = Time.unscaledTime;

        var rt = OHPopup.Rect("Hint Button", host.transform, anchor, anchor, pos, new Vector2(210, 74));
        var img = rt.gameObject.AddComponent<Image>(); img.color = new Color32(245, 192, 74, 255);
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = img;
        b.onClick.AddListener(h.Give);
        var l = OHPopup.Text("Label", rt, "?  HINT", 32, new Color32(11, 15, 28, 255), TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        l.fontStyle = FontStyles.Bold;
        h.button = rt.gameObject;
        return h;
    }

    public void Progress() { lastProgress = Time.unscaledTime; autoShown = false; }

    public void Give()
    {
        Progress();
        autoShown = true;        // don't pop up again by itself until they make progress
        show?.Invoke();
    }

    void Update()
    {
        bool on = available == null || available();
        if (button != null && button.activeSelf != on) button.SetActive(on);
        if (!on) { lastProgress = Time.unscaledTime; return; }
        if (!autoShown && Time.unscaledTime - lastProgress > idleSeconds) { autoShown = true; show?.Invoke(); }
    }

    // makes something on screen pulse a few times so the eye goes to it
    public static IEnumerator Pulse(RectTransform rt, int times = 4)
    {
        if (rt == null) yield break;
        var baseScale = Vector3.one;
        for (int i = 0; i < times; i++)
        {
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.35f)
            {
                if (rt == null) yield break;
                rt.localScale = baseScale * (1f + 0.14f * Mathf.Sin(t * Mathf.PI));
                yield return null;
            }
        }
        if (rt != null) rt.localScale = baseScale;
    }
}
