#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Makes Assets/Resources/OHFont SDF.asset (the game-wide font, see UIFont.cs) from the font file below.
// Runs by itself when the project opens or scripts recompile; it only rebuilds when the font file changed.
// To change the game font: put a .ttf/.otf in Assets/Fonts, set FONT_FILE, and let Unity recompile
// (or Tools > Open House > Remake game font).
// Current font: VT323 (SIL Open Font License, see Assets/Fonts/VT323-OFL.txt) - clear pixel font, C doesn't look like O.
[InitializeOnLoad]
static class UIFontSetup
{
    const string FONT_FILE = "Assets/Fonts/VT323-Regular.ttf";
    const string DST = "Assets/Resources/" + UIFont.ResourceName + ".asset";
    const float SCALE = 1.35f;      // VT323 letters are small for their line height: draw them bigger everywhere

    static UIFontSetup() { EditorApplication.delayCall += () => Ensure(false); }

    [MenuItem("Tools/Open House/Remake game font")]
    static void Remake() => Ensure(true);

    static void Ensure(bool force)
    {
        var ttf = AssetDatabase.LoadAssetAtPath<Font>(FONT_FILE);
        if (ttf == null) { Debug.LogWarning("[UIFont] Font file missing: " + FONT_FILE); return; }
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DST);
        if (!force && existing != null && existing.sourceFontFile == ttf && Mathf.Approximately(existing.faceInfo.scale, SCALE)) return;

        if (existing != null) AssetDatabase.DeleteAsset(DST);
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");

        // dynamic: any character the game shows is added to the atlas when first needed (works in WebGL + phones)
        var fa = TMP_FontAsset.CreateFontAsset(ttf, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (fa == null) { Debug.LogWarning("[UIFont] Couldn't make a font asset from " + FONT_FILE); return; }
        fa.name = UIFont.ResourceName;
        var fi = fa.faceInfo; fi.scale = SCALE; fa.faceInfo = fi;
        AssetDatabase.CreateAsset(fa, DST);
        fa.atlasTextures[0].name = UIFont.ResourceName + " Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        fa.material.name = UIFont.ResourceName + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        // keep ASCII baked in so the first frames don't hitch
        fa.TryAddCharacters(" !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~•–—’“”·");
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        Debug.Log("[UIFont] Made " + DST + " from " + FONT_FILE + ".");
    }
}
#endif
