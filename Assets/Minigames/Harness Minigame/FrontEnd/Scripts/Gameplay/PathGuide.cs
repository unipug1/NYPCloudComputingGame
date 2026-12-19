using System.Collections.Generic;
using UnityEngine;

// Draws a walking path (moving dots) from the player to the quest picked in the quest panel.
// The walkable grid is baked by Tools > Gameplay > Build Map Gameplay (floors = walkable,
// tilemaps with colliders + NPC/station bodies = blocked), so nothing heavy runs at start-up.
// Teleport pads (ZoneTeleporter + Arrival Point, e.g. made with Tools > Open House > Add TP pad pair) are links in the
// path: if the quest is only reachable through a pad, the dots lead to that pad and the ring sits on it; after you
// teleport, the path carries on from the other side. Pads are picked up automatically, no re-bake needed.
public class PathGuide : MonoBehaviour
{
    [Header("Baked grid (filled by the builder)")]
    public Vector2 origin;          // world position of cell (0,0)'s centre
    public float cell = 1f;
    public int width, height;
    [HideInInspector] public byte[] walk;   // 1 = walkable

    [Header("Look")]
    public bool showFloorDots = false;
    public bool showMinimapTrail = true;
    public int minimapLayer = 6;
    public float minimapDotSize = 0.9f;
    public float minimapSpacing = 1.45f;
    public Sprite dotSprite;
    public Color dotColor = new Color(0.25f, 0.95f, 1f, 0.98f);
    public float dotSize = 0.28f;
    public float spacing = 0.9f;
    public float speed = 2.2f;
    public int sortingOrder = 5;
    int sortingLayerID;
    public float arriveDistance = 3.5f;
    [Tooltip("Hide the guide (keep the ring) when the quest is this close AND in plain sight")]
    public float seeDistance = 7f;
    public float repathEvery = 0.35f;

    Transform player;
    string trackedQuest;
    Vector3 targetPos;
    readonly List<Vector2> path = new List<Vector2>();
    readonly List<SpriteRenderer> dots = new List<SpriteRenderer>();
    SpriteRenderer ring;
    SpriteRenderer minimapBeacon;
    Sprite fallbackDotSprite;
    Sprite[] exclamFrames;
    float repathTimer, scroll;
    Vector2Int lastStart = new Vector2Int(int.MinValue, 0);
    bool warned;

    public static Vector3? CurrentGuideTarget { get; private set; }
    public static bool IsNearTarget { get; private set; }

    // teleport links: entry cell -> exit cell (refreshed every few seconds, so pads you place are picked up)
    struct Link { public int entry, exit; public Vector3 pad; }
    readonly List<Link> links = new List<Link>();
    float linkTimer;
    Vector3? viaPad;                        // set when the route goes through a teleport pad
    float[] wallCost;                       // extra cost next to walls, so the path keeps to the middle of corridors

    void Start()
    {
        var p = GameObject.FindWithTag("Player");
        if (p) player = p.transform;
        // draw on the player's sorting layer, just under the player, so the floor never hides the dots
        var psr = p ? p.GetComponentInChildren<SpriteRenderer>() : null;
        if (psr != null) { sortingLayerID = psr.sortingLayerID; sortingOrder = psr.sortingOrder - 1; }
        if (dotSprite == null) dotSprite = BuildCircleSprite();
        fallbackDotSprite = dotSprite;
        int mmLayer = LayerMask.NameToLayer("Minimap");
        if (mmLayer >= 0) minimapLayer = mmLayer;

        ring = NewSprite("Quest Target Exclamation");
        exclamFrames = new Sprite[] {
            Resources.Load<Sprite>("PixelHUD/exclam_0"),
            Resources.Load<Sprite>("PixelHUD/exclam_1"),
            Resources.Load<Sprite>("PixelHUD/exclam_2")
        };
        if (exclamFrames[0] != null)
        {
            ring.sprite = exclamFrames[0];
            ring.sortingOrder = sortingOrder + 12;
        }
        ring.gameObject.SetActive(false);

        minimapBeacon = NewSprite("Minimap Target Beacon");
        minimapBeacon.gameObject.layer = minimapLayer;
        minimapBeacon.sortingOrder = 505;
        minimapBeacon.color = new Color32(245, 192, 74, 255);
        minimapBeacon.gameObject.SetActive(false);
    }

    void Update()
    {
        var nav = QuestNavigator.Instance;
        string q = nav != null ? nav.TrackedQuest : null;
        var area = string.IsNullOrEmpty(q) ? null : MapArea.ForQuest(q);
        if (player == null || area == null || walk == null || walk.Length != width * height) { HideAll(); CurrentGuideTarget = null; IsNearTarget = false; trackedQuest = null; return; }

        if (q != trackedQuest) { trackedQuest = q; repathTimer = 0; lastStart = new Vector2Int(int.MinValue, 0); }
        targetPos = QuestNpcState.GuideTarget(q, area.transform.position);   // talk-in-order quests move the target along
        bool nearFinalTarget = viaPad == null && Vector2.Distance(player.position, targetPos) <= Mathf.Max(3.5f, arriveDistance);
        IsNearTarget = nearFinalTarget;

        // Hide '!' while talking to an NPC or once this quest is already completed!
        var qm = QuestManager.Instance;
        var qObj = qm != null ? qm.quests.Find(x => x.questName == q) : null;
        bool inDialogue = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        bool hideMarker = inDialogue || (qObj != null && qObj.completed);
        CurrentGuideTarget = (hideMarker || nearFinalTarget) ? null : (viaPad ?? targetPos);
        if (hideMarker)
        {
            if (ring != null && ring.gameObject.activeSelf) ring.gameObject.SetActive(false);
            HideDots();
            return;
        }

        // Animated 3-frame pixel exclamation mark floating cleanly above the quest target!
        ring.gameObject.SetActive(true);
        Vector3 markerPos = viaPad ?? targetPos;
        ring.transform.position = markerPos + new Vector3(0f, 1.55f, 0f);
        if (exclamFrames != null && exclamFrames.Length > 0 && exclamFrames[0] != null)
        {
            int fi = Mathf.FloorToInt(Time.time * 5f) % exclamFrames.Length;
            ring.sprite = exclamFrames[fi];
            ring.transform.localScale = Vector3.one * 0.9f;
            ring.color = Color.white;
        }
        else
        {
            float pulse = 1.6f + 0.35f * Mathf.Sin(Time.time * 5f);
            ring.transform.localScale = new Vector3(pulse, pulse, 1);
            var rc = dotColor; rc.a = 0.35f + 0.2f * Mathf.Sin(Time.time * 5f); ring.color = rc;
        }

        if (!showFloorDots && !showMinimapTrail) { HideDots(); return; }
        if (nearFinalTarget) { HideDots(); return; }
        // close and in plain sight (same room, nothing in the way): the ring is enough
        if (viaPad == null && InSight(player.position, targetPos)) { HideDots(); return; }

        if (minimapBeacon != null)
        {
            minimapBeacon.gameObject.SetActive(showMinimapTrail);
            if (showMinimapTrail)
            {
                minimapBeacon.transform.position = markerPos;
                float beaconScale = 1.45f + 0.25f * Mathf.Sin(Time.time * 5.5f);
                minimapBeacon.transform.localScale = new Vector3(beaconScale, beaconScale, 1f);
            }
        }

        repathTimer -= Time.deltaTime;
        var start = ToCell(player.position);
        if (repathTimer <= 0 || (start != lastStart && repathTimer < repathEvery * 0.5f))
        {
            repathTimer = repathEvery;
            lastStart = start;
            FindPath(player.position, targetPos);
        }
        DrawDots();
    }

    bool InSight(Vector3 a, Vector3 b)
    {
        if (Vector2.Distance(a, b) > seeDistance) return false;
        var za = MapZone.At(a); var zb = MapZone.At(b);
        if (za != null && zb != null && za != zb) return false;
        var ca = NearestOpen(ToCell(a), 2); var cb = NearestOpen(ToCell(b), 2);
        return In(ca) && In(cb) && ClearLine(ca, cb);
    }

    // cells beside a wall cost a bit more, two cells away a little more, so routes keep to the middle
    void BuildWallCost()
    {
        wallCost = new float[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                if (walk[y * width + x] == 0) continue;
                float c = 0;
                for (int dy = -2; dy <= 2 && c < 0.8f; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        if (!Open(new Vector2Int(x + dx, y + dy)))
                        {
                            c = Mathf.Max(c, (Mathf.Abs(dx) <= 1 && Mathf.Abs(dy) <= 1) ? 0.8f : 0.3f);
                        }
                    }
                wallCost[y * width + x] = c;
            }
    }

    // ---------------- grid ----------------
    Vector2Int ToCell(Vector3 w) => new Vector2Int(Mathf.RoundToInt((w.x - origin.x) / cell), Mathf.RoundToInt((w.y - origin.y) / cell));
    Vector2 ToWorld(Vector2Int c) => new Vector2(origin.x + c.x * cell, origin.y + c.y * cell);
    bool In(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;
    bool Open(Vector2Int c) => In(c) && walk[c.y * width + c.x] != 0;

    Vector2Int NearestOpen(Vector2Int c, int maxR = 6)
    {
        if (Open(c)) return c;
        for (int r = 1; r <= maxR; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                    var n = new Vector2Int(c.x + dx, c.y + dy);
                    if (Open(n)) return n;
                }
        return new Vector2Int(-1, -1);
    }

    static readonly Vector2Int[] Dirs =
    {
        new Vector2Int(1,0), new Vector2Int(-1,0), new Vector2Int(0,1), new Vector2Int(0,-1),
        new Vector2Int(1,1), new Vector2Int(1,-1), new Vector2Int(-1,1), new Vector2Int(-1,-1)
    };

    // A* with no corner cutting, then straightened where there's a clear line
    void FindPath(Vector3 from, Vector3 to)
    {
        path.Clear();
        viaPad = null;
        linkTimer -= repathEvery;
        if (linkTimer <= 0) { linkTimer = 2f; RefreshLinks(); }
        var s = NearestOpen(ToCell(from));
        var g = NearestOpen(ToCell(to));
        if (!In(s) || !In(g)) return;
        if (wallCost == null || wallCost.Length != width * height) BuildWallCost();

        int n = width * height;
        var gScore = new float[n];
        var came = new int[n];
        var closed = new bool[n];
        var viaTp = new bool[n];                      // reached this cell by teleporting
        Dictionary<int, List<Link>> byEntry = null;
        if (links.Count > 0)
        {
            byEntry = new Dictionary<int, List<Link>>();
            foreach (var l in links) { if (!byEntry.TryGetValue(l.entry, out var ls)) byEntry[l.entry] = ls = new List<Link>(); ls.Add(l); }
        }
        float hw = links.Count > 0 ? 0f : 1f;         // with teleports the straight-line guess can mislead: plain Dijkstra
        for (int i = 0; i < n; i++) { gScore[i] = float.MaxValue; came[i] = -1; }
        var open = new Heap();
        int si = s.y * width + s.x, gi = g.y * width + g.x;
        gScore[si] = 0; open.Push(si, hw * H(s, g));

        int guard = 0;
        int best = si; float bestH = H(s, g);          // closest we got, in case there's no way in yet
        while (open.Count > 0 && guard++ < 60000)
        {
            int cur = open.Pop();
            if (cur == gi) break;
            if (closed[cur]) continue;
            closed[cur] = true;
            var c = new Vector2Int(cur % width, cur / width);
            float hc = H(c, g);
            if (hc < bestH) { bestH = hc; best = cur; }
            for (int d = 0; d < 8; d++)
            {
                var nb = c + Dirs[d];
                if (!Open(nb)) continue;
                if (d >= 4 && (!Open(new Vector2Int(nb.x, c.y)) || !Open(new Vector2Int(c.x, nb.y)))) continue;   // no corner cutting
                int ni = nb.y * width + nb.x;
                if (closed[ni]) continue;
                float ng = gScore[cur] + (d >= 4 ? 1.4142f : 1f) + wallCost[ni];
                if (ng >= gScore[ni]) continue;
                gScore[ni] = ng; came[ni] = cur; viaTp[ni] = false;
                open.Push(ni, ng + hw * H(nb, g));
            }
            if (byEntry != null && byEntry.TryGetValue(cur, out var outs))
                foreach (var l in outs)
                {
                    if (closed[l.exit]) continue;
                    float ng = gScore[cur] + 2f;
                    if (ng >= gScore[l.exit]) continue;
                    gScore[l.exit] = ng; came[l.exit] = cur; viaTp[l.exit] = true;
                    open.Push(l.exit, ng + hw * H(new Vector2Int(l.exit % width, l.exit / width), g));
                }
        }
        // no full route (e.g. a closed door) -> lead to the closest reachable spot, then straight to the quest
        bool reached = came[gi] >= 0 || si == gi;
        int end = reached ? gi : best;
        if (!reached && !warned) { warned = true; Debug.Log("[PathGuide] No walkable route to " + trackedQuest + " (closed door / blocked tiles?) - showing the closest way."); }

        var chain = new List<int>();
        for (int i = end; i >= 0; i = came[i]) { chain.Add(i); if (i == si) break; }
        chain.Reverse();
        // only show the way to the FIRST teleport pad on the route; after teleporting it re-paths from there
        for (int j = 1; j < chain.Count; j++)
            if (viaTp[chain[j]])
            {
                int entry = chain[j - 1];
                foreach (var l in links) if (l.entry == entry && l.exit == chain[j]) { viaPad = l.pad; break; }
                chain.RemoveRange(j, chain.Count - j);
                reached = true;            // don't draw the last straight hop to the quest
                break;
            }
        var cells = new List<Vector2Int>();
        foreach (var i in chain) cells.Add(new Vector2Int(i % width, i / width));

        // string-pull: skip points we can see past
        path.Add(player.position);
        int k = 0;
        while (k < cells.Count - 1)
        {
            int far = k + 1;
            for (int j = cells.Count - 1; j > k + 1; j--)
                if (ClearLine(cells[k], cells[j])) { far = j; break; }
            path.Add(ToWorld(cells[far]));
            k = far;
        }
        if (viaPad != null) path.Add(new Vector2(viaPad.Value.x, viaPad.Value.y));
        else if (!reached) path.Add(new Vector2(to.x, to.y));
        Smooth();
    }

    // round the corners a little (Chaikin), only where the rounded line is still clear of walls
    void Smooth()
    {
        for (int pass = 0; pass < 2 && path.Count > 2; pass++)
        {
            var o = new List<Vector2> { path[0] };
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector2 a = path[i], b = path[i + 1];
                bool first = i == 0, last = i == path.Count - 2;
                var q = first ? a : Vector2.Lerp(a, b, 0.25f);
                var r = last ? b : Vector2.Lerp(a, b, 0.75f);
                if (!first) o.Add(q);
                if (!last) o.Add(r);
            }
            o.Add(path[path.Count - 1]);
            // keep the smoothing only if every new piece stays on walkable floor
            bool ok = true;
            for (int i = 0; i < o.Count - 1 && ok; i++)
                ok = ClearLine(NearestOpen(ToCell(o[i]), 1), NearestOpen(ToCell(o[i + 1]), 1));
            if (!ok) break;
            path.Clear(); path.AddRange(o);
        }
    }

    public static List<Vector2> FindWalkableWaypoints(Vector3 from, Vector3 to)
    {
        // compute collider free waypoints on the baked grid for cutscene npc walking
        var result = new List<Vector2>();
        var pg = FindFirstObjectByType<PathGuide>();
        if (pg == null || pg.walk == null || pg.walk.Length != pg.width * pg.height)
        {
            result.Add(new Vector2(to.x, to.y));
            return result;
        }

        var s = pg.NearestOpen(pg.ToCell(from));
        var g = pg.NearestOpen(pg.ToCell(to));
        if (!pg.In(s) || !pg.In(g))
        {
            result.Add(new Vector2(to.x, to.y));
            return result;
        }

        if (pg.ClearLine(s, g))
        {
            result.Add(new Vector2(to.x, to.y));
            return result;
        }

        int n = pg.width * pg.height;
        var gScore = new float[n];
        var came = new int[n];
        var closed = new bool[n];
        for (int i = 0; i < n; i++) { gScore[i] = float.MaxValue; came[i] = -1; }
        var open = new Heap();
        int si = s.y * pg.width + s.x;
        int gi = g.y * pg.width + g.x;
        gScore[si] = 0f;
        open.Push(si, H(s, g));

        int guard = 0;
        int best = si;
        float bestH = H(s, g);
        while (open.Count > 0 && guard++ < 15000)
        {
            int cur = open.Pop();
            if (cur == gi) break;
            if (closed[cur]) continue;
            closed[cur] = true;
            var c = new Vector2Int(cur % pg.width, cur / pg.width);
            float hc = H(c, g);
            if (hc < bestH) { bestH = hc; best = cur; }
            for (int d = 0; d < 8; d++)
            {
                var nb = c + Dirs[d];
                if (!pg.Open(nb)) continue;
                if (d >= 4 && (!pg.Open(new Vector2Int(nb.x, c.y)) || !pg.Open(new Vector2Int(c.x, nb.y)))) continue;
                int ni = nb.y * pg.width + nb.x;
                if (closed[ni]) continue;
                float ng = gScore[cur] + (d >= 4 ? 1.4142f : 1f);
                if (ng >= gScore[ni]) continue;
                gScore[ni] = ng;
                came[ni] = cur;
                open.Push(ni, ng + H(nb, g));
            }
        }

        bool reached = came[gi] >= 0 || si == gi;
        int end = reached ? gi : best;
        var chain = new List<Vector2Int>();
        for (int i = end; i >= 0; i = came[i])
        {
            chain.Add(new Vector2Int(i % pg.width, i / pg.width));
            if (i == si) break;
        }
        chain.Reverse();

        int k = 0;
        while (k < chain.Count - 1)
        {
            int far = k + 1;
            for (int j = chain.Count - 1; j > k + 1; j--)
                if (pg.ClearLine(chain[k], chain[j])) { far = j; break; }
            result.Add(pg.ToWorld(chain[far]));
            k = far;
        }

        if (result.Count == 0 || Vector2.Distance(result[result.Count - 1], new Vector2(to.x, to.y)) > 0.35f)
            result.Add(new Vector2(to.x, to.y));
        return result;
    }

    void RefreshLinks()
    {
        links.Clear();
        foreach (var t in FindObjectsByType<ZoneTeleporter>(FindObjectsSortMode.None))
        {
            if (t.arrivalPoint == null || !t.isActiveAndEnabled) continue;
            var e = NearestOpen(ToCell(t.transform.position), 3);
            var x = NearestOpen(ToCell(t.arrivalPoint.position), 3);
            if (!In(e) || !In(x)) continue;
            links.Add(new Link { entry = e.y * width + e.x, exit = x.y * width + x.x, pad = t.transform.position });
        }
    }

    static float H(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return (dx + dy) + (1.4142f - 2f) * Mathf.Min(dx, dy);
    }

    bool ClearLine(Vector2Int a, Vector2Int b)
    {
        int steps = Mathf.CeilToInt(Vector2Int.Distance(a, b) * 3f);
        for (int i = 1; i < steps; i++)
        {
            var p = Vector2.Lerp(a, b, i / (float)steps);
            // check the cells either side so the line keeps a little clearance
            if (!Open(new Vector2Int(Mathf.FloorToInt(p.x + 0.3f), Mathf.FloorToInt(p.y + 0.3f)))) return false;
            if (!Open(new Vector2Int(Mathf.CeilToInt(p.x - 0.3f), Mathf.CeilToInt(p.y - 0.3f)))) return false;
        }
        return true;
    }

    // ---------------- drawing ----------------
    void DrawDots()
    {
        if (path.Count < 2) { HideDots(); return; }
        path[0] = player.position;
        bool minimapOnly = !showFloorDots && showMinimapTrail;
        float stepSpacing = minimapOnly ? Mathf.Max(0.4f, minimapSpacing) : Mathf.Max(0.3f, spacing);
        scroll = (scroll + Time.deltaTime * speed) % stepSpacing;

        int used = 0;
        float carry = stepSpacing - scroll;
        float total = 0;
        for (int i = 0; i < path.Count - 1; i++) total += Vector2.Distance(path[i], path[i + 1]);
        float walked = 0;
        for (int i = 0; i < path.Count - 1 && used < 200; i++)
        {
            Vector2 a = path[i], b = path[i + 1];
            float len = Vector2.Distance(a, b);
            if (len < 0.001f) continue;
            float t = carry;
            while (t <= len && used < 200)
            {
                var pos = Vector2.Lerp(a, b, t / len);
                var d = GetDot(used++, minimapOnly);
                d.transform.position = new Vector3(pos.x, pos.y, 0);
                float along = (walked + t) / Mathf.Max(0.01f, total);
                var c = dotColor;
                c.a *= Mathf.Clamp01((walked + t) / 1.0f) * Mathf.Lerp(1f, 0.72f, along);
                d.color = c;
                t += stepSpacing;
            }
            carry = t - len;
            walked += len;
        }
        for (int i = used; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
    }

    SpriteRenderer GetDot(int i, bool minimapOnly)
    {
        while (dots.Count <= i)
        {
            var sr = NewSprite("Path Dot");
            dots.Add(sr);
        }
        var dot = dots[i];
        dot.gameObject.SetActive(true);
        dot.gameObject.layer = minimapOnly ? minimapLayer : 0;
        dot.sortingOrder = minimapOnly ? 500 : sortingOrder;
        float sz = minimapOnly ? minimapDotSize : dotSize;
        dot.transform.localScale = new Vector3(sz, sz, 1f);
        if (dot.sprite == null) dot.sprite = fallbackDotSprite;
        return dot;
    }

    SpriteRenderer NewSprite(string n)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = dotSprite != null ? dotSprite : fallbackDotSprite;
        sr.color = dotColor;
        sr.sortingOrder = sortingOrder;
        sr.sortingLayerID = sortingLayerID;
        return sr;
    }

    static Sprite BuildCircleSprite()
    {
        int size = 16;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        float r = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - r;
                float dy = y - r;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((r - dist) * 1.4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 16f);
    }

    void HideDots()
    {
        foreach (var d in dots) if (d.gameObject.activeSelf) d.gameObject.SetActive(false);
        if (minimapBeacon != null && minimapBeacon.gameObject.activeSelf) minimapBeacon.gameObject.SetActive(false);
    }
    void HideAll() { HideDots(); if (ring != null && ring.gameObject.activeSelf) ring.gameObject.SetActive(false); }

    // tiny binary min-heap for A*
    class Heap
    {
        readonly List<int> items = new List<int>();
        readonly List<float> keys = new List<float>();
        public int Count => items.Count;
        public void Push(int item, float key)
        {
            items.Add(item); keys.Add(key);
            int i = items.Count - 1;
            while (i > 0) { int p = (i - 1) / 2; if (keys[p] <= keys[i]) break; Swap(i, p); i = p; }
        }
        public int Pop()
        {
            int top = items[0]; int last = items.Count - 1;
            items[0] = items[last]; keys[0] = keys[last];
            items.RemoveAt(last); keys.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int l = i * 2 + 1, r = l + 1, m = i;
                if (l < items.Count && keys[l] < keys[m]) m = l;
                if (r < items.Count && keys[r] < keys[m]) m = r;
                if (m == i) break;
                Swap(i, m); i = m;
            }
            return top;
        }
        void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }

    void OnDrawGizmosSelected()
    {
        if (walk == null || walk.Length != width * height) return;
        Gizmos.color = new Color(0, 1, 0.5f, 0.25f);
        for (int y = 0; y < height; y += 2)
            for (int x = 0; x < width; x += 2)
                if (walk[y * width + x] != 0) Gizmos.DrawCube(ToWorld(new Vector2Int(x, y)), Vector3.one * cell * 0.5f);
    }
}
