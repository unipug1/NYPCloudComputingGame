using UnityEngine;
using UnityEngine.UI;

// Plays a short idle loop on a UI Image (e.g. Pixel's portrait in the Harness game). Added by
// Tools > Open House > Decorate Harness screens.
public class UIIdleAnim : MonoBehaviour
{
    public Image target;
    public Sprite[] frames;
    public float framesPerSecond = 4f;

    void Update()
    {
        if (target == null || frames == null || frames.Length == 0) return;
        var f = frames[Mathf.FloorToInt(Time.unscaledTime * framesPerSecond) % frames.Length];
        if (f != null && target.sprite != f) target.sprite = f;
    }
}
