#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools > Wire Game > Build Wire Game Scene
// Makes Assets/Scenes/WireGame.unity (camera + WireGame), using the File Transfer pixel art + fonts + sounds,
// and adds it to Build Settings. The "Wire Game" quest loads this scene (sceneName = WireGame in GameSystems).
public static class WireGameBuilder
{
    const string SCENE = "Assets/Scenes/WireGame.unity";
    const string FT = "Assets/Minigames/File Transfer Minigame/";

    [MenuItem("Tools/Wire Game/Build Wire Game Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGO = new GameObject("Main Camera");
        camGO.tag = "MainCamera";
        var cam = camGO.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(20, 27, 46, 255);
        camGO.transform.position = new Vector3(0, 0, -10);
        camGO.AddComponent<AudioListener>();

        var go = new GameObject("Wire Game");
        var g = go.AddComponent<WireGame>();
        g.bgTile = S("ft_bg_tile"); g.buttonSprite = S("ft_button"); g.serverIcon = S("ft_icon_server"); g.checkIcon = S("ft_icon_check");
        g.headFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FT + "Fonts/PressStart2P-Regular SDF.asset");
        g.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FT + "Fonts/PixelifySans-SemiBold SDF.asset");
        var src = go.AddComponent<AudioSource>(); src.playOnAwake = false;
        g.audioSource = src;
        g.clickClip = Clip("universfield-ui-button-click");
        g.correctClip = Clip("denielcz-done");
        g.completeClip = g.correctClip;

        EditorSceneManager.SaveScene(scene, SCENE);

        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == SCENE)) { list.Add(new EditorBuildSettingsScene(SCENE, true)); EditorBuildSettings.scenes = list.ToArray(); }
        Selection.activeGameObject = go;
        Debug.Log("[WireGame] Built " + SCENE + " and added it to Build Settings. Press Play to test.");
    }

    static Sprite S(string n)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(FT + "Sprites/" + n + ".png");
        if (s == null) Debug.LogWarning("[WireGame] Missing sprite " + n);
        return s;
    }

    // first audio clip in the project whose file name starts with this
    static AudioClip Clip(string startsWith)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileName(path).StartsWith(startsWith)) return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }
}
#endif
