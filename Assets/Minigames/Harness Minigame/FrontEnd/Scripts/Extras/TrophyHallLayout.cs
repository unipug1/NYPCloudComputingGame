using UnityEngine;

// Layout of the generated Winner Room (Tools > Open House > Build Trophy Hall).
// A trophy hall (lobby) with the 4 quest trophies, and one room per NYP School of IT course off it.
// All positions are in cells, relative to this Grid. Map Gameplay Builder reads this to place
// the trophies, course booths, signs and the way back.
public class TrophyHallLayout : MonoBehaviour
{
    public RectInt hall = new RectInt(0, 0, 24, 16);
    public RectInt[] courseRooms;          // index = OHContent.Courses index
    public Vector2[] doorSigns;            // where each room's name hangs in the hall
    public Vector2 arrival = new Vector2(11.5f, 2.5f);
    public Vector2 exitPad = new Vector2(11.5f, 1f);
    public Vector2 host = new Vector2(11.5f, 13.5f);
    public Vector2[] trophies = { new Vector2(5.5f, 8.5f), new Vector2(9.5f, 8.5f), new Vector2(13.5f, 8.5f), new Vector2(17.5f, 8.5f) };

    public Vector3 World(Vector2 cell) => transform.TransformPoint(new Vector3(cell.x, cell.y, 0));
}
