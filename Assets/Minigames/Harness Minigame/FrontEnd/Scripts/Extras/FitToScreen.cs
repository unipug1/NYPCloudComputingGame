using UnityEngine;

// Shrinks a tall UI panel (e.g. the sign-up form) so it always fits on screen, on short / landscape phone
// screens too, and nudges it back inside if an edge sticks out. Added at runtime by FrontEndUI.
// Never makes it bigger than its normal size.
public class FitToScreen : MonoBehaviour
{
    public float margin = 0.94f;     // use at most this share of the screen height / width
    RectTransform rt, canvasRt;
    readonly Vector3[] c = new Vector3[4];

    void Awake()
    {
        rt = (RectTransform)transform;
        var cv = GetComponentInParent<Canvas>();
        if (cv != null) canvasRt = (RectTransform)cv.rootCanvas.transform;
    }

    void LateUpdate()
    {
        if (rt == null || canvasRt == null || rt.localScale.x <= 0f) return;
        canvasRt.GetWorldCorners(c);
        Rect screen = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        rt.GetWorldCorners(c);
        Rect panel = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        if (screen.width <= 0 || screen.height <= 0 || panel.width <= 0 || panel.height <= 0) return;

        // size the panel would have at scale 1
        float k = rt.localScale.x;
        float baseW = panel.width / k, baseH = panel.height / k;
        float s = Mathf.Min(1f, screen.height * margin / baseH, screen.width * margin / baseW);
        if (Mathf.Abs(k - s) > 0.001f)
        {
            rt.localScale = new Vector3(s, s, 1);
            rt.GetWorldCorners(c);
            panel = Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
        }

        // keep it inside the screen
        float padX = screen.width * (1f - margin) / 2f, padY = screen.height * (1f - margin) / 2f;
        Vector3 shift = Vector3.zero;
        if (panel.yMax > screen.yMax - padY) shift.y = (screen.yMax - padY) - panel.yMax;
        else if (panel.yMin < screen.yMin + padY) shift.y = (screen.yMin + padY) - panel.yMin;
        if (panel.xMax > screen.xMax - padX) shift.x = (screen.xMax - padX) - panel.xMax;
        else if (panel.xMin < screen.xMin + padX) shift.x = (screen.xMin + padX) - panel.xMin;
        if (shift.sqrMagnitude > 1e-6f) rt.position += shift;
    }
}
