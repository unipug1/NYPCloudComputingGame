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
    static readonly Color Amber = new Color32(245, 192, 74, 255), Navy = new Color32(20, 27, 46, 255);
    Image frame;
    Func<bool> available;
    Action show;
    float idleSeconds = 20f;
    float lastProgress;
    bool autoShown;
    GameObject button;
    Func<RectTransform> dockTo;      // optional: keeps the button next to whichever instruction box is showing
    Vector2 dockAnchor, dockPivot, dockPos;
    RectTransform dockedOn;
    Func<RectTransform, (Vector2 anchor, Vector2 pivot, Vector2 pos)> dockPlace;   // optional: a different spot per box

    public static MinigameHint Create(Transform canvas, Vector2 anchor, Vector2 pos, Func<bool> available, Action show, float idleSeconds = 20f)
    {
        var host = new GameObject("Hint", typeof(RectTransform));
        host.transform.SetParent(canvas, false);
        var h = host.AddComponent<MinigameHint>();
        h.available = available; h.show = show; h.idleSeconds = idleSeconds;
        h.lastProgress = Time.unscaledTime;

        // pixel-style button: amber frame + drop shadow, navy inside, a "?" badge and HINT
        var rt = OHPopup.Rect("Hint Button", host.transform, anchor, anchor, pos, new Vector2(176, 56));
        h.frame = rt.gameObject.AddComponent<Image>(); h.frame.color = Amber;
        var sh = rt.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, 0.55f); sh.effectDistance = new Vector2(5, -5);
        var fill = OHPopup.Rect("Fill", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fill.offsetMin = new Vector2(4, 4); fill.offsetMax = new Vector2(-4, -4);
        var fillImg = fill.gameObject.AddComponent<Image>(); fillImg.color = Color.white;
        var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = fillImg;
        var cb = b.colors;
        cb.normalColor = Navy; cb.highlightedColor = new Color32(44, 58, 98, 255); cb.selectedColor = Navy;
        cb.pressedColor = new Color32(70, 88, 140, 255); cb.fadeDuration = 0.08f;
        b.colors = cb;
        b.onClick.AddListener(h.Give);
        var badge = OHPopup.Rect("Badge", fill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(28, 0), new Vector2(34, 34));
        badge.gameObject.AddComponent<Image>().color = Amber;
        var q = OHPopup.Text("Q", badge, "?", 30, Navy, TextAlignmentOptions.Center);
        OHPopup.Place(q.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        q.fontStyle = FontStyles.Bold; q.raycastTarget = false;
        var l = OHPopup.Text("Label", fill, "HINT", 32, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, new Vector2(48, 0), new Vector2(-6, 0));
        l.fontStyle = FontStyles.Bold; l.characterSpacing = 6; l.raycastTarget = false;
        h.button = rt.gameObject;
        return h;
    }

    // put the button next to an instruction bar / text box (it moves with it).
    // anchor = point on the box, pivot = point of the button that sits there, pos = extra offset.
    public MinigameHint Dock(RectTransform box, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2? size = null)
        => Dock(() => box, anchor, pivot, pos, size);

    public MinigameHint Dock(Func<RectTransform> box, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2? size = null)
    {
        dockTo = box; dockAnchor = anchor; dockPivot = pivot; dockPos = pos;
        if (size.HasValue && button != null) ((RectTransform)button.transform).sizeDelta = size.Value;
        dockedOn = null;
        ApplyDock();
        return this;
    }

    // like Dock, but the spot can differ per box (e.g. one per minigame screen)
    public MinigameHint Dock(Func<RectTransform> box, Func<RectTransform, (Vector2 anchor, Vector2 pivot, Vector2 pos)> place, Vector2? size = null)
    {
        dockPlace = place;
        return Dock(box, Vector2.one, Vector2.one, Vector2.zero, size);
    }

    void ApplyDock()
    {
        if (dockTo == null || button == null) return;
        var box = dockTo();
        if (box == null || box == dockedOn) return;
        dockedOn = box;
        var rt = (RectTransform)button.transform;
        rt.SetParent(box, false);
        var (a, p, o) = dockPlace != null ? dockPlace(box) : (dockAnchor, dockPivot, dockPos);
        rt.anchorMin = rt.anchorMax = a;
        rt.pivot = p;
        rt.anchoredPosition = o;
        rt.localScale = Vector3.one;
        rt.SetAsLastSibling();
    }

    void OnDestroy() { if (button != null) Destroy(button); }

    public void Progress() { lastProgress = Time.unscaledTime; autoShown = false; }

    public void Give()
    {
        Progress();
        autoShown = true;        // don't pop up again by itself until they make progress
        if (button != null) StartCoroutine(Pulse((RectTransform)button.transform, 1));
        show?.Invoke();
    }

    void Update()
    {
        bool on = available == null || available();
        ApplyDock();
        if (button != null && button.activeSelf != on) button.SetActive(on);
        if (!on) { lastProgress = Time.unscaledTime; return; }
        float idle = Time.unscaledTime - lastProgress;
        // stuck for a while: the button gently glows + bobs to say "tap me", before the hint pops up by itself
        if (button != null && frame != null)
        {
            bool nudge = !autoShown && idle > idleSeconds * 0.5f;
            float w = nudge ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
            frame.color = Color.Lerp(Amber, Color.white, w * 0.6f);
            var t = button.transform;
            if (nudge) t.localScale = Vector3.one * (1f + 0.05f * w);
            else if (t.localScale != Vector3.one && !pulsing) t.localScale = Vector3.one;
        }
        if (!autoShown && idle > idleSeconds) { autoShown = true; show?.Invoke(); }
    }

    // makes something on screen pulse a few times so the eye goes to it
    static bool pulsing;
    public static IEnumerator Pulse(RectTransform rt, int times = 4)
    {
        if (rt == null) yield break;
        pulsing = true;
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
        pulsing = false;
    }
}
