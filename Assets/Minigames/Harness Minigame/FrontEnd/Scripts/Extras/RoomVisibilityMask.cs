using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Hides rooms behind solid walls so the player cannot see through walls into adjacent rooms,
// while smoothly revealing the room the player is inside (and any adjacent room seen through an
// open doorway with unobstructed line-of-sight).
// All occluder meshes are placed on Layer 2 ("Ignore Raycast"), which Main Camera renders
// but SmallMinimapCamera and BigMinimapCamera (cullingMask = Default | Minimap) completely ignore!
public class RoomVisibilityMask : MonoBehaviour
{
    static RoomVisibilityMask instance;

    class RoomMask
    {
        public string name;
        public List<Tilemap> floorMaps = new List<Tilemap>();
        public Bounds floorBounds;
        public MeshRenderer renderer;
        public Material mat;
        public float alpha = 1f;
    }

    readonly List<RoomMask> rooms = new List<RoomMask>();
    Transform player;
    GameObject maskRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("[RoomVisibilityMask]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RoomVisibilityMask>();
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
    void Start() => BuildMasks();
    void OnSceneLoaded(Scene s, LoadSceneMode m) => BuildMasks();

    void ClearMasks()
    {
        for (int i = 0; i < rooms.Count; i++)
            if (rooms[i].mat != null) Destroy(rooms[i].mat);
        rooms.Clear();
        if (maskRoot != null) { Destroy(maskRoot); maskRoot = null; }
    }

    void OnDestroy() => ClearMasks();

    void BuildMasks()
    {
        ClearMasks();
        var p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;
        if (player == null) return;

        var zones = FindObjectsByType<MapZone>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (zones == null || zones.Length == 0) return;

        maskRoot = new GameObject("[RoomOccluders]");
        int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
        if (ignoreRaycastLayer < 0) ignoreRaycastLayer = 2;

        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) return;

        // Collect all room groups (splitting L328 out from North East Room because it is separated by a solid wall + void!)
        var groupDefs = new List<(string name, List<Tilemap> floors, List<Tilemap> allTms)>();

        foreach (var z in zones)
        {
            if (z == null) continue;
            var allTms = new List<Tilemap>(z.GetComponentsInChildren<Tilemap>(true));
            var l328Floors = new List<Tilemap>();
            var l328All = new List<Tilemap>();
            var mainFloors = new List<Tilemap>();
            var mainAll = new List<Tilemap>();

            foreach (var tm in allTms)
            {
                if (tm == null) continue;
                string ln = tm.name.ToLowerInvariant();
                bool isL328 = ln.Contains("l328") || (z.name.Contains("North_East") && ln == "sets");
                bool isFloor = z.floors != null && z.floors.Contains(tm);
                if (!isFloor && (ln.Contains("floor") || ln.Contains("carpet"))) isFloor = true;

                if (isL328)
                {
                    l328All.Add(tm);
                    if (isFloor) l328Floors.Add(tm);
                }
                else
                {
                    mainAll.Add(tm);
                    if (isFloor) mainFloors.Add(tm);
                }
            }

            if (mainFloors.Count > 0)
                groupDefs.Add((z.zoneName, mainFloors, mainAll));
            if (l328Floors.Count > 0)
                groupDefs.Add(("L328 Classroom", l328Floors, l328All));
        }

        // Collect all floor cells per group so we never occlude another room's floor or shared wall border!
        var groupFloorCells = new List<HashSet<Vector2Int>>();
        for (int g = 0; g < groupDefs.Count; g++)
        {
            var set = new HashSet<Vector2Int>();
            foreach (var ftm in groupDefs[g].floors)
            {
                ftm.CompressBounds();
                var cb = ftm.cellBounds;
                for (int x = cb.xMin; x < cb.xMax; x++)
                {
                    for (int y = cb.yMin; y < cb.yMax; y++)
                    {
                        var cp = new Vector3Int(x, y, 0);
                        if (!ftm.HasTile(cp)) continue;
                        Vector3 wc = ftm.GetCellCenterWorld(cp);
                        set.Add(new Vector2Int(Mathf.FloorToInt(wc.x), Mathf.FloorToInt(wc.y)));
                    }
                }
            }
            groupFloorCells.Add(set);
        }

        for (int g = 0; g < groupDefs.Count; g++)
        {
            var def = groupDefs[g];
            var coverCells = new HashSet<Vector2Int>();
            bool hasB = false;
            Bounds fb = new Bounds();

            // 1. Always cover EVERY floor tile of this room
            foreach (var c in groupFloorCells[g])
            {
                coverCells.Add(c);
                var wc = new Vector3(c.x + 0.5f, c.y + 0.5f, 0f);
                if (!hasB) { fb = new Bounds(wc, Vector3.one); hasB = true; }
                else fb.Encapsulate(wc);
            }

            // 2. Also cover furniture & non-shared wall tiles of this room (skip cells touching another room's floor!)
            foreach (var tm in def.allTms)
            {
                if (tm == null) continue;
                tm.CompressBounds();
                var cb = tm.cellBounds;
                for (int x = cb.xMin; x < cb.xMax; x++)
                {
                    for (int y = cb.yMin; y < cb.yMax; y++)
                    {
                        var cp = new Vector3Int(x, y, 0);
                        if (!tm.HasTile(cp)) continue;
                        Vector3 wc = tm.GetCellCenterWorld(cp);
                        var key = new Vector2Int(Mathf.FloorToInt(wc.x), Mathf.FloorToInt(wc.y));
                        if (coverCells.Contains(key)) continue;

                        // Keep shared walls bordering another room's floor visible!
                        bool touchesOtherFloor = false;
                        for (int og = 0; og < groupFloorCells.Count && !touchesOtherFloor; og++)
                        {
                            if (og == g) continue;
                            var oset = groupFloorCells[og];
                            for (int dx = -1; dx <= 1 && !touchesOtherFloor; dx++)
                                for (int dy = -1; dy <= 1 && !touchesOtherFloor; dy++)
                                    if (oset.Contains(new Vector2Int(key.x + dx, key.y + dy)))
                                        touchesOtherFloor = true;
                        }
                        if (!touchesOtherFloor) coverCells.Add(key);
                    }
                }
            }

            if (coverCells.Count == 0) continue;

            // Build a single crisp quad-per-tile mesh for this room (1 draw call!)
            var verts = new List<Vector3>(coverCells.Count * 4);
            var tris = new List<int>(coverCells.Count * 6);
            foreach (var c in coverCells)
            {
                int vi = verts.Count;
                float x0 = c.x - 0.02f;
                float y0 = c.y - 0.02f;
                float x1 = c.x + 1.02f;
                float y1 = c.y + 1.02f;
                verts.Add(new Vector3(x0, y0, 0f));
                verts.Add(new Vector3(x1, y0, 0f));
                verts.Add(new Vector3(x1, y1, 0f));
                verts.Add(new Vector3(x0, y1, 0f));
                tris.Add(vi); tris.Add(vi + 2); tris.Add(vi + 1);
                tris.Add(vi); tris.Add(vi + 3); tris.Add(vi + 2);
            }

            var mesh = new Mesh { name = "RoomMask_" + def.name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();

            var go = new GameObject("Mask_" + def.name);
            go.transform.SetParent(maskRoot.transform, false);
            go.layer = ignoreRaycastLayer;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var mat = new Material(sh);
            mat.color = new Color(0f, 0f, 0f, 1f);
            mr.sharedMaterial = mat;
            mr.sortingOrder = 165; // Above tilemaps, props, NPCs, nameplates; strictly invisible to Minimap cameras!

            rooms.Add(new RoomMask
            {
                name = def.name,
                floorMaps = def.floors,
                floorBounds = fb,
                renderer = mr,
                mat = mat,
                alpha = 1f
            });
        }

        // Snap visibility immediately on frame 0 so the player's starting room isn't dark on load!
        UpdateVisibility(snap: true);
    }

    bool ContainsPoint(RoomMask rm, Vector3 p)
    {
        if (p.x < rm.floorBounds.min.x - 1f || p.x > rm.floorBounds.max.x + 1f ||
            p.y < rm.floorBounds.min.y - 1f || p.y > rm.floorBounds.max.y + 1f)
            return false;
        for (int i = 0; i < rm.floorMaps.Count; i++)
        {
            var tm = rm.floorMaps[i];
            if (tm != null && tm.HasTile(tm.WorldToCell(p))) return true;
        }
        return false;
    }

    // Allows seeing through an open doorway right next to the player if NO solid collider blocks line-of-sight!
    bool CanSeeThroughOpenDoorway(RoomMask rm, Vector3 p)
    {
        if (p.x < rm.floorBounds.min.x - 3.5f || p.x > rm.floorBounds.max.x + 3.5f ||
            p.y < rm.floorBounds.min.y - 3.5f || p.y > rm.floorBounds.max.y + 3.5f)
            return false;

        // Probe 8 directions around player at distance 2.2 units for an unobstructed floor cell in rm
        Vector2 origin = new Vector2(p.x, p.y);
        for (int i = 0; i < 8; i++)
        {
            float ang = i * Mathf.PI * 0.25f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            Vector3 probe = p + new Vector3(dir.x * 2.2f, dir.y * 2.2f, 0f);
            if (!ContainsPoint(rm, probe)) continue;

            var hits = Physics2D.RaycastAll(origin, dir, 2.2f);
            bool blocked = false;
            for (int h = 0; h < hits.Length; h++)
            {
                var c = hits[h].collider;
                if (c == null || c.isTrigger) continue;
                if (c.transform == player || c.transform.IsChildOf(player)) continue;
                blocked = true;
                break;
            }
            if (!blocked) return true;
        }
        return false;
    }

    void Update()
    {
        if (player == null || rooms.Count == 0) return;
        UpdateVisibility(snap: false);
    }

    void UpdateVisibility(bool snap)
    {
        Vector3 p = player.position;
        float speed = 6.5f;

        for (int i = 0; i < rooms.Count; i++)
        {
            var rm = rooms[i];
            bool visible = ContainsPoint(rm, p) || CanSeeThroughOpenDoorway(rm, p);
            float targetAlpha = visible ? 0f : 1f;
            rm.alpha = snap ? targetAlpha : Mathf.MoveTowards(rm.alpha, targetAlpha, Time.unscaledDeltaTime * speed);

            if (rm.mat != null)
            {
                rm.mat.color = new Color(0f, 0f, 0f, rm.alpha);
            }
            if (rm.renderer != null)
            {
                rm.renderer.enabled = rm.alpha > 0.005f;
            }
        }
    }
}
