#if UNITY_EDITOR
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// builds and wires the cut the wires minigame into filetransfergame scene
public static class CutTheWiresBuilder
{
    const string ScenePath = "Assets/Scenes/FileTransferGame.unity";
    const string ArtFolder = "Assets/Resources/CutTheWires";
    const string FtSprites = "Assets/Minigames/File Transfer Minigame/Sprites";
    const string FtFonts = "Assets/Minigames/File Transfer Minigame/Fonts";

    [MenuItem("Tools/Cut The Wires/Build Scene")]
    public static void BuildMenu() => Build(true);

    public static void BuildBatch() => Build(false);

    public static void Build(bool interactive)
    {
        AssetDatabase.Refresh();
        ImportSprites();

        string previousScene = SceneManager.GetActiveScene().path;
        if (interactive)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        }
        else
        {
            EditorSceneManager.SaveOpenScenes();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(20, 27, 46, 255);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();

        var gameGo = new GameObject("Cut The Wires");
        var game = gameGo.AddComponent<CutTheWiresGame>();
        var src = gameGo.AddComponent<AudioSource>();
        src.playOnAwake = false;
        game.audioSource = src;

        // wire shared sprites and fonts without touching original minigame files
        game.bgTile = AssetDatabase.LoadAssetAtPath<Sprite>(FtSprites + "/ft_bg_tile.png");
        game.panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FtSprites + "/ft_panel.png");
        game.buttonSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FtSprites + "/ft_button.png");
        game.chipSprite = AssetDatabase.LoadAssetAtPath<Sprite>(FtSprites + "/ft_chip.png");

        game.headFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FtFonts + "/PressStart2P-Regular SDF.asset");
        game.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FtFonts + "/PixelifySans-SemiBold SDF.asset");
        if (game.bodyFont == null)
            game.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Resources/PixelSkin/PixelifySans SDF.asset");

        game.plugClip = FindClipStartsWith("universfield-ui-button-click");
        game.clearClip = FindClipStartsWith("denielcz-done");

        EditorSceneManager.SaveScene(scene, ScenePath);

        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => s.path == ScenePath))
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
        foreach (var s in scenes)
        {
            if (s.path == ScenePath) s.enabled = true;
        }
        EditorBuildSettings.scenes = scenes.ToArray();

        if (!string.IsNullOrEmpty(previousScene) && previousScene != ScenePath && File.Exists(previousScene))
            EditorSceneManager.OpenScene(previousScene);

        Debug.Log("[CutTheWires] built scene " + ScenePath);
    }

    static void ImportSprites()
    {
        if (!AssetDatabase.IsValidFolder(ArtFolder))
        {
            Debug.LogWarning("[CutTheWires] missing folder " + ArtFolder);
            return;
        }

        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ArtFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            string name = Path.GetFileNameWithoutExtension(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.filterMode = FilterMode.Point;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spritePixelsPerUnit = 100;
            imp.wrapMode = (name == "wire_strip" || name == "wire_dotted")
                ? TextureWrapMode.Repeat
                : TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
    }

    static AudioClip FindClipStartsWith(string prefix)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path).StartsWith(prefix))
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }
}
#endif
