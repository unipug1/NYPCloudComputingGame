#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Makes Assets/Resources/OHFont SDF.asset (the game-wide font, see UIFont.cs) the first time the project opens,
// by copying Pixelify Sans SemiBold from the File Transfer minigame. Delete the copy to make it again.
[InitializeOnLoad]
static class UIFontSetup
{
    const string SRC = "Assets/Minigames/File Transfer Minigame/Fonts/PixelifySans-SemiBold SDF.asset";
    const string DST = "Assets/Resources/" + UIFont.ResourceName + ".asset";

    static UIFontSetup() { EditorApplication.delayCall += Ensure; }

    [MenuItem("Tools/Open House/Remake game font")]
    static void Remake() { AssetDatabase.DeleteAsset(DST); Ensure(); }

    static void Ensure()
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(DST) != null) return;
        if (AssetDatabase.LoadAssetAtPath<Object>(SRC) == null) { Debug.LogWarning("[UIFont] Source font missing: " + SRC); return; }
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (AssetDatabase.CopyAsset(SRC, DST)) Debug.Log("[UIFont] Made " + DST + " (game-wide font).");
        else Debug.LogWarning("[UIFont] Couldn't copy " + SRC + " to " + DST);
    }
}
#endif
