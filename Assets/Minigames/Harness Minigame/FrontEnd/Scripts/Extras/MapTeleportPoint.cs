using System.Collections.Generic;
using UnityEngine;

// Where "Teleport here" on the big map (M) sends the player for one room.
// Build Map Gameplay makes one per room. To choose the spot yourself, put an empty GameObject whose
// name starts with "TP" inside that room's Grid object (e.g. "TP Lobby") - it's used instead.
public class MapTeleportPoint : MonoBehaviour
{
    public string roomName;
    public Transform target;          // your "TP ..." object, if there is one

    public static readonly List<MapTeleportPoint> All = new List<MapTeleportPoint>();
    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public Vector3 Position => target != null ? target.position : transform.position;

    public static MapTeleportPoint For(string room) => All.Find(p => p != null && p.roomName == room);
}
