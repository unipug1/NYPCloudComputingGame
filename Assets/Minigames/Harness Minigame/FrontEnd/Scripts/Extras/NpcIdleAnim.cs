using UnityEngine;

// Plays a short idle loop (breathing / blinking) on an NPC's sprite. Frames come from the character
// sheets in Assets/OpenHouse/Art/Characters (4 frames side by side). Added by Build Map Gameplay.
public class NpcIdleAnim : MonoBehaviour
{
    public SpriteRenderer target;
    public Sprite[] frames;
    public float framesPerSecond = 4f;
    float offset;
    NpcRoamer roamer;

    void Start()
    {
        if (target == null) target = GetComponent<SpriteRenderer>();
        roamer = GetComponentInParent<NpcRoamer>();
        offset = Random.value * 3f;
    }

    void Update()
    {
        if (target == null || frames == null || frames.Length == 0) return;
        // Roaming NPCs only animate while moving; when standing still, hold frame 0 cleanly
        if (roamer != null && !roamer.IsMoving)
        {
            if (frames[0] != null && target.sprite != frames[0]) target.sprite = frames[0];
            return;
        }
        var f = frames[Mathf.FloorToInt((Time.time + offset) * framesPerSecond) % frames.Length];
        if (f != null && target.sprite != f) target.sprite = f;
    }
}
