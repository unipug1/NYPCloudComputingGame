using UnityEngine;

// The player's icon on the minimap: a bigger copy of the player's current sprite (so it faces and walks the same way).
// Added by Tools > Gameplay > Build Map Gameplay.
public class MinimapMirror : MonoBehaviour
{
    public SpriteRenderer source;
    SpriteRenderer sr;

    void Awake() => sr = GetComponent<SpriteRenderer>();

    void LateUpdate()
    {
        if (source == null || sr == null) return;
        if (sr.sprite != source.sprite) sr.sprite = source.sprite;
        sr.flipX = source.flipX;
    }
}
