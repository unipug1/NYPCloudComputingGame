using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// replaces raw zoomed out minimap camera view with a crisp pixel art schematic blueprint
public class SchematicMinimapRenderer : MonoBehaviour
{
    static bool booted;

    GameObject floorplanObj;
    GameObject playerDotObj;
    Transform playerTransform;
    readonly List<SpriteRenderer> stationDots = new List<SpriteRenderer>();
    int minimapLayer = 6;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (booted) return;
        booted = true;
        var go = new GameObject("[SchematicMinimapRenderer]");
        DontDestroyOnLoad(go);
        go.AddComponent<SchematicMinimapRenderer>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void Start() => BuildForCurrentScene();
    void OnSceneLoaded(Scene s, LoadSceneMode m) => BuildForCurrentScene();

    void BuildForCurrentScene()
    {
        Cleanup();

        var guide = FindFirstObjectByType<PathGuide>(FindObjectsInactive.Include);
        var mm = FindFirstObjectByType<MinimapManager>(FindObjectsInactive.Include);
        if (guide == null || mm == null || guide.walk == null || guide.walk.Length != guide.width * guide.height)
            return;

        int layerIdx = LayerMask.NameToLayer("Minimap");
        minimapLayer = layerIdx >= 0 ? layerIdx : guide.minimapLayer;

        var playerGo = GameObject.FindWithTag("Player");
        playerTransform = playerGo != null ? playerGo.transform : null;

        BuildFloorplanSprite(guide);
        BuildPlayerRadarMarker();
        EnsureExistingIconsOnMinimapLayer();
        ConfigureMinimapCameras(mm);
    }

    void Cleanup()
    {
        if (floorplanObj != null) Destroy(floorplanObj);
        if (playerDotObj != null) Destroy(playerDotObj);
        floorplanObj = null;
        playerDotObj = null;
        stationDots.Clear();
    }

    // generates a clean pixel art blueprint texture directly from the baked walkable grid
    void BuildFloorplanSprite(PathGuide guide)
    {
        int gw = guide.width;
        int gh = guide.height;
        int scale = 2;
        int tw = gw * scale;
        int th = gh * scale;

        var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color32 colVoid = new Color32(11, 16, 33, 255);
        Color32 colGrid = new Color32(18, 27, 54, 255);
        Color32 colFloorA = new Color32(29, 44, 82, 255);
        Color32 colFloorB = new Color32(34, 52, 96, 255);
        Color32 colWallFill = new Color32(42, 62, 112, 255);
        Color32 colWallEdge = new Color32(104, 152, 238, 255);
        Color32 colPad = new Color32(61, 220, 151, 255);

        bool IsWalk(int x, int y)
        {
            if (x < 0 || y < 0 || x >= gw || y >= gh) return false;
            return guide.walk[y * gw + x] != 0;
        }

        // collect teleporter pad cells so doorways and pads glow teal on the blueprint
        var padCells = new HashSet<int>();
        foreach (var tp in FindObjectsByType<ZoneTeleporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tp == null) continue;
            int cx = Mathf.RoundToInt((tp.transform.position.x - guide.origin.x) / guide.cell);
            int cy = Mathf.RoundToInt((tp.transform.position.y - guide.origin.y) / guide.cell);
            if (cx >= 0 && cy >= 0 && cx < gw && cy < gh)
                padCells.Add(cy * gw + cx);
        }

        var pixels = new Color32[tw * th];
        for (int y = 0; y < gh; y++)
        {
            for (int x = 0; x < gw; x++)
            {
                bool w = IsWalk(x, y);
                bool adjWalk = !w && (IsWalk(x - 1, y) || IsWalk(x + 1, y) || IsWalk(x, y - 1) || IsWalk(x, y + 1)
                    || IsWalk(x - 1, y - 1) || IsWalk(x + 1, y - 1) || IsWalk(x - 1, y + 1) || IsWalk(x + 1, y + 1));

                bool isPad = padCells.Contains(y * gw + x);
                bool gridLine = (x % 4 == 0) || (y % 4 == 0);

                for (int sy = 0; sy < scale; sy++)
                {
                    for (int sx = 0; sx < scale; sx++)
                    {
                        Color32 c;
                        if (isPad)
                        {
                            c = colPad;
                        }
                        else if (w)
                        {
                            c = ((x + y) % 2 == 0) ? colFloorA : colFloorB;
                        }
                        else if (adjWalk)
                        {
                            // draw bright blueprint edge pixels on the side facing the walkable room
                            bool nearL = sx == 0 && IsWalk(x - 1, y);
                            bool nearR = sx == scale - 1 && IsWalk(x + 1, y);
                            bool nearD = sy == 0 && IsWalk(x, y - 1);
                            bool nearU = sy == scale - 1 && IsWalk(x, y + 1);
                            c = (nearL || nearR || nearD || nearU) ? colWallEdge : colWallFill;
                        }
                        else
                        {
                            c = (gridLine && sx == 0 && sy == 0) ? colGrid : colVoid;
                        }
                        pixels[(y * scale + sy) * tw + (x * scale + sx)] = c;
                    }
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        float ppu = scale / Mathf.Max(0.01f, guide.cell);
        var spr = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), ppu);

        floorplanObj = new GameObject("[SchematicMinimapFloorplan]");
        floorplanObj.layer = minimapLayer;
        float centerX = guide.origin.x + (gw - 1) * 0.5f * guide.cell;
        float centerY = guide.origin.y + (gh - 1) * 0.5f * guide.cell;
        floorplanObj.transform.position = new Vector3(centerX, centerY, 0f);

        var sr = floorplanObj.AddComponent<SpriteRenderer>();
        sr.sprite = spr;
        sr.sortingOrder = -50;
        sr.color = Color.white;
    }

    // crisp pulsing player blip on the minimap layer
    void BuildPlayerRadarMarker()
    {
        if (playerTransform == null) return;
        playerDotObj = new GameObject("[SchematicPlayerDot]");
        playerDotObj.layer = minimapLayer;
        var sr = playerDotObj.AddComponent<SpriteRenderer>();
        sr.sprite = MakePixelRingSprite();
        sr.sortingOrder = 520;
        sr.color = new Color32(110, 245, 255, 255);
        playerDotObj.transform.localScale = Vector3.one * 2.1f;
    }

    void EnsureExistingIconsOnMinimapLayer()
    {
        foreach (var mirror in FindObjectsByType<MinimapMirror>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mirror == null) continue;
            mirror.gameObject.layer = minimapLayer;
            var sr = mirror.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = 530;
        }

        // keep quest station minimap icons bright and cleanly above the schematic floorplan
        foreach (var sr in FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr == null) continue;
            if (sr.gameObject.name == "MinimapIcon")
            {
                sr.gameObject.layer = minimapLayer;
                sr.sortingOrder = 510;
                stationDots.Add(sr);
            }
        }
    }

    void ConfigureMinimapCameras(MinimapManager mm)
    {
        Color32 navyClear = new Color32(11, 16, 33, 255);
        int mask = 1 << minimapLayer;

        if (mm.minimapCamera != null)
        {
            mm.minimapCamera.cullingMask = mask;
            mm.minimapCamera.clearFlags = CameraClearFlags.SolidColor;
            mm.minimapCamera.backgroundColor = navyClear;
        }

        var smCamGo = GameObject.Find("SmallMinimapCamera");
        var smCam = smCamGo != null ? smCamGo.GetComponent<Camera>() : null;
        if (smCam != null)
        {
            smCam.cullingMask = mask;
            smCam.clearFlags = CameraClearFlags.SolidColor;
            smCam.backgroundColor = navyClear;
            smCam.orthographicSize = 15.5f;
        }
    }

    void LateUpdate()
    {
        if (playerDotObj != null && playerTransform != null)
        {
            playerDotObj.transform.position = new Vector3(playerTransform.position.x, playerTransform.position.y, 0f);
            float pulse = 1.95f + 0.30f * Mathf.Sin(Time.unscaledTime * 5.5f);
            playerDotObj.transform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    static Sprite MakePixelRingSprite()
    {
        int sz = 16;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        Color clear = new Color(0f, 0f, 0f, 0f);
        Color white = Color.white;
        Color rim = new Color(0.1f, 0.2f, 0.4f, 0.9f);
        float c = (sz - 1) * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                if (d <= 3.6f) tex.SetPixel(x, y, white);
                else if (d <= 5.4f) tex.SetPixel(x, y, rim);
                else if (d <= 6.8f) tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.65f));
                else tex.SetPixel(x, y, clear);
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
    }
}
