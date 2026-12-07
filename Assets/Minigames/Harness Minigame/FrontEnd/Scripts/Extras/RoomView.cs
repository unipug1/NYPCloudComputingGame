using System.Collections.Generic;
using UnityEngine;

// Shows only the room you're standing in: every other room (its tiles + the NPCs, props and visitors in it)
// is moved to a layer the main camera doesn't draw, so walls/doorways never show the room next door.
// The minimap cameras still draw everything. Added by Tools > Gameplay > Build Map Gameplay.
public class RoomView : MonoBehaviour
{
    public const int HiddenLayer = 7;          // unnamed layer 7 = "room you're not in"
    public float checkEvery = 0.15f;

    class Group { public MapZone zone; public readonly List<GameObject> objs = new List<GameObject>(); }

    readonly List<Group> groups = new List<Group>();
    readonly Dictionary<GameObject, int> original = new Dictionary<GameObject, int>();
    readonly List<Transform> movers = new List<Transform>();     // roaming visitors: their room changes
    Transform player;
    MapZone current;
    float timer;
    bool ready;

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;

        foreach (var z in MapZone.All)
        {
            if (z == null) continue;
            var g = new Group { zone = z };
            Collect(z.transform, g);
            groups.Add(g);
        }

        // everything the builder placed: goes with the room it stands in
        foreach (Transform child in transform)
        {
            if (child.GetComponent<NpcRoamer>() != null) { movers.Add(child); Remember(child); continue; }
            if (child.GetComponent<Canvas>() != null || child.GetComponent<PathGuide>() != null) continue;
            if (player != null && (child == player || player.IsChildOf(child))) continue;
            var z = MapZone.At(child.position);
            var g = z != null ? groups.Find(x => x.zone == z) : null;
            if (g != null) Collect(child, g);
        }

        // teleport pads placed by hand anywhere in the scene go with the room they stand in
        foreach (var tp in FindObjectsByType<ZoneTeleporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tp.transform.IsChildOf(transform)) continue;
            var z = MapZone.At(tp.transform.position);
            var g = z != null ? groups.Find(x => x.zone == z) : null;
            if (g != null) Collect(tp.transform, g);
        }

        // a big reference picture of the whole floor (if one is in the scene) would show through the hidden rooms
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            var sr = root.GetComponent<SpriteRenderer>();
            if (sr != null && root.layer == 0 && root.GetComponent<MapZone>() == null && sr.bounds.size.x > 50f)
                root.layer = HiddenLayer;
        }

        // main camera skips the hidden layer, the minimap cameras draw it
        foreach (var cam in Camera.allCameras)
        {
            if (cam == Camera.main) cam.cullingMask &= ~(1 << HiddenLayer);
            else if ((cam.cullingMask & (1 << 6)) != 0) cam.cullingMask |= 1 << HiddenLayer;
        }
        ready = true;
    }

    void Collect(Transform root, Group g)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.gameObject.layer != 0 || original.ContainsKey(t.gameObject)) continue;   // only map art on Default
            original[t.gameObject] = 0;
            g.objs.Add(t.gameObject);
        }
    }

    void Remember(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.gameObject.layer == 0) original[t.gameObject] = 0;
    }

    void Update()
    {
        if (!ready || player == null) return;
        timer -= Time.unscaledDeltaTime;
        if (timer > 0) return;
        timer = checkEvery;

        var z = MapZone.At(player.position);
        if (z != null && z != current)
        {
            current = z;
            foreach (var g in groups) SetLayer(g.objs, g.zone == current);
        }
        if (current == null) return;
        foreach (var m in movers)
        {
            if (m == null) continue;
            bool show = MapZone.At(m.position) == current;
            foreach (var t in m.GetComponentsInChildren<Transform>(true))
                if (original.ContainsKey(t.gameObject)) t.gameObject.layer = show ? 0 : HiddenLayer;
        }
    }

    static void SetLayer(List<GameObject> objs, bool show)
    {
        foreach (var o in objs) if (o != null) o.layer = show ? 0 : HiddenLayer;
    }
}
