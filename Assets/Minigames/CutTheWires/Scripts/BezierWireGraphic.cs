using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// draws straight or smoothly bent routed cables in ui with tiled texture support
[RequireComponent(typeof(CanvasRenderer))]
public class BezierWireGraphic : MaskableGraphic
{
    public Texture wireTexture;
    public float thickness = 28f;
    public float tileLength = 48f;
    public float tStart = 0f;
    public float tEnd = 1f;
    public float uvScroll = 0f;

    Vector2[] pathPoints;

    public override Texture mainTexture => wireTexture != null ? wireTexture : s_WhiteTexture;

    protected override void OnEnable()
    {
        base.OnEnable();
        if (canvasRenderer != null) canvasRenderer.cull = false;
        SetAllDirty();
    }

    public void SetPath(Vector2[] pts, float width, Texture tex, float tile = 48f)
    {
        pathPoints = pts;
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

    // builds a clean straight or smoothly filleted routed path through elbow waypoints
    public static Vector2[] BuildRoutedPath(Vector2 start, Vector2[] elbows, Vector2 end, float cornerRadius = 56f)
    {
        var raw = new List<Vector2> { start };
        if (elbows != null)
        {
            for (int i = 0; i < elbows.Length; i++) raw.Add(elbows[i]);
        }
        raw.Add(end);

        if (raw.Count == 2) return raw.ToArray();

        var smooth = new List<Vector2> { raw[0] };
        const int arcSteps = 6;

        for (int i = 1; i < raw.Count - 1; i++)
        {
            Vector2 prev = raw[i - 1];
            Vector2 corner = raw[i];
            Vector2 next = raw[i + 1];

            Vector2 dIn = corner - prev;
            Vector2 dOut = next - corner;
            float lenIn = dIn.magnitude;
            float lenOut = dOut.magnitude;
            if (lenIn < 1f || lenOut < 1f)
            {
                smooth.Add(corner);
                continue;
            }

            float rad = Mathf.Min(cornerRadius, lenIn * 0.42f, lenOut * 0.42f);
            Vector2 pEnter = corner - dIn.normalized * rad;
            Vector2 pExit = corner + dOut.normalized * rad;

            for (int s = 0; s <= arcSteps; s++)
            {
                float u = s / (float)arcSteps;
                float inv = 1f - u;
                Vector2 pt = inv * inv * pEnter + 2f * inv * u * corner + u * u * pExit;
                smooth.Add(pt);
            }
        }

        smooth.Add(raw[raw.Count - 1]);
        return smooth.ToArray();
    }

    // adds subtle natural gravity droop to suspended solid cables so they read as cuttable
    public static Vector2[] BuildSaggingPath(Vector2 start, Vector2[] elbows, Vector2 end, float cornerRadius = 56f, float sagFactor = 0.055f)
    {
        Vector2[] basePts = BuildRoutedPath(start, elbows, end, cornerRadius);
        if (basePts == null || basePts.Length < 2) return basePts;

        // subdivide straight two point spans so gravity sag curves smoothly like a bridge cable
        if (basePts.Length == 2)
        {
            float horiz = Mathf.Abs(end.x - start.x);
            float sag = Mathf.Clamp(horiz * sagFactor, 0f, 24f);
            if (sag < 1.5f) return basePts;
            const int sub = 12;
            var pts = new Vector2[sub + 1];
            for (int i = 0; i <= sub; i++)
            {
                float t = i / (float)sub;
                Vector2 p = Vector2.Lerp(start, end, t);
                p.y -= Mathf.Sin(t * Mathf.PI) * sag;
                pts[i] = p;
            }
            return pts;
        }

        // gentle sag along multi segment routed cables
        float totalHoriz = Mathf.Abs(end.x - start.x);
        float maxSag = Mathf.Clamp(totalHoriz * (sagFactor * 0.45f), 0f, 12f);
        if (maxSag < 1f) return basePts;
        float totalLen = ComputeTotalLength(basePts);
        float accum = 0f;
        var res = new Vector2[basePts.Length];
        res[0] = basePts[0];
        for (int i = 1; i < basePts.Length; i++)
        {
            accum += Vector2.Distance(basePts[i - 1], basePts[i]);
            float u = totalLen > 0.01f ? accum / totalLen : 0f;
            Vector2 p = basePts[i];
            p.y -= Mathf.Sin(u * Mathf.PI) * maxSag;
            res[i] = p;
        }
        return res;
    }

    public static float ComputeTotalLength(Vector2[] pts)
    {
        if (pts == null || pts.Length < 2) return 0f;
        float total = 0f;
        for (int i = 1; i < pts.Length; i++) total += Vector2.Distance(pts[i - 1], pts[i]);
        return total;
    }

    public static Vector2 EvalPath(Vector2[] pts, float normalizedT)
    {
        if (pts == null || pts.Length == 0) return Vector2.zero;
        if (pts.Length == 1) return pts[0];
        float total = ComputeTotalLength(pts);
        if (total < 0.0001f) return pts[0];
        float target = Mathf.Clamp01(normalizedT) * total;
        float accum = 0f;
        for (int i = 1; i < pts.Length; i++)
        {
            float seg = Vector2.Distance(pts[i - 1], pts[i]);
            if (accum + seg >= target && seg > 0.0001f)
            {
                float f = (target - accum) / seg;
                return Vector2.Lerp(pts[i - 1], pts[i], f);
            }
            accum += seg;
        }
        return pts[pts.Length - 1];
    }

    public static Vector2[] ExtractSubPath(Vector2[] pts, float startT, float endT)
    {
        if (pts == null || pts.Length < 2) return pts;
        float total = ComputeTotalLength(pts);
        if (total < 0.0001f) return pts;

        float dStart = Mathf.Clamp01(startT) * total;
        float dEnd = Mathf.Clamp01(endT) * total;
        if (dEnd <= dStart + 0.01f) return new Vector2[0];

        var result = new List<Vector2>();
        float accum = 0f;

        for (int i = 1; i < pts.Length; i++)
        {
            Vector2 a = pts[i - 1];
            Vector2 b = pts[i];
            float seg = Vector2.Distance(a, b);
            if (seg < 0.0001f) continue;

            float nextAccum = accum + seg;
            if (nextAccum >= dStart && accum <= dEnd)
            {
                float f0 = Mathf.Clamp01((dStart - accum) / seg);
                float f1 = Mathf.Clamp01((dEnd - accum) / seg);
                Vector2 pA = Vector2.Lerp(a, b, f0);
                Vector2 pB = Vector2.Lerp(a, b, f1);
                if (result.Count == 0) result.Add(pA);
                if ((result[result.Count - 1] - pB).sqrMagnitude > 0.25f) result.Add(pB);
            }
            accum = nextAccum;
        }
        return result.ToArray();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pathPoints == null || pathPoints.Length < 2 || tEnd <= tStart + 0.0005f) return;

        Vector2[] activePts = (tStart <= 0.0005f && tEnd >= 0.9995f)
            ? pathPoints
            : ExtractSubPath(pathPoints, tStart, tEnd);

        if (activePts == null || activePts.Length < 2) return;

        float halfW = thickness * 0.5f;
        Color32 col = color;
        float distAccum = 0f;

        for (int i = 0; i < activePts.Length; i++)
        {
            Vector2 pt = activePts[i];
            if (i > 0) distAccum += Vector2.Distance(activePts[i - 1], pt);

            Vector2 tan;
            if (i == 0) tan = activePts[1] - activePts[0];
            else if (i == activePts.Length - 1) tan = activePts[i] - activePts[i - 1];
            else
            {
                Vector2 t1 = (activePts[i] - activePts[i - 1]).normalized;
                Vector2 t2 = (activePts[i + 1] - activePts[i]).normalized;
                tan = t1 + t2;
                if (tan.sqrMagnitude < 0.0001f) tan = t2;
            }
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

    public static bool SegmentIntersectsPath(
        Vector2 segA, Vector2 segB,
        Vector2[] pts,
        out float hitT,
        out Vector2 hitPoint)
    {
        hitT = 0.5f;
        hitPoint = Vector2.zero;
        if (pts == null || pts.Length < 2) return false;

        float total = ComputeTotalLength(pts);
        if (total < 0.0001f) return false;

        float accum = 0f;
        for (int i = 1; i < pts.Length; i++)
        {
            float seg = Vector2.Distance(pts[i - 1], pts[i]);
            if (SegmentsIntersect(segA, segB, pts[i - 1], pts[i], out float u, out Vector2 pt))
            {
                hitT = Mathf.Clamp01((accum + seg * u) / total);
                hitPoint = pt;
                return true;
            }
            accum += seg;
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

    public static float DistanceToPath(Vector2 pt, Vector2[] pts, out float bestT, out Vector2 closest)
    {
        bestT = 0.5f;
        closest = Vector2.zero;
        if (pts == null || pts.Length < 2) return float.MaxValue;

        float total = ComputeTotalLength(pts);
        float bestSq = float.MaxValue;
        float accum = 0f;

        for (int i = 1; i < pts.Length; i++)
        {
            Vector2 a = pts[i - 1];
            Vector2 b = pts[i];
            Vector2 seg = b - a;
            float segLen = seg.magnitude;
            float lenSq = seg.sqrMagnitude;
            float proj = lenSq > 0.0001f ? Mathf.Clamp01(Vector2.Dot(pt - a, seg) / lenSq) : 0f;
            Vector2 cp = a + seg * proj;
            float dSq = (pt - cp).sqrMagnitude;
            if (dSq < bestSq)
            {
                bestSq = dSq;
                bestT = total > 0.0001f ? Mathf.Clamp01((accum + segLen * proj) / total) : 0.5f;
                closest = cp;
            }
            accum += segLen;
        }
        return Mathf.Sqrt(bestSq);
    }
}
