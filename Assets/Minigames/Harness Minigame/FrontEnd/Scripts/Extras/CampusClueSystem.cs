using System;
using System.Collections.Generic;
using UnityEngine;

public class CampusClueSystem : MonoBehaviour
{
    public const string ClueRayPass = "ray_pass";
    public const string ClueByteLog = "byte_log";
    public const string ClueTrafficChart = "traffic_chart";

    public string clueId = ClueRayPass;
    public SpriteRenderer visualRenderer;
    public float bobAmplitude = 0.08f;
    public float bobSpeed = 2.6f;

    static readonly HashSet<string> collected = new HashSet<string>();
    static bool loadedFromPrefs;

    Vector3 baseLocalPos;
    Color baseColor = Color.white;
    bool collectedLocally;

    SpriteRenderer glowRenderer;
    readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    static Sprite cachedGlowSprite;
    static Sprite cachedSparkleSprite;

    public static int CollectedCount
    {
        get { EnsureLoaded(); return collected.Count; }
    }

    public static bool HasClue(string id)
    {
        EnsureLoaded();
        return !string.IsNullOrEmpty(id) && collected.Contains(id);
    }

    public static List<string> GetCollectedClueIds()
    {
        EnsureLoaded();
        return new List<string>(collected);
    }

    public static string GetPromptClueContext()
    {
        EnsureLoaded();
        if (collected.Count == 0) return "";
        var parts = new List<string>();
        if (collected.Contains(ClueRayPass))
            parts.Add("Ray Server Pass Note (Ray locked himself out and hid his pass under the keyboard)");
        if (collected.Contains(ClueByteLog))
            parts.Add("BYTE Crash Log Printout (FATAL ERR_TRAFFIC_STORM Cloud AI Node overloaded during Open House)");
        if (collected.Contains(ClueTrafficChart))
            parts.Add("Open House Traffic Spike Chart (visitor QR scans spiked 400 percent at 9am before crash)");
        return "Player found campus clues: " + string.Join("; ", parts) + ".";
    }

    public static void ResetForNewVisitor()
    {
        collected.Clear();
        loadedFromPrefs = true;
        PlayerPrefs.DeleteKey(GetSaveKey());
        PlayerPrefs.DeleteKey("nyp_oh_clues_guest");
        PlayerPrefs.Save();
    }

    static string GetSaveKey()
    {
        string who = AccountManager.LoggedIn && AccountManager.Current != null
            ? AccountManager.Current.email
            : "guest";
        return "nyp_oh_clues_" + (string.IsNullOrEmpty(who) ? "guest" : who);
    }

    [Serializable]
    class ClueSaveData { public List<string> ids = new List<string>(); }

    static void EnsureLoaded()
    {
        if (loadedFromPrefs) return;
        loadedFromPrefs = true;
        collected.Clear();
        string raw = PlayerPrefs.GetString(GetSaveKey(), "");
        if (string.IsNullOrEmpty(raw)) return;
        var data = JsonUtility.FromJson<ClueSaveData>(raw);
        if (data != null && data.ids != null)
        {
            for (int i = 0; i < data.ids.Count; i++)
                if (!string.IsNullOrEmpty(data.ids[i])) collected.Add(data.ids[i]);
        }
    }

    static void Save()
    {
        var data = new ClueSaveData { ids = new List<string>(collected) };
        PlayerPrefs.SetString(GetSaveKey(), JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    void Start()
    {
        EnsureLoaded();
        if (visualRenderer == null) visualRenderer = GetComponentInChildren<SpriteRenderer>();
        if (visualRenderer != null)
        {
            if (visualRenderer.sprite == null)
            {
                string resName = clueId == ClueRayPass ? "PixelProps/prop_clue_badge"
                    : clueId == ClueByteLog ? "PixelProps/prop_clue_log"
                    : "PixelProps/prop_clue_sticky";
                visualRenderer.sprite = Resources.Load<Sprite>(resName);
            }
            if (visualRenderer.sortingOrder < 50) visualRenderer.sortingOrder = 50;
            baseLocalPos = visualRenderer.transform.localPosition;
            baseColor = visualRenderer.color;
            BuildBeaconVisuals();
        }
        RefreshVisibility();
    }

    void OnEnable()
    {
        EnsureLoaded();
        RefreshVisibility();
    }

    void Update()
    {
        if (collectedLocally || visualRenderer == null) return;
        float bob = Mathf.Sin(Time.time * bobSpeed + transform.position.x) * bobAmplitude;
        visualRenderer.transform.localPosition = baseLocalPos + new Vector3(0f, bob, 0f);
        float glow = 0.88f + 0.12f * Mathf.Sin(Time.time * 4.5f + transform.position.y);
        visualRenderer.color = new Color(baseColor.r * glow, baseColor.g * glow, baseColor.b * glow, baseColor.a);

        if (glowRenderer != null)
        {
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 4f + transform.position.x);
            glowRenderer.transform.localScale = Vector3.one * Mathf.Lerp(1.65f, 2.25f, pulse);
            glowRenderer.color = new Color(1f, 0.88f, 0.35f, Mathf.Lerp(0.32f, 0.68f, pulse));
        }

        for (int i = 0; i < sparkles.Count; i++)
        {
            var sp = sparkles[i];
            if (sp == null) continue;
            float phase = Time.time * 2.4f + i * 2.09f + transform.position.x;
            float angle = phase * 0.9f;
            float radius = 0.48f + 0.12f * Mathf.Sin(phase * 1.3f);
            float lift = Mathf.Repeat(phase * 0.35f, 1f);
            sp.transform.localPosition = baseLocalPos + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.65f + lift * 0.35f, 0f);
            float twinkle = Mathf.Sin(lift * Mathf.PI);
            sp.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.72f, twinkle);
            sp.color = new Color(1f, 0.96f, 0.65f, twinkle);
        }
    }

    void LateUpdate()
    {
        int layer = gameObject.layer;
        if (visualRenderer != null && visualRenderer.gameObject.layer != layer) visualRenderer.gameObject.layer = layer;
        if (glowRenderer != null && glowRenderer.gameObject.layer != layer) glowRenderer.gameObject.layer = layer;
        for (int i = 0; i < sparkles.Count; i++)
        {
            if (sparkles[i] != null && sparkles[i].gameObject.layer != layer)
                sparkles[i].gameObject.layer = layer;
        }
    }

    void BuildBeaconVisuals()
    {
        if (visualRenderer == null) return;
        EnsureBeaconSprites();

        var glowGo = new GameObject("ClueGlowHalo");
        glowGo.transform.SetParent(transform, false);
        glowGo.transform.localPosition = baseLocalPos;
        glowGo.layer = gameObject.layer;
        glowRenderer = glowGo.AddComponent<SpriteRenderer>();
        glowRenderer.sprite = cachedGlowSprite;
        glowRenderer.sortingLayerID = visualRenderer.sortingLayerID;
        glowRenderer.sortingOrder = visualRenderer.sortingOrder - 1;
        glowRenderer.sharedMaterial = visualRenderer.sharedMaterial;

        sparkles.Clear();
        for (int i = 0; i < 3; i++)
        {
            var sGo = new GameObject("ClueSparkle_" + i);
            sGo.transform.SetParent(transform, false);
            sGo.layer = gameObject.layer;
            var sr = sGo.AddComponent<SpriteRenderer>();
            sr.sprite = cachedSparkleSprite;
            sr.sortingLayerID = visualRenderer.sortingLayerID;
            sr.sortingOrder = visualRenderer.sortingOrder + 2;
            sr.sharedMaterial = visualRenderer.sharedMaterial;
            sparkles.Add(sr);
        }
    }

    static void EnsureBeaconSprites()
    {
        if (cachedGlowSprite == null)
        {
            int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            float r = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) / r;
                    float a = Mathf.Clamp01(1f - d);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            tex.Apply(false, true);
            cachedGlowSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
        }

        if (cachedSparkleSprite == null)
        {
            int sz = 11;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            int mid = sz / 2;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    int dx = Mathf.Abs(x - mid);
                    int dy = Mathf.Abs(y - mid);
                    bool star = (dx == 0 || dy == 0 || (dx <= 1 && dy <= 1));
                    float falloff = 1f - Mathf.Clamp01((dx + dy) / 6f);
                    tex.SetPixel(x, y, star ? new Color(1f, 1f, 1f, falloff) : Color.clear);
                }
            }
            tex.Apply(false, true);
            cachedSparkleSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
        }
    }

    void RefreshVisibility()
    {
        collectedLocally = HasClue(clueId);
        if (collectedLocally)
            gameObject.SetActive(false);
    }

    public void Collect()
    {
        EnsureLoaded();
        if (HasClue(clueId)) return;

        collected.Add(clueId);
        collectedLocally = true;
        Save();
        gameObject.SetActive(false);

        if (DialogueManager.Instance != null && !DialogueManager.Instance.IsDialogueRunning)
        {
            DialogueManager.Instance.StartDialogue(CampusStoryDirector.GetCluePickupLines(clueId));
        }
    }
}
