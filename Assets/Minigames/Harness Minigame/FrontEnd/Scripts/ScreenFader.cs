using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Screen transitions. Lives on GameSystems (survives scene changes), drawn above everything.
//   Teleport on the map  -> crisp 320x180 pixel diamond wipe to navy and back
//   Change scene         -> pixel diamond wipe IN -> hold with bobbing NYP Cloud emblem + Loading... -> pixel diamond wipe OUT
public class ScreenFader : MonoBehaviour
{
    public static ScreenFader Instance;

    [Header("Built by Tools > Front End > Build")]
    public CanvasGroup group;          // whole overlay (alpha 0..1, blocks clicks while showing)
    public Image solid;                // full-screen transition wipe image
    public RectTransform sky;          // legacy home background (hidden when pixel wipe is active)
    public TMP_Text label;             // "Loading ..." line
    public GameObject labelBand;       // dark strip behind the line

    [Header("Timing (seconds)")]
    public float teleportOut = 0.25f;
    public float teleportIn = 0.30f;
    public float sceneOut = 0.45f;
    public float sceneIn = 0.50f;
    public float minHold = 0.45f;      // keep emblem + loading text visible cleanly after load

    public bool Busy { get; private set; }
    public static bool IsTransitioning => Instance != null && Instance.Busy;

    Material pixelWipeMat;
    Image transitionEmblem;
    static readonly int PropProgress = Shader.PropertyToID("_Progress");
    static readonly int PropAspect   = Shader.PropertyToID("_CanvasAspect");

    void Awake()
    {
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
        EnsurePixelWipeMaterial();
        EnsureTransitionEmblem();
        EnsureTopSorting();
        Hide();
    }

    void EnsureTopSorting()
    {
        if (group == null) return;
        var c = group.GetComponent<Canvas>();
        if (c == null) c = group.GetComponentInParent<Canvas>();
        if (c != null)
        {
            c.overrideSorting = true;
            c.sortingOrder = Mathf.Max(c.sortingOrder, 500);
        }
        group.transform.SetAsLastSibling();
    }

    void EnsureTransitionEmblem()
    {
        if (transitionEmblem != null || group == null) return;
        var spr = Resources.Load<Sprite>("PixelHUD/hud_transition_emblem");
        if (spr == null) return;
        var go = new GameObject("TransitionEmblem", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(group.transform, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(256f, 192f);
        rt.anchoredPosition = new Vector2(0f, 84f);
        transitionEmblem = go.GetComponent<Image>();
        transitionEmblem.sprite = spr;
        transitionEmblem.preserveAspect = true;
        transitionEmblem.raycastTarget = false;
        go.SetActive(false);
    }

    void EnsurePixelWipeMaterial()
    {
        if (pixelWipeMat != null) return;
        var template = Resources.Load<Material>("PixelHUD/PixelGridTransitionMat");
        if (template != null)
        {
            pixelWipeMat = new Material(template);
            return;
        }
        Shader sh = Shader.Find("UI/Pixel Grid Transition");
        if (sh == null) sh = Shader.Find("UI/Chevron Wipe");
        if (sh != null) pixelWipeMat = new Material(sh);
    }

    void OnDestroy()
    {
        if (pixelWipeMat != null) Destroy(pixelWipeMat);
    }

    void Hide()
    {
        if (group == null) return;
        if (transitionEmblem) transitionEmblem.gameObject.SetActive(false);
        if (labelBand) labelBand.SetActive(false);
        if (label) label.gameObject.SetActive(false);
        group.alpha = 0; group.blocksRaycasts = false;
        group.gameObject.SetActive(false);
    }

    // ---------------- teleport (same scene) ----------------
    public void Teleport(Action move)
    {
        if (group == null) { move?.Invoke(); return; }
        if (Busy) return;
        // lock gameplay input immediately without freezing time scale
        Busy = true;
        StartCoroutine(TeleportRoutine(move));
    }

    IEnumerator TeleportRoutine(Action move)
    {
        Busy = true;
        Show(skyStyle: false, null);
        yield return Fade(0, 1, Mathf.Max(0.28f, teleportOut));
        move?.Invoke();
        yield return null;
        yield return Fade(1, 0, Mathf.Max(0.32f, teleportIn));
        Hide();
        Busy = false;
    }

    bool coverActive;
    string queuedScene;
    string queuedSceneText;

    // ---------------- cover / uncover without loading (e.g. home screen -> game) ----------------
    public void Cover(Action whileCovered)
    {
        if (group == null) { whileCovered?.Invoke(); return; }
        if (Busy) { whileCovered?.Invoke(); return; }
        Busy = true;
        StartCoroutine(CoverRoutine(whileCovered));
    }

    IEnumerator CoverRoutine(Action whileCovered)
    {
        Busy = true;
        coverActive = true;
        queuedScene = null;
        queuedSceneText = null;
        Show(skyStyle: false, null);
        GameAudio.PlayTransitionIn();
        yield return Fade(0, 1, Mathf.Max(0.30f, teleportOut));
        whileCovered?.Invoke();
        yield return null;
        coverActive = false;

        // if skipping dialogue triggered a minigame scene load keep the wipe closed and load right away
        if (!string.IsNullOrEmpty(queuedScene))
        {
            string nextScene = queuedScene;
            string nextText = queuedSceneText;
            queuedScene = null;
            queuedSceneText = null;
            yield return LoadFromCoveredRoutine(nextScene, nextText);
            yield break;
        }

        yield return Fade(1, 0, Mathf.Max(0.45f, sceneIn));
        Hide();
        Busy = false;
    }

    // ---------------- scene change ----------------
    public void LoadScene(string scene, string text)
    {
        if (group == null) { SceneManager.LoadScene(scene); return; }
        if (coverActive)
        {
            queuedScene = scene;
            queuedSceneText = text;
            return;
        }
        if (Busy) return;
        // lock gameplay input immediately during scene change without pausing time
        Busy = true;
        StartCoroutine(LoadRoutine(scene, text));
    }

    IEnumerator LoadFromCoveredRoutine(string scene, string text)
    {
        baseText = text ?? "";
        var op = SceneManager.LoadSceneAsync(scene);
        float loadElapsed = 0f;
        bool showedLoadingUi = false;
        while (!op.isDone)
        {
            loadElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            // only show loading emblem and text if loading actually takes noticeable time like on slower mobile
            if (!showedLoadingUi && loadElapsed > 0.35f && baseText.Length > 0)
            {
                showedLoadingUi = true;
                if (label != null) label.text = baseText;
                if (labelBand != null) labelBand.SetActive(true);
                if (label != null) label.gameObject.SetActive(true);
                if (transitionEmblem != null)
                {
                    transitionEmblem.transform.SetAsLastSibling();
                    transitionEmblem.gameObject.SetActive(true);
                }
            }
            if (showedLoadingUi) Animate();
            yield return null;
        }

        yield return null;
        yield return Fade(1, 0, 0.26f);
        Hide();
        Busy = false;
    }

    IEnumerator LoadRoutine(string scene, string text)
    {
        Busy = true;
        Show(skyStyle: false, text);
        GameAudio.PlayTransitionIn();
        // quick pixel diamond wipe in
        yield return Fade(0, 1, 0.24f);

        // load scene asynchronously and only show loading text if it takes longer than 0.35s
        var op = SceneManager.LoadSceneAsync(scene);
        float loadElapsed = 0f;
        bool showedLoadingUi = false;
        while (!op.isDone)
        {
            loadElapsed += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            if (!showedLoadingUi && loadElapsed > 0.35f && baseText.Length > 0)
            {
                showedLoadingUi = true;
                if (label != null) label.text = baseText;
                if (labelBand != null) labelBand.SetActive(true);
                if (label != null) label.gameObject.SetActive(true);
                if (transitionEmblem != null)
                {
                    transitionEmblem.transform.SetAsLastSibling();
                    transitionEmblem.gameObject.SetActive(true);
                }
            }
            if (showedLoadingUi) Animate();
            yield return null;
        }

        yield return null;

        // quick pixel diamond wipe out with zero artificial hold delay
        yield return Fade(1, 0, 0.26f);
        Hide();
        Busy = false;
    }

    // ---------------- pieces ----------------
    void Show(bool skyStyle, string text)
    {
        EnsurePixelWipeMaterial();
        EnsureTransitionEmblem();
        EnsureTopSorting();
        group.gameObject.SetActive(true);
        group.blocksRaycasts = true;
        if (solid != null)
        {
            solid.gameObject.SetActive(true);
            solid.enabled = true;
            if (pixelWipeMat != null)
            {
                solid.material = pixelWipeMat;
                solid.color = Color.white;
                pixelWipeMat.SetFloat(PropAspect, Screen.width / Mathf.Max(1f, (float)Screen.height));
                pixelWipeMat.SetFloat(PropProgress, 0f);
                solid.SetMaterialDirty();
            }
        }
        if (sky) sky.gameObject.SetActive(false);
        baseText = text ?? "";
        bool showLabel = skyStyle && baseText.Length > 0;
        if (labelBand) labelBand.SetActive(false);
        if (label) { label.gameObject.SetActive(false); label.text = baseText; }
        if (transitionEmblem) transitionEmblem.gameObject.SetActive(false);
        pendingShowLabel = showLabel;
    }

    bool pendingShowLabel;
    string baseText = "";

    void Animate()
    {
        if (label && label.gameObject.activeSelf)
            label.text = baseText + new string('.', 1 + (int)(Time.unscaledTime * 3f) % 3);
        if (transitionEmblem && transitionEmblem.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 5f) * 8f;
            transitionEmblem.rectTransform.anchoredPosition = new Vector2(0f, 84f + bob);
        }
    }

    IEnumerator Fade(float from, float to, float seconds)
    {
        bool closing = to > from;
        if (pixelWipeMat != null && solid != null)
        {
            group.alpha = 1f;
            float pStart = closing ? 0f : 1f;
            float pEnd   = closing ? 1f : 2f;
            if (!closing)
            {
                if (labelBand) labelBand.SetActive(false);
                if (label) label.gameObject.SetActive(false);
                if (transitionEmblem) transitionEmblem.gameObject.SetActive(false);
            }
            pixelWipeMat.SetFloat(PropAspect, Screen.width / Mathf.Max(1f, (float)Screen.height));
            pixelWipeMat.SetFloat(PropProgress, pStart);
            solid.SetMaterialDirty();

            float t = 0f;
            float dur = Mathf.Max(0.28f, seconds);
            while (t < dur)
            {
                // Clamp dt to 33ms so scene-load stalls NEVER skip the outward wipe!
                t += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
                float k = Mathf.Clamp01(t / dur);
                pixelWipeMat.SetFloat(PropProgress, Mathf.Lerp(pStart, pEnd, k));
                Animate();
                yield return null;
            }
            pixelWipeMat.SetFloat(PropProgress, pEnd);
            if (closing && pendingShowLabel)
            {
                if (labelBand) labelBand.SetActive(true);
                if (label) label.gameObject.SetActive(true);
                if (transitionEmblem)
                {
                    transitionEmblem.transform.SetAsLastSibling();
                    transitionEmblem.gameObject.SetActive(true);
                }
            }
            yield break;
        }

        float ft = 0;
        while (ft < seconds)
        {
            ft += Mathf.Min(Time.unscaledDeltaTime, 0.033f);
            float k = Mathf.Clamp01(ft / seconds);
            k = k * k * (3f - 2f * k);
            group.alpha = Mathf.Lerp(from, to, k);
            Animate();
            yield return null;
        }
        group.alpha = to;
    }
}
