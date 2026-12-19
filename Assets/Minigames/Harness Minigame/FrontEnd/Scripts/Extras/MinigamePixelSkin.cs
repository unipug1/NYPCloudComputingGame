using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Gives the Wire, File Transfer and Harness minigames the same pixel look as Wei Li's LLM minigame:
//   - buttons      -> pixel_btn_amber / cream / red / slate (picked from the button's old colour)
//   - big panels   -> pixel_modal_navy (green ones -> pixel_modal_win, red ones -> pixel_modal_danger)
//   - headings, buttons -> Pixelify Sans;  body text -> the game font (OHFont, VT323), a bit bigger like the LLM game
// Works on the UI those games build in code too: it keeps checking for new UI while the minigame is open.
// Sprites + font come from Resources/PixelSkin (copied there by the editor script PixelSkinAssets).
public class MinigamePixelSkin : MonoBehaviour
{
    static readonly HashSet<string> Scenes = new HashSet<string> { "WireGame", "FileTransferGame", "Harness_Minigame" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Attach(s);
        Attach(SceneManager.GetActiveScene());
    }

    static void Attach(Scene s)
    {
        if (!Scenes.Contains(s.name)) return;
        var go = new GameObject("[MinigamePixelSkin]");
        SceneManager.MoveGameObjectToScene(go, s);
        go.AddComponent<MinigamePixelSkin>().scene = s;
    }

    Scene scene;
    bool cameraDone;
    float next;
    readonly HashSet<int> done = new HashSet<int>();
    static Sprite btnAmber, btnCream, btnRed, btnSlate, modalNavy, modalWin, modalDanger;
    static TMP_FontAsset pixelify, bodyFont;
    static bool loaded;
    const float BodyScale = 1.3f;

    static void Load()
    {
        if (loaded) return;
        loaded = true;
        btnAmber = Resources.Load<Sprite>("PixelSkin/pixel_btn_amber");
        btnCream = Resources.Load<Sprite>("PixelSkin/pixel_btn_cream");
        btnRed = Resources.Load<Sprite>("PixelSkin/pixel_btn_red");
        btnSlate = Resources.Load<Sprite>("PixelSkin/pixel_btn_slate");
        modalNavy = Resources.Load<Sprite>("PixelSkin/pixel_modal_navy");
        modalWin = Resources.Load<Sprite>("PixelSkin/pixel_modal_win");
        modalDanger = Resources.Load<Sprite>("PixelSkin/pixel_modal_danger");
        pixelify = Resources.Load<TMP_FontAsset>("PixelSkin/PixelifySans SDF");
        bodyFont = Resources.Load<TMP_FontAsset>("OHFont SDF");
        if (btnAmber == null || modalNavy == null) Debug.LogWarning("[PixelSkin] Pixel UI sprites missing in Resources/PixelSkin (open the project in Unity once to copy them)");
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        Load();
        // the camera colour shows round the Harness art: use the navy behind the LLM game
        if (!cameraDone)
            foreach (var root in scene.GetRootGameObjects())
                foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                { cam.backgroundColor = new Color32(27, 36, 64, 255); cameraDone = true; }
        foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<Canvas>(true))
            {
                if (!c.isRootCanvas || c.name.StartsWith("[") || c.GetComponent<OHPopup>() != null) continue;   // shared pop-ups / overlays are already pixel-styled
                foreach (var img in c.GetComponentsInChildren<Image>(true)) SkinImage(img);
                foreach (var t in c.GetComponentsInChildren<TMP_Text>(true)) SkinText(t);
            }
    }

    // ------------------------------------------------------------------ images
    void SkinImage(Image img)
    {
        if (img == null || done.Contains(img.GetInstanceID())) return;
        var rt = img.rectTransform;
        Vector2 size = rt.rect.size;
        if (size.x <= 1f || size.y <= 1f) return;          // not laid out yet: look again next pass
        done.Add(img.GetInstanceID());
        if (img.sprite != null && img.sprite.name != "UISprite" && img.sprite.name != "Background") return;   // real art / icons stay
        Color c = img.color;
        bool button = img.GetComponent<Button>() != null;

        if (button)
        {
            if (size.x < 70 || size.y < 34) return;                  // tiny round / icon buttons stay as they are
            img.sprite = PickButton(c);
        }
        else
        {
            bool fullScreen = rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one && rt.sizeDelta.sqrMagnitude < 4f;
            if (fullScreen || c.a < 0.85f || size.x < 220 || size.y < 120) return;   // dim overlays, bars, LEDs, cables
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v > 0.45f) return;                                     // light shapes (screens, cards with art) stay
            img.sprite = s > 0.35f && h > 0.25f && h < 0.5f ? modalWin : s > 0.35f && (h < 0.05f || h > 0.92f) ? modalDanger : modalNavy;
        }
        if (img.sprite == null) return;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;     // same as the LLM minigame
        img.color = new Color(1, 1, 1, c.a);
    }

    static Sprite PickButton(Color c)
    {
        Color.RGBToHSV(c, out float h, out float s, out float v);
        if (s > 0.35f && v > 0.5f && h > 0.08f && h < 0.18f) return btnAmber;                   // amber / yellow
        if (s > 0.35f && v > 0.45f && (h < 0.05f || h > 0.92f)) return btnRed;                  // red
        if (v > 0.8f && s < 0.25f) return btnCream;                                             // cream / white
        if (s > 0.35f && v > 0.5f && h > 0.25f && h < 0.5f) return btnAmber;                    // green "go" buttons -> amber like the LLM game
        return btnSlate;                                                                         // navy / blue / grey
    }

    // ------------------------------------------------------------------ text
    void SkinText(TMP_Text t)
    {
        if (t == null || !done.Add(t.GetInstanceID()) || pixelify == null) return;
        string f = t.font != null ? t.font.name : "";
        bool inButton = t.GetComponentInParent<Button>() != null;
        bool heading = inButton || f.StartsWith("PressStart") || (f.StartsWith("Liberation") && (t.fontSize >= 40 || (t.fontStyle & FontStyles.Bold) != 0));
        if (heading)
        {
            if (f.StartsWith("Pixelify")) return;
            t.font = pixelify;
            return;
        }
        if (bodyFont == null || f.StartsWith("OHFont") || f.StartsWith("VT323")) return;
        if (!f.StartsWith("Pixelify") && !f.StartsWith("Liberation")) return;     // other special fonts stay
        t.font = bodyFont;
        // VT323 is narrower and shorter: bigger, but never past its box
        float max = (t.enableAutoSizing ? t.fontSizeMax : t.fontSize) * BodyScale;
        float min = t.enableAutoSizing ? t.fontSizeMin : t.fontSize * 0.7f;
        t.enableAutoSizing = true;
        t.fontSizeMin = Mathf.Min(min, max);
        t.fontSizeMax = max;
    }
}
