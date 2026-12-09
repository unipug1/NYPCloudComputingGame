#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Tools > Open House > Remove old sector-map files
// Moves the leftovers from the old sector-map experiment to the computer's Recycle Bin (recoverable from there).
public static class CleanupTools
{
    static readonly string[] OldFiles =
    {
        "Assets/Scenes/SectorMap.unity",
        "Assets/Minigames/Harness Minigame/FrontEnd/Editor/SectorMapBuilder.cs",
        "Assets/Minigames/Harness Minigame/FrontEnd/Scripts/Gameplay/RoomGroup.cs",
        "Assets/Minigames/Harness Minigame/FrontEnd/Scripts/Gameplay/RoomMember.cs",
        "Assets/Minigames/Harness Minigame/FrontEnd/Scripts/Gameplay/RoomView.cs",
    };

    [MenuItem("Tools/Open House/Remove old sector-map files")]
    public static void RemoveOld()
    {
        int n = 0;
        foreach (var p in OldFiles)
        {
            if (AssetDatabase.LoadMainAssetAtPath(p) == null && !System.IO.File.Exists(p)) continue;
            if (AssetDatabase.MoveAssetToTrash(p)) { n++; Debug.Log("[Cleanup] Moved to Recycle Bin: " + p); }
            else Debug.LogWarning("[Cleanup] Couldn't remove " + p);
        }
        // also drop SectorMap from Build Settings if it's there
        var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (list.RemoveAll(s => s.path == "Assets/Scenes/SectorMap.unity") > 0) EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.Refresh();
        Debug.Log("[Cleanup] Done: " + n + " old files moved to the Recycle Bin.");
    }
}
#endif
