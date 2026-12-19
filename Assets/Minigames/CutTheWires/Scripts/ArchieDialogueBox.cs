using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// persona style portrait dialogue box for archie intro and outro lines
public class ArchieDialogueBox : MonoBehaviour
{
    static readonly Color DimBg = new Color(0.03f, 0.05f, 0.11f, 0.52f);
    static readonly Color BoxNavy = new Color32(20, 27, 46, 252);
    static readonly Color Gold = new Color32(245, 192, 74, 255);
    static readonly Color Cream = new Color32(251, 246, 233, 255);
    static readonly Color ShadowGrey = new Color32(72, 78, 96, 210);

    public bool IsOpen { get; private set; }

    GameObject root;
    RectTransform boxRect;
    RectTransform portraitRect;
    RectTransform shadowRect;
    RectTransform arrowRect;
    Image portraitImg;
    Image shadowImg;
    Image arrowImg;
    TextMeshProUGUI speakerText;
    TextMeshProUGUI bodyText;

    Sprite[] blinkFrames = new Sprite[3];
    Sprite talkFrame;
    AudioSource voiceSource;
    AudioClip blipClip;

    string[] activeLines;
    int lineIndex;
    bool typing;
    bool skipRequested;
    bool advanceRequested;
    Action onComplete;
    Coroutine sequenceRoutine;
    Coroutine blinkRoutine;
    Vector2 arrowBasePos;

    public static ArchieDialogueBox Create(Transform canvasParent, TMP_FontAsset headFont, TMP_FontAsset bodyFont, AudioSource sfxSource, AudioClip voiceBlip)
    {
        var host = new GameObject("ArchieDialogueOverlay", typeof(RectTransform));
        host.transform.SetParent(canvasParent, false);
        var hostRt = (RectTransform)host.transform;
        hostRt.anchorMin = Vector2.zero;
        hostRt.anchorMax = Vector2.one;
        hostRt.offsetMin = Vector2.zero;
        hostRt.offsetMax = Vector2.zero;

        var dlg = host.AddComponent<ArchieDialogueBox>();
        dlg.root = host;
        dlg.voiceSource = sfxSource;
        dlg.blipClip = voiceBlip;
        dlg.LoadAssets();
        dlg.BuildVisuals(hostRt, headFont, bodyFont);
        host.SetActive(false);
        return dlg;
    }

    void LoadAssets()
    {
        blinkFrames[0] = Resources.Load<Sprite>("DialoguePortraits/file_transfer_0");
        blinkFrames[1] = Resources.Load<Sprite>("DialoguePortraits/file_transfer_1");
        blinkFrames[2] = Resources.Load<Sprite>("DialoguePortraits/file_transfer_2");
        talkFrame = Resources.Load<Sprite>("DialoguePortraits/file_transfer_talk");
        if (talkFrame == null) talkFrame = blinkFrames[0];
    }

    void BuildVisuals(RectTransform parent, TMP_FontAsset headFont, TMP_FontAsset bodyFont)
    {
        // subtle click catcher backdrop
        var bgImg = parent.gameObject.AddComponent<Image>();
        bgImg.color = DimBg;
        var bgBtn = parent.gameObject.AddComponent<Button>();
        bgBtn.transition = Selectable.Transition.None;
        bgBtn.onClick.AddListener(OnTapOrConfirm);

        // bottom left frameless portrait shadow
        var shGo = new GameObject("PortraitShadow", typeof(RectTransform), typeof(Image));
        shGo.transform.SetParent(parent, false);
        shadowRect = (RectTransform)shGo.transform;
        shadowRect.anchorMin = new Vector2(0f, 0f);
        shadowRect.anchorMax = new Vector2(0f, 0f);
        shadowRect.pivot = new Vector2(0f, 0f);
        shadowRect.anchoredPosition = new Vector2(16f, 0f);
        shadowRect.sizeDelta = new Vector2(410f, 410f);
        shadowImg = shGo.GetComponent<Image>();
        shadowImg.sprite = blinkFrames[0];
        shadowImg.preserveAspect = true;
        shadowImg.color = ShadowGrey;
        shadowImg.raycastTarget = false;

        // bottom left frameless portrait flush to bottom edge
        var pGo = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
        pGo.transform.SetParent(parent, false);
        portraitRect = (RectTransform)pGo.transform;
        portraitRect.anchorMin = new Vector2(0f, 0f);
        portraitRect.anchorMax = new Vector2(0f, 0f);
        portraitRect.pivot = new Vector2(0f, 0f);
        portraitRect.anchoredPosition = new Vector2(28f, 0f);
        portraitRect.sizeDelta = new Vector2(410f, 410f);
        portraitImg = pGo.GetComponent<Image>();
        portraitImg.sprite = blinkFrames[0];
        portraitImg.preserveAspect = true;
        portraitImg.color = Color.white;
        portraitImg.raycastTarget = false;

        // dialogue box to the right of portrait
        var boxGo = new GameObject("DialogueBox", typeof(RectTransform), typeof(Image));
        boxGo.transform.SetParent(parent, false);
        boxRect = (RectTransform)boxGo.transform;
        boxRect.anchorMin = new Vector2(0f, 0f);
        boxRect.anchorMax = new Vector2(1f, 0f);
        boxRect.pivot = new Vector2(0.5f, 0f);
        boxRect.offsetMin = new Vector2(430f, 24f);
        boxRect.offsetMax = new Vector2(-36f, 250f);

        var boxImg = boxGo.GetComponent<Image>();
        Sprite boxSprite = Resources.Load<Sprite>("PixelHUD/hud_dialogue_box");
        if (boxSprite == null) boxSprite = Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        if (boxSprite != null)
        {
            boxImg.sprite = boxSprite;
            boxImg.type = Image.Type.Sliced;
            boxImg.color = Color.white;
        }
        else
        {
            boxImg.color = BoxNavy;
        }
        boxImg.raycastTarget = false;

        // speaker name
        var spGo = new GameObject("Speaker", typeof(RectTransform));
        spGo.transform.SetParent(boxRect, false);
        speakerText = spGo.AddComponent<TextMeshProUGUI>();
        speakerText.text = "Archie";
        speakerText.fontSize = 30f;
        speakerText.color = Gold;
        speakerText.alignment = TextAlignmentOptions.TopLeft;
        speakerText.raycastTarget = false;
        if (headFont != null) speakerText.font = headFont;
        var spRt = speakerText.rectTransform;
        spRt.anchorMin = new Vector2(0f, 1f);
        spRt.anchorMax = new Vector2(1f, 1f);
        spRt.pivot = new Vector2(0f, 1f);
        spRt.offsetMin = new Vector2(36f, -68f);
        spRt.offsetMax = new Vector2(-36f, -24f);

        // dialogue body
        var bodyGo = new GameObject("Body", typeof(RectTransform));
        bodyGo.transform.SetParent(boxRect, false);
        bodyText = bodyGo.AddComponent<TextMeshProUGUI>();
        bodyText.text = "";
        bodyText.fontSize = 34f;
        bodyText.color = Cream;
        bodyText.alignment = TextAlignmentOptions.TopLeft;
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.raycastTarget = false;
        if (bodyFont != null) bodyText.font = bodyFont;
        var bRt = bodyText.rectTransform;
        bRt.anchorMin = new Vector2(0f, 0f);
        bRt.anchorMax = new Vector2(1f, 1f);
        bRt.offsetMin = new Vector2(36f, 34f);
        bRt.offsetMax = new Vector2(-78f, -74f);

        // bobbing continue arrow at bottom right
        var arrGo = new GameObject("ContinueArrow", typeof(RectTransform), typeof(Image));
        arrGo.transform.SetParent(boxRect, false);
        arrowRect = (RectTransform)arrGo.transform;
        arrowRect.anchorMin = new Vector2(1f, 0f);
        arrowRect.anchorMax = new Vector2(1f, 0f);
        arrowRect.pivot = new Vector2(1f, 0f);
        arrowBasePos = new Vector2(-28f, 24f);
        arrowRect.anchoredPosition = arrowBasePos;
        arrowRect.sizeDelta = new Vector2(28f, 22f);
        arrowImg = arrGo.GetComponent<Image>();
        Sprite arrSprite = Resources.Load<Sprite>("PixelHUD/pixel_continue_arrow");
        if (arrSprite != null)
        {
            arrowImg.sprite = arrSprite;
            arrowImg.preserveAspect = true;
            arrowImg.color = Color.white;
        }
        else
        {
            arrowImg.color = Gold;
        }
        arrowImg.raycastTarget = false;
        arrGo.SetActive(false);
    }

    public void Show(string[] lines, Action onDone)
    {
        if (lines == null || lines.Length == 0)
        {
            onDone?.Invoke();
            return;
        }

        activeLines = lines;
        onComplete = onDone;
        lineIndex = 0;
        IsOpen = true;
        root.SetActive(true);
        root.transform.SetAsLastSibling();

        if (sequenceRoutine != null) StopCoroutine(sequenceRoutine);
        if (blinkRoutine != null) StopCoroutine(blinkRoutine);
        sequenceRoutine = StartCoroutine(RunSequence());
        blinkRoutine = StartCoroutine(RunBlinkLoop());
    }

    void Update()
    {
        if (!IsOpen) return;

        if (arrowRect != null && arrowRect.gameObject.activeSelf)
        {
            float bob = Mathf.Sin(Time.unscaledTime * 7f) * 4f;
            arrowRect.anchoredPosition = arrowBasePos + new Vector2(0f, bob);
        }

        bool keyHit = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.eKey.wasPressedThisFrame))
            keyHit = true;
#else
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.E))
            keyHit = true;
#endif
        if (keyHit) OnTapOrConfirm();
    }

    void OnTapOrConfirm()
    {
        if (!IsOpen) return;
        if (typing) skipRequested = true;
        else advanceRequested = true;
    }

    void SetPortraitSprite(Sprite s)
    {
        if (s == null) return;
        if (portraitImg != null) portraitImg.sprite = s;
        if (shadowImg != null) shadowImg.sprite = s;
    }

    IEnumerator RunSequence()
    {
        // slide portrait and dialogue box smoothly from bottom
        float dur = 0.22f;
        float t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / dur), 3f);
            float yOff = Mathf.Lerp(-260f, 0f, k);
            portraitRect.anchoredPosition = new Vector2(28f, yOff);
            shadowRect.anchoredPosition = new Vector2(16f, yOff);
            boxRect.anchoredPosition = new Vector2(boxRect.anchoredPosition.x, yOff);
            yield return null;
        }
        portraitRect.anchoredPosition = new Vector2(28f, 0f);
        shadowRect.anchoredPosition = new Vector2(16f, 0f);
        boxRect.offsetMin = new Vector2(430f, 24f);
        boxRect.offsetMax = new Vector2(-36f, 250f);

        for (lineIndex = 0; lineIndex < activeLines.Length; lineIndex++)
        {
            string line = activeLines[lineIndex];
            bodyText.text = "";
            arrowRect.gameObject.SetActive(false);
            typing = true;
            skipRequested = false;
            advanceRequested = false;

            int letterCount = 0;
            bool mouthOpen = false;

            for (int i = 0; i < line.Length; i++)
            {
                if (skipRequested)
                {
                    bodyText.text = line;
                    break;
                }

                char c = line[i];
                bodyText.text = line.Substring(0, i + 1);

                bool isSpaceOrPunct = char.IsWhiteSpace(c) || c == ',' || c == '.' || c == '!' || c == '?' || c == '\u2014' || c == '-';
                if (isSpaceOrPunct)
                {
                    mouthOpen = false;
                    SetPortraitSprite(blinkFrames[0]);
                }
                else
                {
                    letterCount++;
                    if (letterCount % 2 == 1)
                    {
                        mouthOpen = !mouthOpen;
                        SetPortraitSprite(mouthOpen ? talkFrame : blinkFrames[0]);
                        if (voiceSource != null && blipClip != null)
                        {
                            voiceSource.pitch = UnityEngine.Random.Range(0.96f, 1.08f);
                            voiceSource.PlayOneShot(blipClip, 0.22f);
                        }
                    }
                }

                float wait = 0.024f;
                if (c == ',' || c == '\u2014') wait = 0.09f;
                else if (c == '.' || c == '!' || c == '?') wait = 0.14f;

                float elapsed = 0f;
                while (elapsed < wait && !skipRequested)
                {
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            if (voiceSource != null) voiceSource.pitch = 1f;
            SetPortraitSprite(blinkFrames[0]);
            typing = false;
            skipRequested = false;
            arrowRect.gameObject.SetActive(true);

            // wait for tap or key to advance
            advanceRequested = false;
            while (!advanceRequested) yield return null;
        }

        IsOpen = false;
        if (blinkRoutine != null) { StopCoroutine(blinkRoutine); blinkRoutine = null; }
        root.SetActive(false);
        var cb = onComplete;
        onComplete = null;
        cb?.Invoke();
    }

    IEnumerator RunBlinkLoop()
    {
        while (IsOpen)
        {
            float wait = UnityEngine.Random.Range(2.5f, 5.0f);
            float t = 0f;
            while (t < wait)
            {
                if (typing) t = 0f;
                else t += Time.unscaledDeltaTime;
                yield return null;
            }
            if (!IsOpen || typing) continue;

            yield return DoSingleBlink();
            if (!IsOpen || typing) continue;

            if (UnityEngine.Random.value < 0.3f)
            {
                yield return new WaitForSecondsRealtime(0.12f);
                if (!IsOpen || typing) continue;
                yield return DoSingleBlink();
            }
        }
    }

    IEnumerator DoSingleBlink()
    {
        if (blinkFrames[1] != null) SetPortraitSprite(blinkFrames[1]);
        yield return new WaitForSecondsRealtime(0.04f);
        if (typing) { SetPortraitSprite(blinkFrames[0]); yield break; }

        if (blinkFrames[2] != null) SetPortraitSprite(blinkFrames[2]);
        yield return new WaitForSecondsRealtime(0.07f);
        if (typing) { SetPortraitSprite(blinkFrames[0]); yield break; }

        if (blinkFrames[1] != null) SetPortraitSprite(blinkFrames[1]);
        yield return new WaitForSecondsRealtime(0.04f);
        SetPortraitSprite(blinkFrames[0]);
    }
}
