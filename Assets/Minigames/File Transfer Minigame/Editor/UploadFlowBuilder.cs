#if UNITY_EDITOR
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > File Transfer Game > Build Upload Flow (Level 1)
// Switches the FileTransferGame scene to the new Upload Screen -> Network -> Server -> Cloud flow (UploadFlowGame).
// The old quiz + transfer windows are only switched off (not deleted), so you can turn them back on any time.
public static class UploadFlowBuilder
{
    const string SCENE = "Assets/Scenes/FileTransferGame.unity";
    const string ROOT = "Assets/Minigames/File Transfer Minigame/";
    const string SPR = ROOT + "Sprites/";
    const string OBJ = "Upload Flow Game";

    [MenuItem("Tools/File Transfer Game/Build Upload Flow (Level 1)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);

        foreach (var n in new[] { "ft_icon_laptop", "ft_icon_network", "ft_icon_server" }) PixelSprite(SPR + n + ".png");

        // switch off the old flow
        QuizTask quiz = null; FileTransferTask transfer = null;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (r.name == OBJ) { Object.DestroyImmediate(r); continue; }
            quiz = quiz ?? r.GetComponentInChildren<QuizTask>(true);
            transfer = transfer ?? r.GetComponentInChildren<FileTransferTask>(true);
        }
        if (quiz != null)
        {
            quiz.openOnStart = false; quiz.enabled = false;
            if (quiz.quizWindow != null) quiz.quizWindow.SetActive(false);
            EditorUtility.SetDirty(quiz);
        }
        if (transfer != null)
        {
            transfer.finishQuestWhenDone = false; transfer.enabled = false;
            if (transfer.taskWindow != null) transfer.taskWindow.SetActive(false);
            EditorUtility.SetDirty(transfer);
        }
        foreach (var name in new[] { "QuizWIndow", "FileTransferWindow" })
        {
            var go = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == name);
            if (go != null) go.gameObject.SetActive(false);
        }

        // the new game
        var obj = new GameObject(OBJ);
        var g = obj.AddComponent<UploadFlowGame>();
        g.panelSprite = S("ft_panel"); g.buttonSprite = S("ft_button"); g.chipSprite = S("ft_chip"); g.bgTile = S("ft_bg_tile");
        g.fileIcon = S("ft_icon_file"); g.checkIcon = S("ft_icon_check"); g.arrowIcon = S("ft_arrow_active");
        g.laptopIcon = S("ft_icon_laptop"); g.networkIcon = S("ft_icon_network"); g.serverIcon = S("ft_icon_server");
        g.cloudSleep = S("ft_cloud_sleep"); g.cloudNeutral = S("ft_cloud_neutral"); g.cloudHappy = S("ft_cloud_happy");
        g.headFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ROOT + "Fonts/PressStart2P-Regular SDF.asset");
        g.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ROOT + "Fonts/PixelifySans-SemiBold SDF.asset");
        if (transfer != null)
        {
            g.audioSource = transfer.audioSource != null ? transfer.audioSource : obj.AddComponent<AudioSource>();
            g.clickClip = transfer.buttonClickClip; g.moveClip = transfer.buttonClickClip; g.completeClip = transfer.completeClip;
            g.correctClip = transfer.completeClip;
            if (g.audioSource != null && !g.audioSource.gameObject.activeInHierarchy)
            {
                var a = obj.AddComponent<AudioSource>(); a.playOnAwake = false; g.audioSource = a;
            }
        }
        EditorUtility.SetDirty(g);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = obj;
        Debug.Log("[UploadFlow] FileTransferGame now uses the Upload Screen > Network > Server > Cloud flow. Press Play to test.");
    }

    static Sprite S(string n)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(SPR + n + ".png");
        if (s == null) Debug.LogWarning("[UploadFlow] Missing sprite " + n);
        return s;
    }

    static void PixelSprite(string path)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
        if (ti == null) { Debug.LogWarning("[UploadFlow] Missing " + path); return; }
        if (ti.textureType == TextureImporterType.Sprite && ti.filterMode == FilterMode.Point) return;
        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
        ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.alphaIsTransparency = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.SaveAndReimport();
    }
}
#endif
