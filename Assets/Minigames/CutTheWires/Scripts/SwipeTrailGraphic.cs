using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// renders a sharp fruit ninja style blade trail while the player swipes to cut wires
[RequireComponent(typeof(CanvasRenderer))]
public class SwipeTrailGraphic : MaskableGraphic
{
    struct TrailPoint
    {
        public Vector2 pos;
        public float time;
    }

    readonly List<TrailPoint> points = new List<TrailPoint>();
    public float maxAge = 0.16f;
    public float maxWidth = 18f;
    public Color tipColor = new Color32(255, 255, 255, 255);
    public Color tailColor = new Color32(110, 245, 255, 0);

    protected override void OnEnable()
    {
        base.OnEnable();
        if (canvasRenderer != null) canvasRenderer.cull = false;
    }

    public void AddPoint(Vector2 localPos)
    {
        float now = Time.unscaledTime;
        if (points.Count > 0 && (points[points.Count - 1].pos - localPos).sqrMagnitude < 12f) return;
        points.Add(new TrailPoint { pos = localPos, time = now });
        if (points.Count > 28) points.RemoveAt(0);
        SetVerticesDirty();
    }

    public void ClearTrail()
    {
        if (points.Count == 0) return;
        points.Clear();
        SetVerticesDirty();
    }

    void Update()
    {
        if (points.Count == 0) return;
        float now = Time.unscaledTime;
        int removed = 0;
        while (points.Count > 0 && now - points[0].time > maxAge)
        {
            points.RemoveAt(0);
            removed++;
        }
        if (removed > 0 || points.Count > 0) SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        int count = points.Count;
        if (count < 2) return;

        float now = Time.unscaledTime;
        for (int i = 0; i < count; i++)
        {
            float age = Mathf.Clamp01((now - points[i].time) / maxAge);
            float life = 1f - age;
            float along = i / (float)(count - 1);
            float w = maxWidth * life * along * 0.5f;

            Vector2 dir;
            if (i == 0) dir = points[1].pos - points[0].pos;
            else if (i == count - 1) dir = points[i].pos - points[i - 1].pos;
            else dir = points[i + 1].pos - points[i - 1].pos;

            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            dir.Normalize();
            Vector2 n = new Vector2(-dir.y, dir.x) * w;

            Color c = Color.Lerp(tailColor, tipColor, life * along);
            c.a = life;

            var v0 = UIVertex.simpleVert;
            v0.color = c;
            v0.position = points[i].pos + n;

            var v1 = UIVertex.simpleVert;
            v1.color = c;
            v1.position = points[i].pos - n;

            vh.AddVert(v0);
            vh.AddVert(v1);

            if (i > 0)
            {
                int idx = i * 2;
                vh.AddTriangle(idx - 2, idx - 1, idx);
                vh.AddTriangle(idx - 1, idx + 1, idx);
            }
        }
    }
}
