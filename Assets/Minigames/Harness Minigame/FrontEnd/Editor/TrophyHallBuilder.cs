#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Tools > Open House > Build Trophy Hall (Winner Room)
// Builds SIT_LVL3_WinnerRoom in newmap from the Map tiles: a trophy hall in the middle (the 4 quest trophies)
// with a room for each SIT course around it, like a Roblox trophy lobby. Then rebuilds the map gameplay,
// which fills it (trophies, course booths, info points, signs, pad back to the lobby).
// Re-running it rebuilds the hall. Move the whole SIT_LVL3_WinnerRoom object anywhere you like.
public static class TrophyHallBuilder
{
    const string SCENE = "Assets/Scenes/newmap.unity";
    const string ROOT = "SIT_LVL3_WinnerRoom";
    const string TILES = "Assets/Map/Tiles/";
    static readonly Vector3 PLACE = new Vector3(-124, -140, 0);   // below the main map, only reachable by teleport

    [MenuItem("Tools/Open House/Build Trophy Hall (Winner Room)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(SCENE, OpenSceneMode.Single);
        foreach (var g in scene.GetRootGameObjects().Where(g => g.name == ROOT || g.name == ROOT + " (generated)").ToList())
            Object.DestroyImmediate(g);

        // all tiles come from Assets/Map: floors as before, walls in the same beige SIT wall style as the main map
        TileBase hallFloor = T("Tiles Recent 1_185"), roomFloor = T("Room_Builder_free_16x16_126");
        TileBase wallVoid = T("SIT-Lvl3-New-Walls_13"), faceTop = T("SIT-Lvl3-New-Walls_10"), faceMid = T("SIT-Lvl3-New-Walls_19"), faceBottom = T("SIT-Lvl3-New-Walls_28");
        if (hallFloor == null || roomFloor == null || wallVoid == null || faceTop == null || faceMid == null || faceBottom == null)
        { Debug.LogError("[TrophyHall] Missing Map tiles."); return; }

        var root = new GameObject(ROOT, typeof(Grid));
        root.transform.position = PLACE;
        var layout = root.AddComponent<TrophyHallLayout>();

        // compact hall (18 x 11) + 5 small rooms (8 x 6) + short corridors
        var hall = new RectInt(0, 0, 18, 11);
        var rooms = new[]
        {
            new RectInt(-11, 6, 8, 6),  new RectInt(-11, -1, 8, 6),      // left: C43, C35
            new RectInt(21, 6, 8, 6),   new RectInt(21, -1, 8, 6),       // right: C85, C54
            new RectInt(5, 14, 8, 6),                                     // top: C36
        };
        var corridors = new[]
        {
            new RectInt(-3, 7, 3, 3), new RectInt(-3, 0, 3, 3),
            new RectInt(18, 7, 3, 3), new RectInt(18, 0, 3, 3),
            new RectInt(7, 11, 4, 3),
        };
        layout.hall = hall;
        layout.courseRooms = rooms;
        layout.doorSigns = new[] { new Vector2(1.5f, 9.6f), new Vector2(1.5f, 3.6f), new Vector2(16.5f, 9.6f), new Vector2(16.5f, 3.6f), new Vector2(9f, 10.4f) };
        layout.arrival = new Vector2(9f, 2.5f);
        layout.exitPad = new Vector2(9f, 1f);
        layout.host = new Vector2(9f, 8.2f);
        layout.trophies = new[] { new Vector2(3f, 5.5f), new Vector2(7f, 5.5f), new Vector2(11f, 5.5f), new Vector2(15f, 5.5f) };

        var floorMap = Layer(root, "floor", 0, false);
        var walls = Layer(root, "walls", 2, true);
        var floor = new HashSet<Vector2Int>();
        void Fill(Tilemap tm, RectInt r, TileBase t) { foreach (var p in r.allPositionsWithin) { tm.SetTile((Vector3Int)p, t); floor.Add(p); } }

        Fill(floorMap, hall, hallFloor);
        foreach (var c in corridors) Fill(floorMap, c, hallFloor);
        for (int i = 0; i < rooms.Length; i++)
        {
            var course = i < OHContent.Courses.Length ? OHContent.Courses[i] : default;
            var carpet = Layer(root, "carpet " + (course.code ?? ("room " + i)), 1, false);
            carpet.color = course.name != null ? Color.Lerp(course.color, Color.white, 0.45f) : Color.white;
            Fill(carpet, rooms[i], roomFloor);
        }

        // walls, top-down style: a 3-tile beige wall face above every floor edge that faces north,
        // and dark solid wall everywhere else around the rooms (like the main map's outer walls)
        var faces = new Dictionary<Vector2Int, TileBase>();
        foreach (var p in floor)
        {
            if (floor.Contains(p + Vector2Int.up)) continue;
            for (int k = 1; k <= 3; k++)
            {
                var q = new Vector2Int(p.x, p.y + k);
                if (floor.Contains(q)) break;
                faces[q] = k == 1 ? faceBottom : k == 2 ? faceMid : faceTop;
            }
        }
        // wide dark margin so the camera never sees past the edge of the hall
        int minX = floor.Min(p => p.x) - 14, maxX = floor.Max(p => p.x) + 14, minY = floor.Min(p => p.y) - 10, maxY = floor.Max(p => p.y) + 10;
        for (int x = minX; x <= maxX; x++)
            for (int y = minY; y <= maxY; y++)
            {
                var q = new Vector2Int(x, y);
                if (floor.Contains(q)) continue;
                walls.SetTile((Vector3Int)q, faces.TryGetValue(q, out var ft) ? ft : wallVoid);
            }

        EditorUtility.SetDirty(root);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[TrophyHall] Built " + ROOT + " (hall + " + rooms.Length + " course rooms). Building gameplay...");
        MapGameplayBuilder.Build();
    }

    // a tile from Assets/Map/Tiles: by file name, or else any Map tile that uses the sprite of that name
    static Dictionary<string, TileBase> bySprite;
    static TileBase T(string n)
    {
        var t = AssetDatabase.LoadAssetAtPath<TileBase>(TILES + n + ".asset");
        if (t != null) return t;
        if (bySprite == null)
        {
            bySprite = new Dictionary<string, TileBase>();
            foreach (var guid in AssetDatabase.FindAssets("t:Tile", new[] { "Assets/Map" }))
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(AssetDatabase.GUIDToAssetPath(guid));
                if (tile != null && tile.sprite != null && !bySprite.ContainsKey(tile.sprite.name)) bySprite[tile.sprite.name] = tile;
            }
        }
        if (bySprite.TryGetValue(n, out t)) return t;
        Debug.LogWarning("[TrophyHall] No Map tile for " + n);
        return null;
    }

    static Tilemap Layer(GameObject root, string name, int order, bool solid)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var tm = go.AddComponent<Tilemap>();
        var r = go.AddComponent<TilemapRenderer>();
        r.sortingOrder = order;
        if (solid) go.AddComponent<TilemapCollider2D>();
        return tm;
    }
}
#endif
