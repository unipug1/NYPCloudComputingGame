using System.IO;
using UnityEditor;
using UnityEngine;

// Keeps copies of Wei Li's pixel UI pieces (LLM minigame) in Assets/Resources/PixelSkin so MinigamePixelSkin can
// load them at runtime and give the Wire, File Transfer and Harness minigames the same look.
// Runs by itself whenever scripts reload; copies only what's missing (the originals are never touched).
[InitializeOnLoad]
static class PixelSkinAssets
{
    const string Dest = "Assets/Resources/PixelSkin";
    const string LlmUI = "Assets/Minigames/LLM Minigame (Minigame 3)/Assets/UI/";
    static readonly string[] Sprites =
        { "pixel_btn_amber", "pixel_btn_cream", "pixel_btn_red", "pixel_btn_slate", "pixel_modal_navy", "pixel_modal_win", "pixel_modal_danger" };
    const string Pixelify = "Assets/Minigames/File Transfer Minigame/Fonts/PixelifySans-SemiBold SDF.asset";

    static PixelSkinAssets() { EditorApplication.delayCall += Ensure; }

    [MenuItem("Tools/Open House/Refresh minigame pixel skin assets")]
    static void Ensure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!AssetDatabase.IsValidFolder(Dest))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateFolder("Assets/Resources", "PixelSkin");
        }
        int copied = 0;
        foreach (var s in Sprites)
        {
            string src = LlmUI + s + ".png", dst = Dest + "/" + s + ".png";
            if (File.Exists(src) && !File.Exists(dst) && AssetDatabase.CopyAsset(src, dst)) copied++;
        }
        string fdst = Dest + "/PixelifySans SDF.asset";
        if (File.Exists(Pixelify) && !File.Exists(fdst) && AssetDatabase.CopyAsset(Pixelify, fdst)) copied++;
        if (copied > 0) { AssetDatabase.SaveAssets(); Debug.Log("[PixelSkin] Copied " + copied + " pixel UI assets into " + Dest); }
    }
}
