#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Algorithm Chef > Build Scene
// - sets up the pixel art in Assets/Resources/AlgorithmChef (sprites, point filter, 9-slice borders)
// - makes Assets/Scenes/AlgorithmChef.unity (camera + AlgorithmChef) and adds it to Build Settings
// - takes the old WireGame scene out of the build
// - points the "Wire Game" quest (shown to players as "Algorithm Chef") at the new scene
// Also runs when a file called AlgorithmChef.request appears in the project folder (result in AlgorithmChef.status).
[InitializeOnLoad]
public static class AlgorithmChefBuilder
{
    const string SCENE = "Assets/Scenes/AlgorithmChef.unity";
    const string OLD_SCENE = "Assets/Scenes/WireGame.unity";
    const string ART = "Assets/Resources/AlgorithmChef";
    const string GAME_SYSTEMS = "Assets/Minigames/Harness Minigame/FrontEnd/GameSystems.prefab";
    const string REQUEST = "AlgorithmChef.request", STATUS = "AlgorithmChef.status";

    static double nextPoll;

    static AlgorithmChefBuilder() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 1.0;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (!File.Exists(REQUEST)) return;
        try { File.Delete(REQUEST); } catch { return; }
        try
        {
            Build(false);
            File.WriteAllText(STATUS, DateTime.Now.ToString("HH:mm:ss") + " OK built " + SCENE);
        }
        catch (Exception e)
        {
            File.WriteAllText(STATUS, DateTime.Now.ToString("HH:mm:ss") + " FAILED " + e);
            Debug.LogException(e);
        }
    }

    [MenuItem("Tools/Algorithm Chef/Build Scene")]
    public static void BuildMenu() => Build(true);

    public static void Build(bool interactive)
    {
        AssetDatabase.Refresh();
        ImportArt();

        string back = SceneManager.GetActiveScene().path;
        if (interactive) { if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; }
        else EditorSceneManager.SaveOpenScenes();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        var cam = camGO.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(20, 27, 46, 255);
        camGO.transform.position = new Vector3(0, 0, -10);
        camGO.AddComponent<AudioListener>();

        var go = new GameObject("Algorithm Chef");
        var g = go.AddComponent<AlgorithmChef>();
        var src = go.AddComponent<AudioSource>(); src.playOnAwake = false;
        g.audioSource = src;
        g.clickClip = Clip("universfield-ui-button-click");
        g.correctClip = Clip("denielcz-done");
        g.completeClip = g.correctClip;
        g.wrongClip = ClipNamed("wrong", "error", "denied", "fail", "buzz");
        EditorSceneManager.SaveScene(scene, SCENE);

        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == SCENE)) list.Add(new EditorBuildSettingsScene(SCENE, true));
        foreach (var s in list) { if (s.path == OLD_SCENE) s.enabled = false; if (s.path == SCENE) s.enabled = true; }
        EditorBuildSettings.scenes = list.ToArray();

        PointQuestAtScene();

        if (!string.IsNullOrEmpty(back) && back != SCENE && File.Exists(back)) EditorSceneManager.OpenScene(back);
        Debug.Log("[AlgorithmChef] Built " + SCENE + ", added it to Build Settings and pointed the Wire Game quest at it.");
    }

    static void ImportArt()
    {
        if (!AssetDatabase.IsValidFolder(ART)) { Debug.LogWarning("[AlgorithmChef] " + ART + " is missing"); return; }
        var amber = AssetImporter.GetAtPath("Assets/Resources/PixelSkin/pixel_btn_amber.png") as TextureImporter;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ART }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            string n = Path.GetFileNameWithoutExtension(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spritePixelsPerUnit = 100;
            Vector4 border = Vector4.zero;
            if (n == "ac_card" || n == "ac_glow") border = new Vector4(8, 8, 8, 8);
            else if (n == "ac_tag") border = new Vector4(4, 4, 4, 4);
            else if (n == "ac_btn_green" && amber != null) border = amber.spriteBorder;
            imp.spriteBorder = border;
            imp.SaveAndReimport();
        }
    }

    static void PointQuestAtScene()
    {
        if (!File.Exists(GAME_SYSTEMS)) return;
        var root = PrefabUtility.LoadPrefabContents(GAME_SYSTEMS);
        try
        {
            bool changed = false;
            foreach (var qm in root.GetComponentsInChildren<QuestManager>(true))
                foreach (var q in qm.quests)
                    if (q.questName == "Wire Game")
                    {
                        q.sceneName = "AlgorithmChef";
                        q.description = "Algorithm Chef: match modules & careers to each student's course";
                        changed = true;
                    }
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, GAME_SYSTEMS);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static AudioClip Clip(string startsWith)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path).StartsWith(startsWith)) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    static AudioClip ClipNamed(params string[] words)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            string n = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (words.Any(w => n.Contains(w))) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }
}
#endif
