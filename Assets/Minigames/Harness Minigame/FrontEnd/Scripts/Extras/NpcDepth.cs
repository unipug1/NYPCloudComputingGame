using UnityEngine;

// Temp depth sorting for NPC sprites: the player is drawn behind an NPC when standing above (north of) it,
// and in front when standing below. Added by Tools > Gameplay > Build Map Gameplay (newmap).
public class NpcDepth : MonoBehaviour
{
    public int baseOrder = 20;
    SpriteRenderer sr;
    Transform player;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        var p = GameObject.FindWithTag("Player");
        if (p != null) { player = p.transform; var psr = p.GetComponentInChildren<SpriteRenderer>(); if (psr != null) baseOrder = psr.sortingOrder; }
    }

    void LateUpdate()
    {
        if (sr == null || player == null) return;
        // the NPC's feet are at this sprite's pivot; the player's feet are about 0.5 below its centre
        sr.sortingOrder = (player.position.y - 0.5f) > transform.position.y ? baseOrder + 1 : baseOrder - 1;
    }
}
