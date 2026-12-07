#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;

// Tools > Open House > Create Info Point Prefab
// Makes Assets/OpenHouse/Prefabs/InfoPoint.prefab - drag it into the map as many times as you like,
// pick a course (or Custom text) on each one. Replace the placeholder icon sprite whenever the art is ready.
public static class OpenHouseTools
{
    const string DIR = "Assets/OpenHouse";
    const string ICON = DIR + "/Art/info_icon.png";
    const string PREFAB = DIR + "/Prefabs/InfoPoint.prefab";

    [MenuItem("Tools/Open House/Create Info Point Prefab")]
    public static void CreateInfoPoint()
    {
        Directory.CreateDirectory(DIR + "/Art");
        Directory.CreateDirectory(DIR + "/Prefabs");
        AssetDatabase.Refresh();

        var ti = AssetImporter.GetAtPath(ICON) as TextureImporter;
        if (ti != null && (ti.textureType != TextureImporterType.Sprite || ti.filterMode != FilterMode.Point))
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.spritePixelsPerUnit = 16;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SaveAndReimport();
        }
        var iconSprite = AssetDatabase.LoadAssetAtPath<Sprite>(ICON);

        var root = new GameObject("InfoPoint");
        var trig = root.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 1.5f;

        var icon = new GameObject("Icon");
        icon.transform.SetParent(root.transform, false);
        icon.transform.localPosition = new Vector3(0, 1.2f, 0);
        var sr = icon.AddComponent<SpriteRenderer>();
        sr.sprite = iconSprite; sr.sortingOrder = 30;

        var ip = root.AddComponent<InfoPoint>();
        ip.icon = icon.transform;

        var it = root.AddComponent<Interactable>();
        var so = new SerializedObject(it);
        so.FindProperty("prompt").stringValue = "About Computing";
        so.FindProperty("interactionArea").objectReferenceValue = trig;
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEventTools.AddPersistentListener(it.OnInteract, ip.Open);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PREFAB);
        Object.DestroyImmediate(root);
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("[OpenHouse] Made " + PREFAB + " - drag it onto the map, pick a Topic on each copy.");
    }
    // Tools > Open House > Gather Sign-up + SUMO scripts
    // Moves the sign-up / Firebase / SUMO hand-off scripts into one folder (keeps their GUIDs, so nothing breaks).
    const string SHARED = "Assets/Signup & SUMO";
    static readonly string[] SharedFiles =
    {
        "Assets/Minigames/Harness Minigame/FrontEnd/Scripts/AccountManager.cs",
        "Assets/Minigames/Harness Minigame/FrontEnd/Scripts/FirebaseService.cs",
        "Assets/Minigames/Harness Minigame/HarnessMinigame/Scripts/HarnessOpener.cs",
        "Assets/Minigames/Harness Minigame/HarnessMinigame/Scripts/WebClipboard.cs",
        "Assets/Minigames/Harness Minigame/HarnessMinigame/Plugins/WebGL/WebClipboard.jslib",
    };

    [MenuItem("Tools/Open House/Gather Sign-up + SUMO scripts")]
    public static void GatherSignupSumo()
    {
        if (!AssetDatabase.IsValidFolder(SHARED)) AssetDatabase.CreateFolder("Assets", "Signup & SUMO");
        int moved = 0;
        foreach (var f in SharedFiles)
        {
            if (AssetDatabase.LoadMainAssetAtPath(f) == null) continue;      // already moved / missing
            var err = AssetDatabase.MoveAsset(f, SHARED + "/" + Path.GetFileName(f));
            if (string.IsNullOrEmpty(err)) moved++; else Debug.LogWarning("[OpenHouse] " + f + ": " + err);
        }
        AssetDatabase.Refresh();
        Debug.Log("[OpenHouse] Moved " + moved + " file(s) into " + SHARED + ". See README.md there.");
        EditorGUIUtility.PingObject(AssetDatabase.LoadMainAssetAtPath(SHARED));
    }
}
#endif
