using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// draws a curved quadratic bezier wire or physics rope polyline in ui
[RequireComponent(typeof(CanvasRenderer))]
public class BezierWireGraphic : MaskableGraphic
{
    public Texture wireTexture;
    public Vector2 p0;
    public Vector2 p1;
    public Vector2 p2;
    public float thickness = 24f;
    public int segments = 22;
    public float tileLength = 44f;
    public float tStart = 0f;
    public float tEnd = 1f;
    public float uvScroll = 0f;

    Vector2[] customPoints;

    public override Texture mainTexture => wireTexture != null ? wireTexture : s_WhiteTexture;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (canvasRenderer != null) canvasRenderer.cull = false;
        SetAllDirty();
    }

    public void SetCurve(Vector2 start, Vector2 control, Vector2 end, float width, Texture tex, float tile = 44f)
    {
        customPoints = null;
        p0 = start;
        p1 = control;
        p2 = end;
        thickness = width;
        wireTexture = tex;
        tileLength = Mathf.Max(8f, tile);
        if (wireTexture != null && wireTexture.wrapMode != TextureWrapMode.Repeat)
            wireTexture.wrapMode = TextureWrapMode.Repeat;
        if (canvasRenderer != null) canvasRenderer.cull = false;
        SetVerticesDirty();
        SetMaterialDirty();
    }

    public void SetPolyline(Vector2[] pts, float width, Texture tex, float tile = 44f)
    {
        customPoints = pts;
        thickness = width;
        wireTexture = tex;
        tileLength = Mathf.Max(8f, tile);
        if (wireTexture != null && wireTexture.wrapMode != TextureWrapMode.Repeat)
            wireTexture.wrapMode = TextureWrapMode.Repeat;
        if (canvasRenderer != null) canvasRenderer.cull = false;
        SetVerticesDirty();
        SetMaterialDirty();
    }

    public void SetRange(float startT, float endT)
    {
        tStart = Mathf.Clamp01(startT);
        tEnd = Mathf.Clamp01(endT);
        SetVerticesDirty();
    }

    public static Vector2 Eval(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }

    public static Vector2 EvalTangent(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        return 2f * (1f - t) * (b - a) + 2f * t * (c - b);
    }

    public static Vector2 ComputeControl(Vector2 start, Vector2 end, float bend, float scaleRef)
    {
        Vector2 mid = (start + end) * 0.5f;
        Vector2 diff = end - start;
        if (diff.sqrMagnitude < 0.0001f || Mathf.Abs(bend) < 0.0001f) return mid;
        // normal pointing down in unity ui space so negative bend curves upward
        Vector2 perp = new Vector2(diff.y, -diff.x).normalized;
        return mid + perp * (bend * scaleRef * 1.35f);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Color32 col = color;
        float halfW = thickness * 0.5f;

        if (customPoints != null && customPoints.Length >= 2)
        {
            PopulateFromPoints(vh, customPoints, customPoints.Length, halfW, col);
            return;
        }

        if (tEnd <= tStart + 0.0005f || segments < 2) return;
        int steps = Mathf.Clamp(segments, 4, 48);
        var pts = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            float frac = i / (float)steps;
            float t = Mathf.Lerp(tStart, tEnd, frac);
            pts[i] = Eval(p0, p1, p2, t);
        }
        PopulateFromPoints(vh, pts, pts.Length, halfW, col);
    }

    void PopulateFromPoints(VertexHelper vh, Vector2[] pts, int count, float halfW, Color32 col)
    {
        float distAccum = 0f;
        for (int i = 0; i < count; i++)
        {
            Vector2 pt = pts[i];
            if (i > 0) distAccum += Vector2.Distance(pts[i - 1], pt);

            Vector2 tan;
            if (i == 0) tan = pts[1] - pts[0];
            else if (i == count - 1) tan = pts[i] - pts[i - 1];
            else tan = pts[i + 1] - pts[i - 1];

            if (tan.sqrMagnitude < 0.0001f) tan = Vector2.right;
            tan.Normalize();
            Vector2 n = new Vector2(-tan.y, tan.x) * halfW;

            float u = (distAccum / tileLength) + uvScroll;

            var vTop = UIVertex.simpleVert;
            vTop.color = col;
            vTop.position = pt + n;
            vTop.uv0 = new Vector2(u, 1f);

            var vBot = UIVertex.simpleVert;
            vBot.color = col;
            vBot.position = pt - n;
            vBot.uv0 = new Vector2(u, 0f);

            vh.AddVert(vTop);
            vh.AddVert(vBot);

            if (i > 0)
            {
                int idx = i * 2;
                vh.AddTriangle(idx - 2, idx - 1, idx);
                vh.AddTriangle(idx - 1, idx + 1, idx);
            }
        }
    }

    public static bool SegmentIntersectsCurve(
        Vector2 segA, Vector2 segB,
        Vector2 a, Vector2 b, Vector2 c,
        int steps,
        out float hitT,
        out Vector2 hitPoint)
    {
        hitT = 0.5f;
        hitPoint = Eval(a, b, c, 0.5f);

        Vector2 prev = Eval(a, b, c, 0f);
        for (int i = 1; i <= steps; i++)
        {
            float t0 = (i - 1) / (float)steps;
            float t1 = i / (float)steps;
            Vector2 curr = Eval(a, b, c, t1);
            if (SegmentsIntersect(segA, segB, prev, curr, out float u, out Vector2 pt))
            {
                hitT = Mathf.Lerp(t0, t1, u);
                hitPoint = pt;
                return true;
            }
            prev = curr;
        }
        return false;
    }

    static bool SegmentsIntersect(Vector2 p, Vector2 p2, Vector2 q, Vector2 q2, out float qFrac, out Vector2 hit)
    {
        qFrac = 0.5f;
        hit = Vector2.zero;
        Vector2 r = p2 - p;
        Vector2 s = q2 - q;
        float denom = Cross(r, s);
        if (Mathf.Abs(denom) < 0.00001f) return false;
        Vector2 qp = q - p;
        float t = Cross(qp, s) / denom;
        float u = Cross(qp, r) / denom;
        if (t >= 0f && t <= 1f && u >= 0f && u <= 1f)
        {
            qFrac = u;
            hit = q + u * s;
            return true;
        }
        return false;
    }

    static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    public static float DistanceToCurve(Vector2 pt, Vector2 a, Vector2 b, Vector2 c, int steps, out float bestT, out Vector2 closest)
    {
        bestT = 0.5f;
        closest = Eval(a, b, c, 0.5f);
        float bestSq = float.MaxValue;
        Vector2 prev = Eval(a, b, c, 0f);
        for (int i = 1; i <= steps; i++)
        {
            float t0 = (i - 1) / (float)steps;
            float t1 = i / (float)steps;
            Vector2 curr = Eval(a, b, c, t1);
            Vector2 seg = curr - prev;
            float lenSq = seg.sqrMagnitude;
            float proj = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(pt - prev, seg) / lenSq) : 0f;
            Vector2 cp = prev + seg * proj;
            float dSq = (pt - cp).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                bestT = Mathf.Lerp(t0, t1, proj);
                closest = cp;
            }
            prev = curr;
        }
        return Mathf.Sqrt(bestSq);
    }
}
