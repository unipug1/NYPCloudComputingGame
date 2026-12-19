using UnityEngine;

// A background visitor that wanders around near where it was placed, to make the map feel alive.
// Only walks where the path guide's baked grid says the floor is open, in straight lines it has checked.
// Added by Tools > Gameplay > Build Map Gameplay ("Roaming Visitor" objects). Press E next to one for a fun fact:
// they stop walking (and face you) while you're close or chatting. No collisions.
public class NpcRoamer : MonoBehaviour
{
    public SpriteRenderer body;
    public float radius = 4f;
    public float speed = 1.35f;
    public Vector2 waitSeconds = new Vector2(0.8f, 2.6f);

    Vector3 home, target;
    Vector3 progressOrigin;
    float stuckTimer;
    float waitUntil;
    bool moving;
    public bool IsMoving => moving;
    PathGuide grid;
    Transform player;
    public float stopDistance = 2.2f;
    readonly System.Collections.Generic.List<Vector3> avoid = new System.Collections.Generic.List<Vector3>();
    const float AvoidRadius = 1.8f;
    const float ProbeRadius = 0.20f;
    const float LookAheadDist = 0.35f;
    const float StuckCheckDuration = 0.45f;
    const float MinProgressDist = 0.05f;

    void Start()
    {
        home = transform.position;
        grid = FindFirstObjectByType<PathGuide>();
        var p = GameObject.FindWithTag("Player"); if (p != null) player = p.transform;
        foreach (var t in FindObjectsByType<ZoneTeleporter>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        foreach (var t in FindObjectsByType<WinnerPortal>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        foreach (var t in FindObjectsByType<MinigameLauncher>(FindObjectsSortMode.None)) avoid.Add(t.transform.position);
        waitUntil = Time.time + Random.Range(0f, waitSeconds.y);
    }

    void Update()
    {
        if (OHPopup.IsOpen || PauseMenu.IsPaused) return;
        // stop for the player: close by (so you can press E) or while a chat is running nearby
        if (player != null)
        {
            float d = Vector2.Distance(player.position, transform.position);
            var dm = DialogueManager.Instance;
            if (d < stopDistance || (d < stopDistance + 2f && dm != null && dm.IsDialogueRunning))
            {
                if (body != null && Mathf.Abs(player.position.x - transform.position.x) > 0.1f) body.flipX = player.position.x < transform.position.x;
                waitUntil = Mathf.Max(waitUntil, Time.time + 1.5f);   // a short pause after you leave too
                if (moving) { moving = false; }
                return;
            }
        }
        if (!moving)
        {
            if (Time.time < waitUntil) return;
            moving = PickTarget();
            if (!moving) waitUntil = Time.time + 1f;
            return;
        }
        var nextPos = Vector3.MoveTowards(transform.position, target, speed * Time.deltaTime);
        // probe ahead with a circle cast before moving so snagged npcs stop and repick
        if (!HasLookAheadClearance(transform.position, target) || !ClearOfColliders(nextPos))
        {
            moving = false;
            stuckTimer = 0f;
            waitUntil = Time.time + Random.Range(0.4f, 1.0f);
            return;
        }
        if (body != null && Mathf.Abs(target.x - transform.position.x) > 0.01f) body.flipX = target.x < transform.position.x;
        transform.position = nextPos;
        // detect if the npc failed to make real progress and pick a fresh direction
        stuckTimer += Time.deltaTime;
        if (Vector2.Distance(transform.position, progressOrigin) >= MinProgressDist)
        {
            progressOrigin = transform.position;
            stuckTimer = 0f;
        }
        else if (stuckTimer >= StuckCheckDuration)
        {
            moving = false;
            stuckTimer = 0f;
            waitUntil = Time.time + Random.Range(0.4f, 0.9f);
            return;
        }
        if ((nextPos - target).sqrMagnitude < 0.0004f)
        {
            moving = false;
            stuckTimer = 0f;
            waitUntil = Time.time + Random.Range(waitSeconds.x, waitSeconds.y);
        }
    }

    bool PickTarget()
    {
        // try full roam radius around home first then shorter local steps if furniture is tight
        for (int i = 0; i < 18; i++)
        {
            float r = i < 12 ? radius : Mathf.Max(1.6f, radius * 0.55f);
            Vector3 origin = i < 12 ? home : transform.position;
            var t = origin + (Vector3)(Random.insideUnitCircle * r);
            t.z = transform.position.z;
            if (Vector2.Distance(t, transform.position) < 0.8f) continue;
            if (Vector2.Distance(t, home) > radius * 1.15f) continue;
            if (!ClearLine(transform.position, t)) continue;
            if (!HasLookAheadClearance(transform.position, t)) continue;
            if (NearAvoid(t) || CrossesAvoid(transform.position, t)) continue;
            target = t;
            progressOrigin = transform.position;
            stuckTimer = 0f;
            return true;
        }
        return false;
    }

    bool NearAvoid(Vector3 p)
    {
        foreach (var a in avoid) if (Vector2.Distance(a, p) < AvoidRadius) return true;
        return false;
    }

    bool CrossesAvoid(Vector3 a, Vector3 b)
    {
        for (int i = 1; i <= 8; i++) if (NearAvoid(Vector3.Lerp(a, b, i / 8f))) return true;
        return false;
    }

    bool ClearLine(Vector3 a, Vector3 b)
    {
        float d = Vector2.Distance(a, b);
        int n = Mathf.CeilToInt(d / 0.25f);
        for (int i = 1; i <= n; i++)
            if (!Open(Vector3.Lerp(a, b, i / (float)n))) return false;
        return true;
    }

    bool HasLookAheadClearance(Vector3 from, Vector3 to)
    {
        Vector2 delta = new Vector2(to.x - from.x, to.y - from.y);
        float dist = delta.magnitude;
        if (dist < 0.001f) return true;
        float castDist = Mathf.Min(LookAheadDist, dist);
        var hits = Physics2D.CircleCastAll(from, ProbeRadius, delta / dist, castDist);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i].collider;
            if (c == null || c.isTrigger) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (c.GetComponentInParent<NpcRoamer>() != null) continue;
            if (player != null && (c.transform == player || c.transform.IsChildOf(player))) continue;
            return false;
        }
        return true;
    }

    bool ClearOfColliders(Vector3 pos)
    {
        var hits = Physics2D.OverlapCircleAll(pos, 0.18f);
        for (int i = 0; i < hits.Length; i++)
        {
            var c = hits[i];
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<NpcRoamer>() != null) continue;
            if (c.transform == transform || c.transform.IsChildOf(transform)) continue;
            if (player != null && (c.transform == player || c.transform.IsChildOf(player))) continue;
            return false;
        }
        return true;
    }

    bool Open(Vector3 w)
    {
        if (grid == null || grid.walk == null || grid.walk.Length != grid.width * grid.height) return false;
        if (!ClearOfColliders(w)) return false;
        // feet are at the object's position; check the cell under the feet and a little either side
        for (int dx = -1; dx <= 1; dx += 2)
        {
            int x = Mathf.RoundToInt((w.x + dx * 0.3f - grid.origin.x) / grid.cell);
            int y = Mathf.RoundToInt((w.y - grid.origin.y) / grid.cell);
            if (x < 0 || y < 0 || x >= grid.width || y >= grid.height || grid.walk[y * grid.width + x] == 0) return false;
        }
        return true;
    }
}
