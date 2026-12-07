#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Tools > Open House > Decorate Harness screens
// Fills the Harness game's empty spots: Pixel (the web developer NPC) in the portrait boxes, a name tag, and on the
// first (story) screen a crashed booth website ("503") with Pixel standing next to it.
// Safe to run again: it replaces what it added last time. Saves Harness_Minigame.unity and goes back to the map.
public static class HarnessScreenTools
{
    const string SCENE = "Assets/Scenes/Harness_Minigame.unity";
    const string MAP = "Assets/Scenes/newmap.unity";
    const string PIXEL = "Assets/OpenHouse/Art/Characters/teacher-bun-idle.png";
    const string DECOR = "Story Scene (Open House)";

    [MenuItem("Tools/Open House/Decorate Harness screens")]
    public static void Decorate()
    {
        if (SceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        var back = SceneManager.GetActiveScene().path;
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        var frames = AssetDatabase.LoadAllAssetsAtPath(PIXEL).OfType<Sprite>().OrderBy(s => s.name).ToArray();
        if (frames.Length == 0) { Debug.LogWarning("[Harness] No Pixel frames - run Build Map Gameplay once first (it slices the character sheets)."); }

        var hm = Object.FindFirstObjectByType<HarnessMinigame>(FindObjectsInactive.Include);
        if (hm == null) { Debug.LogWarning("[Harness] No HarnessMinigame in " + SCENE); return; }

        // portraits (remove frames added by an earlier run first)
        foreach (var old in hm.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Portrait Frame")).ToList())
            Object.DestroyImmediate(old.gameObject);
        foreach (var t in hm.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("NPC_Portrait")).ToList())
        {
            var img = t.GetComponent<Image>();
            if (img == null || frames.Length == 0) continue;
            img.sprite = frames[0]; img.color = Color.white; img.preserveAspect = true;
            var anim = t.GetComponent<UIIdleAnim>() ?? t.gameObject.AddComponent<UIIdleAnim>();
            anim.target = img; anim.frames = frames;
            {
                // dark rounded-ish frame behind the portrait so it doesn't sit on a white box
                var f = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
                f.SetParent(t.parent, false);
                f.SetSiblingIndex(t.GetSiblingIndex());
                f.anchorMin = t.anchorMin; f.anchorMax = t.anchorMax; f.pivot = t.pivot;
                f.anchoredPosition = t.anchoredPosition + new Vector2(-6, 6) * new Vector2(t.pivot.x == 0 ? 1 : 0, t.pivot.y == 1 ? 1 : 0);
                f.sizeDelta = t.sizeDelta + new Vector2(12, 12);
                f.name = "Portrait Frame";
                f.GetComponent<Image>().color = new Color32(20, 27, 46, 255);
                f.GetComponent<Image>().raycastTarget = false;
            }
            t.name = "NPC_Portrait - Pixel";
        }

        // story screen
        var story = hm.storyPanel != null ? hm.storyPanel.GetComponent<RectTransform>() : null;
        if (story != null)
        {
            var old = story.Find(DECOR); if (old) Object.DestroyImmediate(old.gameObject);
            var root = Box(DECOR, story, 0, 0, 1920, 1080, new Color(0, 0, 0, 0));
            root.SetSiblingIndex(0);

            // crashed browser window
            var win = Box("Browser", root, 300, 150, 1180, 560, new Color32(11, 15, 28, 255));
            var bar = Box("Title bar", win, 6, 6, 1168, 64, new Color32(58, 70, 104, 255));
            for (int i = 0; i < 3; i++) Box("Dot", bar, 22 + i * 34, 20, 22, 22, i == 0 ? new Color32(255, 96, 96, 255) : i == 1 ? new Color32(245, 192, 74, 255) : new Color32(80, 220, 140, 255));
            var url = Box("URL", bar, 140, 12, 900, 40, new Color32(28, 37, 62, 255));
            Label("Text", url, 16, 0, 880, 40, "openhouse.nyp.edu.sg/sit-booth", 24, new Color32(174, 184, 218, 255), TextAlignmentOptions.MidlineLeft);
            var page = Box("Page", win, 6, 76, 1168, 478, new Color32(246, 244, 238, 255));
            Label("503", page, 0, 20, 1168, 200, "503", 180, new Color32(208, 32, 32, 255), TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            Label("Title", page, 0, 230, 1168, 70, "Service Unavailable", 54, new Color32(40, 44, 60, 255), TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
            Label("Sub", page, 0, 305, 1168, 50, "Too many visitors at once - the booth page crashed.", 32, new Color32(110, 116, 134, 255), TextAlignmentOptions.Center);
            for (int i = 0; i < 5; i++) Box("Broken block", page, 160 + i * 180, 390, 150, 40, new Color32(222, 220, 212, 255));

            // Pixel, worried, next to it
            if (frames.Length > 0)
            {
                var px = Box("Pixel", root, 1530, 360, 300, 300, Color.white);
                var img = px.GetComponent<Image>(); img.sprite = frames[0]; img.preserveAspect = true; img.raycastTarget = false;
                var anim = px.gameObject.AddComponent<UIIdleAnim>(); anim.target = img; anim.frames = frames;
                Label("Name", root, 1530, 660, 300, 50, "Pixel", 38, new Color32(245, 192, 74, 255), TextAlignmentOptions.Center).fontStyle = FontStyles.Bold;
                Label("Role", root, 1490, 706, 380, 40, "Web Developer", 26, new Color32(174, 184, 218, 255), TextAlignmentOptions.Center);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Harness] Decorated the Harness screens (Pixel portraits + crashed website on the story screen).");
        EditorSceneManager.OpenScene(string.IsNullOrEmpty(back) ? MAP : back, OpenSceneMode.Single);
    }

    // a box placed like the Harness builder does: x, y = top-left in the 1920x1080 frame
    static RectTransform Box(string name, Transform parent, float x, float y, float w, float h, Color c)
    {
        var rt = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        var img = rt.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
        return rt;
    }

    static TextMeshProUGUI Label(string name, Transform parent, float x, float y, float w, float h, string text, float size, Color c, TextAlignmentOptions align)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.color = c; t.alignment = align; t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }
}
#endif
