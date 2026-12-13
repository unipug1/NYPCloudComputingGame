#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Exact 1-to-1 C# port of Hugo-Dz/spritefusion-sprite-normals (D:\spritefusion-normals\src\)
// Generates crisp tangent-space OpenGL (Y+) normal maps for pixel art sprites, animated character
// sheets, and sliced tilesets, then wires each normal map into Unity's _NormalMap secondary texture.
public static class SpriteFusionNormalGenerator
{
    public struct Settings
    {
        public float alphaThreshold;
        public float shapeRadius;
        public float shapeStrength;
        public float shapeSoftness;
        public float detailStrength;
        public float detailScale;
        public float normalStrength;
        public int frameW;
        public int frameH;

        public static Settings CharacterDefault => new Settings
        {
            alphaThreshold = 0.03f,
            shapeRadius = 4.5f,
            shapeStrength = 1.45f,
            shapeSoftness = 1.15f,
            detailStrength = 6.5f,
            detailScale = 0.6f,
            normalStrength = 2.45f,
            frameW = 32,
            frameH = 32
        };

        public static Settings PropDefault => new Settings
        {
            alphaThreshold = 0.03f,
            shapeRadius = 4.0f,
            shapeStrength = 1.30f,
            shapeSoftness = 1.1f,
            detailStrength = 6.5f,
            detailScale = 0.6f,
            normalStrength = 2.20f,
            frameW = 0,
            frameH = 0
        };

        public static Settings TilesetDefault => new Settings
        {
            alphaThreshold = 0.03f,
            shapeRadius = 2.0f,
            // Zero per-tile silhouette inflation so repeating flat floors NEVER turn into pyramid/pillow grids!
            shapeStrength = 0.0f,
            shapeSoftness = 0.5f,
            detailStrength = 4.6f,
            detailScale = 0.7f,
            normalStrength = 1.45f,
            frameW = 0,
            frameH = 0
        };

        public int Padding => Mathf.CeilToInt(3.0f * Mathf.Max(shapeSoftness, detailScale * 2.0f)) + 3;
    }

    static readonly float[] LinearLut = BuildLinearLut();

    static float[] BuildLinearLut()
    {
        var lut = new float[256];
        for (int v = 0; v < 256; v++)
        {
            float s = v / 255.0f;
            lut[v] = s <= 0.04045f ? s / 12.92f : Mathf.Pow((s + 0.055f) / 1.055f, 2.4f);
        }
        return lut;
    }

    static float OklabLightness(byte rb, byte gb, byte bb)
    {
        float r = LinearLut[rb], g = LinearLut[gb], b = LinearLut[bb];
        float l = Cbrt(0.41222146f * r + 0.53633255f * g + 0.051445995f * b);
        float m = Cbrt(0.2119035f * r + 0.6806995f * g + 0.10739696f * b);
        float s = Cbrt(0.08830246f * r + 0.28171885f * g + 0.6299787f * b);
        return 0.21045426f * l + 0.7936178f * m - 0.004072047f * s;
    }

    static float Cbrt(float x) => x >= 0f ? Mathf.Pow(x, 1f / 3f) : -Mathf.Pow(-x, 1f / 3f);

    // Exact separable parabola lower-envelope Euclidean Distance Transform (distance.rs)
    static void SquaredLine(float[] src, float[] dst, int len)
    {
        var sites = new int[len];
        var starts = new double[len];
        int count = 0;

        for (int q = 0; q < len; q++)
        {
            float h = src[q];
            if (float.IsInfinity(h) || float.IsNaN(h)) continue;
            double inter = double.NegativeInfinity;
            while (count > 0)
            {
                int p = sites[count - 1];
                inter = ((double)h + (double)q * q - (double)src[p] - (double)p * p) / (2.0 * (q - p));
                if (inter > starts[count - 1]) break;
                count--;
            }
            if (count == 0) inter = double.NegativeInfinity;
            sites[count] = q;
            starts[count] = inter;
            count++;
        }

        if (count == 0)
        {
            for (int q = 0; q < len; q++) dst[q] = float.PositiveInfinity;
            return;
        }

        int active = 0;
        for (int q = 0; q < len; q++)
        {
            while (active + 1 < count && starts[active + 1] < q) active++;
            float d = q - sites[active];
            dst[q] = d * d + src[sites[active]];
        }
    }

    static float[] Edt(bool[] mask, int w, int h)
    {
        var res = new float[w * h];
        int maxDim = Mathf.Max(w, h);
        var src = new float[maxDim];
        var dst = new float[maxDim];

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++) src[x] = mask[row + x] ? float.PositiveInfinity : 0f;
            SquaredLine(src, dst, w);
            Array.Copy(dst, 0, res, row, w);
        }
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++) src[y] = res[y * w + x];
            SquaredLine(src, dst, h);
            for (int y = 0; y < h; y++) res[y * w + x] = Mathf.Sqrt(dst[y]);
        }
        return res;
    }

    static float[] Gaussian(float[] input, int w, int h, float sigma)
    {
        var copy = new float[w * h];
        if (sigma < 0.05f) { Array.Copy(input, copy, copy.Length); return copy; }

        int radius = Mathf.CeilToInt(sigma * 3.0f);
        var kernel = new float[radius * 2 + 1];
        float sum = 0f;
        for (int i = -radius; i <= radius; i++)
        {
            float v = Mathf.Exp(-0.5f * (i / sigma) * (i / sigma));
            kernel[i + radius] = v;
            sum += v;
        }
        for (int i = 0; i < kernel.Length; i++) kernel[i] /= sum;

        var horiz = new float[w * h];
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                float acc = 0f;
                for (int k = -radius; k <= radius; k++)
                {
                    int sx = x + k;
                    if (sx >= 0 && sx < w) acc += input[row + sx] * kernel[k + radius];
                }
                horiz[row + x] = acc;
            }
        }

        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int k = -radius; k <= radius; k++)
            {
                int sy = y + k;
                if (sy < 0 || sy >= h) continue;
                int srow = sy * w;
                float wt = kernel[k + radius];
                for (int x = 0; x < w; x++) copy[row + x] += horiz[srow + x] * wt;
            }
        }
        return copy;
    }

    static float[] MaskedGaussian(float[] input, float[] weight, int w, int h, float sigma)
    {
        var weighted = new float[w * h];
        for (int i = 0; i < weighted.Length; i++) weighted[i] = input[i] * weight[i];
        var num = Gaussian(weighted, w, h, sigma);
        var den = Gaussian(weight, w, h, sigma);
        for (int i = 0; i < num.Length; i++) num[i] /= Mathf.Max(den[i], 1e-8f);
        return num;
    }

    // Generate normal map for a top-down row-major RGBA32 buffer (y=0 is top, matching Sprite Fusion Rust!)
    static void GenerateRegion(Color32[] srcTopDown, Color32[] dstTopDown, int imgW, int rx, int ry, int rw, int rh, Settings s)
    {
        if (rw <= 0 || rh <= 0) return;
        var mask = new bool[rw * rh];
        for (int y = 0; y < rh; y++)
            for (int x = 0; x < rw; x++)
                mask[y * rw + x] = (srcTopDown[(ry + y) * imgW + (rx + x)].a / 255f) > s.alphaThreshold;

        // 8-connected components inside this region (components.rs)
        var visited = new bool[rw * rh];
        var queue = new List<int>(256);

        for (int start = 0; start < mask.Length; start++)
        {
            if (!mask[start] || visited[start]) continue;
            queue.Clear();
            queue.Add(start);
            visited[start] = true;
            int minX = start % rw, maxX = minX;
            int minY = start / rw, maxY = minY;

            for (int ci = 0; ci < queue.Count; ci++)
            {
                int idx = queue[ci];
                int cx = idx % rw, cy = idx / rw;
                if (cx < minX) minX = cx;
                if (cx > maxX) maxX = cx;
                if (cy < minY) minY = cy;
                if (cy > maxY) maxY = cy;
                int y0 = Mathf.Max(0, cy - 1), y1 = Mathf.Min(rh - 1, cy + 1);
                int x0 = Mathf.Max(0, cx - 1), x1 = Mathf.Min(rw - 1, cx + 1);
                for (int ny = y0; ny <= y1; ny++)
                    for (int nx = x0; nx <= x1; nx++)
                    {
                        int ni = ny * rw + nx;
                        if (mask[ni] && !visited[ni]) { visited[ni] = true; queue.Add(ni); }
                    }
            }

            // Build tight island buffer (relief.rs)
            int iw = maxX - minX + 1;
            int ih = maxY - minY + 1;
            int pad = s.Padding;
            int pw = iw + 2 * pad;
            int ph = ih + 2 * pad;

            var opacity = new float[pw * ph];
            var lightness = new float[pw * ph];
            var imask = new bool[pw * ph];
            float low = 1f, high = 0f;

            for (int qi = 0; qi < queue.Count; qi++)
            {
                int idx = queue[qi];
                int sx = idx % rw, sy = idx / rw;
                var px = srcTopDown[(ry + sy) * imgW + (rx + sx)];
                float a = px.a / 255f;
                int pi = (sy - minY + pad) * pw + (sx - minX + pad);
                imask[pi] = true;
                opacity[pi] = a;
                float lv = OklabLightness(px.r, px.g, px.b);
                lightness[pi] = lv;
                if (lv < low) low = lv;
                if (lv > high) high = lv;
            }

            float mid = (low + high) * 0.5f;
            for (int i = 0; i < imask.Length; i++)
                if (imask[i]) lightness[i] -= mid;

            var shape = Edt(imask, pw, ph);
            float reach = s.shapeRadius;
            for (int i = 0; i < shape.Length; i++)
            {
                float inset = Mathf.Max(shape[i] - 0.5f, 0f);
                shape[i] = s.shapeStrength * reach * Mathf.Log(1f + inset / reach);
            }

            var combined = Gaussian(shape, pw, ph, s.shapeSoftness);
            var fine = MaskedGaussian(lightness, opacity, pw, ph, s.detailScale);
            var broad = MaskedGaussian(lightness, opacity, pw, ph, s.detailScale * 2f);
            for (int i = 0; i < combined.Length; i++)
                combined[i] += s.detailStrength * (0.7f * fine[i] + 0.3f * broad[i]);

            for (int qi = 0; qi < queue.Count; qi++)
            {
                int idx = queue[qi];
                int sx = idx % rw, sy = idx / rw;
                int pi = (sy - minY + pad) * pw + (sx - minX + pad);
                int up = pi - pw, dn = pi + pw;
                float dx = (combined[up + 1] + 2f * combined[pi + 1] + combined[dn + 1]
                          - combined[up - 1] - 2f * combined[pi - 1] - combined[dn - 1]) * 0.125f;
                float dy = (combined[dn - 1] + 2f * combined[dn] + combined[dn + 1]
                          - combined[up - 1] - 2f * combined[up] - combined[up + 1]) * 0.125f;

                // OpenGL Y+ tangent-space normal (matches Unity URP 2D!)
                float nx = -dx * s.normalStrength;
                float ny = dy * s.normalStrength;
                float invLen = 1f / Mathf.Sqrt(nx * nx + ny * ny + 1f);
                nx *= invLen;
                ny *= invLen;
                float nz = invLen;

                byte r = (byte)Mathf.Clamp(Mathf.RoundToInt((nx * 0.5f + 0.5f) * 255f), 0, 255);
                byte g = (byte)Mathf.Clamp(Mathf.RoundToInt((ny * 0.5f + 0.5f) * 255f), 0, 255);
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt((nz * 0.5f + 0.5f) * 255f), 0, 255);
                byte a = srcTopDown[(ry + sy) * imgW + (rx + sx)].a;
                dstTopDown[(ry + sy) * imgW + (rx + sx)] = new Color32(r, g, b, a);
            }
        }
    }

    public static string GenerateAndAttachNormalMap(string assetPath, Settings s, List<RectInt> explicitRegions = null)
    {
        string fullPath = Path.GetFullPath(assetPath);
        if (!File.Exists(fullPath)) return null;

        byte[] bytes = File.ReadAllBytes(fullPath);
        var srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!srcTex.LoadImage(bytes)) { UnityEngine.Object.DestroyImmediate(srcTex); return null; }

        int w = srcTex.width, h = srcTex.height;
        var unityPx = srcTex.GetPixels32(); // Unity is bottom-up (y=0 bottom)
        UnityEngine.Object.DestroyImmediate(srcTex);

        // Convert to top-down row-major (y=0 top) to match Sprite Fusion Rust exactly
        var topDown = new Color32[w * h];
        var dstTopDown = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int srcRow = (h - 1 - y) * w;
            int dstRow = y * w;
            for (int x = 0; x < w; x++)
            {
                var p = unityPx[srcRow + x];
                topDown[dstRow + x] = p;
                dstTopDown[dstRow + x] = new Color32(128, 128, 255, p.a);
            }
        }

        if (explicitRegions != null && explicitRegions.Count > 0)
        {
            foreach (var r in explicitRegions)
            {
                // Convert Unity bottom-up RectInt to top-down coordinates
                int rx = Mathf.Clamp(r.x, 0, w - 1);
                int ry = Mathf.Clamp(h - r.y - r.height, 0, h - 1);
                int rw = Mathf.Clamp(r.width, 0, w - rx);
                int rh = Mathf.Clamp(r.height, 0, h - ry);
                GenerateRegion(topDown, dstTopDown, w, rx, ry, rw, rh, s);
            }
        }
        else if (s.frameW > 0 && s.frameH > 0 && w % s.frameW == 0 && h % s.frameH == 0)
        {
            for (int y = 0; y < h; y += s.frameH)
                for (int x = 0; x < w; x += s.frameW)
                    GenerateRegion(topDown, dstTopDown, w, x, y, s.frameW, s.frameH, s);
        }
        else
        {
            GenerateRegion(topDown, dstTopDown, w, 0, 0, w, h, s);
        }

        // Convert back to Unity bottom-up and encode lossless PNG
        var outPx = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            int dstRow = (h - 1 - y) * w;
            int srcRow = y * w;
            Array.Copy(dstTopDown, srcRow, outPx, dstRow, w);
        }

        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.SetPixels32(outPx);
        outTex.Apply();
        byte[] png = outTex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(outTex);

        string dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
        string normDir = dir + "/Normals";
        if (!Directory.Exists(normDir)) Directory.CreateDirectory(normDir);
        string baseName = Path.GetFileNameWithoutExtension(assetPath);
        string normAssetPath = normDir + "/" + baseName + "_n.png";
        File.WriteAllBytes(Path.GetFullPath(normAssetPath), png);

        AssetDatabase.ImportAsset(normAssetPath, ImportAssetOptions.ForceSynchronousImport);
        var nti = AssetImporter.GetAtPath(normAssetPath) as TextureImporter;
        if (nti != null)
        {
            nti.textureType = TextureImporterType.NormalMap;
            nti.sRGBTexture = false;
            nti.filterMode = FilterMode.Point;
            nti.mipmapEnabled = false;
            nti.textureCompression = TextureImporterCompression.Uncompressed;
            nti.maxTextureSize = Mathf.Max(2048, Mathf.NextPowerOfTwo(Mathf.Max(w, h)));
            nti.npotScale = TextureImporterNPOTScale.None;
            nti.SaveAndReimport();
        }

        var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normAssetPath);
        var sti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (sti != null && normTex != null)
        {
            var existing = sti.secondarySpriteTextures;
            var list = new List<SecondarySpriteTexture>();
            if (existing != null)
            {
                foreach (var entry in existing)
                    if (entry.name != "_NormalMap") list.Add(entry);
            }
            list.Add(new SecondarySpriteTexture { name = "_NormalMap", texture = normTex });
            sti.secondarySpriteTextures = list.ToArray();
            sti.SaveAndReimport();
        }

        return normAssetPath;
    }

    [MenuItem("Tools/Open House/Generate Sprite Fusion Normal Maps (Main Scene)")]
    public static void GenerateAllMainSceneNormals()
    {
        int count = 0;

        // 1. All 32x32 animated character sheets
        string charDir = "Assets/OpenHouse/Art/Characters";
        if (Directory.Exists(charDir))
        {
            foreach (var f in Directory.GetFiles(charDir, "*.png"))
            {
                string p = f.Replace('\\', '/');
                if (GenerateAndAttachNormalMap(p, Settings.CharacterDefault) != null) count++;
            }
        }

        // 2. Hero props & pixel wall posters
        string[] props =
        {
            "Assets/OpenHouse/Art/NPC/trophy.png",
            "Assets/Resources/PixelHUD/poster_aws.png",
            "Assets/Resources/PixelHUD/poster_azure.png",
            "Assets/Resources/PixelHUD/poster_cloud.png",
            "Assets/Resources/PixelHUD/poster_gcp.png",
        };
        foreach (var p in props)
            if (File.Exists(p) && GenerateAndAttachNormalMap(p, Settings.PropDefault) != null) count++;

        // 3. All active Tilesets used in newmap.unity (respecting each tileset's Unity sprite slice rects!)
        string[] tilesets =
        {
            "Assets/Map/Tilesets/Actual Tiles(USEFORGAME).png",
            "Assets/Map/Tilesets/Actual Tiles(USEFORGAME)-v1.png",
            "Assets/Map/Tilesets/Actual TilesBatch.png",
            "Assets/Map/Tilesets/Actual TilesBatch3.png",
            "Assets/Map/Tilesets/extras.png",
            "Assets/Map/Tilesets/Modern tiles_Free/Interiors_free/16x16/Room_Builder_free_16x16.png",
            "Assets/Map/Tilesets/Modern tiles_Free/Interiors_free/16x16/Interiors_free_16x16.png",
            "Assets/Map/Tilesets/RecentTileForGame.png",
            "Assets/Map/Tilesets/SIT-Lvl3-Lobby-Walls.png",
            "Assets/Map/Tilesets/SIT-Lvl3-New-Walls.png",
            "Assets/Map/Tilesets/Tiles Recent 1.png",
            "Assets/Map/Tilesets/Tiles Recent.png",
        };

        foreach (var p in tilesets)
        {
            if (!File.Exists(p)) continue;
            var regions = new List<RectInt>();
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(p);
            foreach (var obj in subAssets)
            {
                var spr = obj as Sprite;
                if (spr == null) continue;
                var r = spr.rect;
                regions.Add(new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height)));
            }
            if (GenerateAndAttachNormalMap(p, Settings.TilesetDefault, regions) != null) count++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[SpriteFusionNormalGenerator] Generated & attached " + count + " pixel-art normal maps!");
    }
}
#endif
