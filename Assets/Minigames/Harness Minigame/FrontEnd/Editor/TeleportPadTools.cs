#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Open House > Add TP pad pair
// Makes two linked teleport pads (A <-> B) in the open scene, under "TP Pads (manual)" (outside
// "Gameplay (generated)", so Build Map Gameplay never deletes them). Each pad:
//   - press E on it to travel (Interactable -> ZoneTeleporter.Go)
//   - lands you on its "Arrival" point, which is a child of the OTHER pad (move it to change the landing spot)
//   - shows "To <Target Zone Name>" above it, a dot on the minimap, and is used by the quest path guide
//     (dots lead to the pad when a quest is only reachable through it) - no re-bake needed.
// Move pad A and pad B where you want them, then set each pad's "Target Zone Name" (e.g. "Lobby").
public static class TeleportPadTools
{
    const string ART = "Assets/Minigames/Harness Minigame/FrontEnd/Art/Gameplay/";
    const string PARENT = "TP Pads (manual)";
    static readonly Color PadColor = new Color32(90, 200, 255, 255);

    [MenuItem("Tools/Open House/Add TP pad pair")]
    public static void AddPair()
    {
        var parent = GameObject.Find(PARENT);
        if (parent == null) { parent = new GameObject(PARENT); Undo.RegisterCreatedObjectUndo(parent, "TP pads"); }

        Vector3 at = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        at.z = 0;
        int n = parent.transform.childCount / 2 + 1;
        var a = Pad(parent.transform, "TP " + n + "A", at);
        var b = Pad(parent.transform, "TP " + n + "B", at + new Vector3(5, 0, 0));
        Link(a, b); Link(b, a);
        Selection.activeGameObject = a;
        EditorSceneManager.MarkSceneDirty(parent.scene);
        Debug.Log("[TP] Added " + a.name + " <-> " + b.name + ". Move both pads, then set each one's Target Zone Name. " +
                  "The 'Arrival' child of each pad is where you land when you come FROM the other pad.");
    }

    static GameObject Pad(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "TP pad");
        go.transform.SetParent(parent, false);
        go.transform.position = pos;

        int order = 10;
        var player = GameObject.FindWithTag("Player");
        var psr = player != null ? player.GetComponentInChildren<SpriteRenderer>() : null;
        if (psr != null) order = psr.sortingOrder;
        var circle = AssetDatabase.LoadAssetAtPath<Sprite>(ART + "circle.png");
        var box = AssetDatabase.LoadAssetAtPath<Sprite>(ART + "box.png");

        var trig = go.AddComponent<CircleCollider2D>(); trig.isTrigger = true; trig.radius = 1.4f;
        Sprite(go.transform, "Ring", circle, PadColor, order - 1, 1.8f);
        Sprite(go.transform, "Core", circle, new Color(1, 1, 1, 0.85f), order, 1.1f);
        var mm = Sprite(go.transform, "MinimapIcon", circle, PadColor, order + 100, 2.4f);
        mm.gameObject.layer = 6;     // minimap layer

        var lblGo = new GameObject("Name");
        lblGo.transform.SetParent(go.transform, false);
        lblGo.transform.localPosition = new Vector3(0, 1.1f, 0);
        var t = lblGo.AddComponent<TextMeshPro>();
        t.text = "To ?"; t.fontSize = 3; t.color = PadColor; t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap; t.rectTransform.sizeDelta = new Vector2(8, 1);
        t.GetComponent<MeshRenderer>().sortingOrder = order + 81;
        var bg = Sprite(lblGo.transform, "Backdrop", box, new Color(0, 0, 0, 0.55f), order + 80, 1f);
        bg.transform.localScale = new Vector3(1.2f, 0.42f, 1);

        var tp = go.AddComponent<ZoneTeleporter>();
        tp.targetZoneName = "";
        var lab = go.AddComponent<TPPadLabel>(); lab.label = t; lab.backdrop = bg.transform;

        var it = go.AddComponent<Interactable>();
        var so = new SerializedObject(it);
        so.FindProperty("prompt").stringValue = "Teleport";
        so.FindProperty("interactionArea").objectReferenceValue = trig;
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEventTools.AddPersistentListener(it.OnInteract, tp.Go);
        return go;
    }

    // pad 'from' lands you next to pad 'to'
    static void Link(GameObject from, GameObject to)
    {
        var arrival = new GameObject("Arrival (from " + from.name + ")");
        arrival.transform.SetParent(to.transform, false);
        arrival.transform.localPosition = new Vector3(0, -1.6f, 0);
        from.GetComponent<ZoneTeleporter>().arrivalPoint = arrival.transform;
        EditorUtility.SetDirty(from.GetComponent<ZoneTeleporter>());
    }

    static SpriteRenderer Sprite(Transform parent, string name, Sprite s, Color c, int order, float scale)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(scale, scale, 1);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.color = c; sr.sortingOrder = order;
        return sr;
    }
}
#endif
