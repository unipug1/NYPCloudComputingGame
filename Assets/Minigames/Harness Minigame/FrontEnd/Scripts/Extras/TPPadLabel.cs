using TMPro;
using UnityEngine;

// Keeps a teleport pad's floating label in sync with its ZoneTeleporter's "Target Zone Name" ("To Lobby").
// Works in the editor too, so renaming the target updates the label straight away.
[ExecuteAlways]
[RequireComponent(typeof(ZoneTeleporter))]
public class TPPadLabel : MonoBehaviour
{
    public TextMeshPro label;
    public Transform backdrop;
    string last;

    void Update()
    {
        var tp = GetComponent<ZoneTeleporter>();
        if (tp == null || label == null) return;
        string s = "To " + (string.IsNullOrEmpty(tp.targetZoneName) ? "?" : tp.targetZoneName);
        if (s == last) return;
        last = s;
        label.text = s;
        if (backdrop != null) backdrop.localScale = new Vector3(0.22f * s.Length + 0.3f, 0.42f, 1);
    }
}
