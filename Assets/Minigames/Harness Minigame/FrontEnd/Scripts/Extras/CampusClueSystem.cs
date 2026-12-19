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

    readonly List<SpriteRenderer> sparkles = new List<SpriteRenderer>();
    Texture2D instanceSparkleTex;
    Sprite instanceSparkleSprite;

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
            parts.Add("Wei Li Server Pass Note (Wei Li locked himself out and hid his pass under the keyboard)");
        if (collected.Contains(ClueByteLog))
            parts.Add("WEI LI Crash Log Printout (FATAL ERR_TRAFFIC_STORM Cloud AI Node overloaded during Open House)");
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
            if (visualRenderer.sortingOrder < 25) visualRenderer.sortingOrder = 25;
            // keep clue props small and grounded relative to the player
            visualRenderer.transform.localScale = new Vector3(0.62f, 0.62f, 1f);
            var col = GetComponent<CircleCollider2D>();
            if (col != null) col.radius = 0.9f;
            baseLocalPos = visualRenderer.transform.localPosition;
            baseColor = visualRenderer.color;
            BuildBeaconVisuals();
        }
        RefreshVisibility();
    }

    void OnDestroy()
    {
        if (instanceSparkleSprite != null) Destroy(instanceSparkleSprite);
        if (instanceSparkleTex != null) Destroy(instanceSparkleTex);
    }

    void OnEnable()
    {
        EnsureLoaded();
        RefreshVisibility();
    }

    void Update()
    {
        if (collectedLocally || visualRenderer == null) return;
        float bob = Mathf.Sin(Time.time * bobSpeed + transform.position.x) * 0.04f;
        visualRenderer.transform.localPosition = baseLocalPos + new Vector3(0f, bob, 0f);
        visualRenderer.color = baseColor;

        // animate two tiny subtle pixel sparkles around the clue prop
        for (int i = 0; i < sparkles.Count; i++)
        {
            var sp = sparkles[i];
            if (sp == null) continue;
            float phase = Time.time * 2.1f + i * 3.14f + transform.position.x;
            float angle = phase * 0.85f;
            float radius = 0.24f + 0.06f * Mathf.Sin(phase * 1.2f);
            float lift = Mathf.Repeat(phase * 0.42f, 1f);
            sp.transform.localPosition = baseLocalPos + new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius * 0.6f + lift * 0.16f, 0f);
            float twinkle = Mathf.Sin(lift * Mathf.PI);
            sp.transform.localScale = Vector3.one * Mathf.Lerp(0.18f, 0.34f, twinkle);
            sp.color = new Color(1f, 0.96f, 0.72f, twinkle * 0.85f);
        }
    }

    void LateUpdate()
    {
        int layer = gameObject.layer;
        if (visualRenderer != null && visualRenderer.gameObject.layer != layer) visualRenderer.gameObject.layer = layer;
        for (int i = 0; i < sparkles.Count; i++)
        {
            if (sparkles[i] != null && sparkles[i].gameObject.layer != layer)
                sparkles[i].gameObject.layer = layer;
        }
    }

    void BuildBeaconVisuals()
    {
        if (visualRenderer == null) return;
        EnsureSparkleSprite();

        sparkles.Clear();
        for (int i = 0; i < 2; i++)
        {
            var sGo = new GameObject("ClueSparkle_" + i);
            sGo.transform.SetParent(transform, false);
            sGo.layer = gameObject.layer;
            var sr = sGo.AddComponent<SpriteRenderer>();
            sr.sprite = instanceSparkleSprite;
            sr.sortingLayerID = visualRenderer.sortingLayerID;
            sr.sortingOrder = visualRenderer.sortingOrder + 1;
            sparkles.Add(sr);
        }
    }

    void EnsureSparkleSprite()
    {
        if (instanceSparkleSprite != null) return;
        int sz = 7;
        instanceSparkleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        instanceSparkleTex.filterMode = FilterMode.Point;
        int mid = sz / 2;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                int dx = Mathf.Abs(x - mid);
                int dy = Mathf.Abs(y - mid);
                bool star = (dx == 0 && dy <= 2) || (dy == 0 && dx <= 2);
                float alpha = star ? (1f - (dx + dy) * 0.25f) : 0f;
                instanceSparkleTex.SetPixel(x, y, star ? new Color(1f, 1f, 1f, alpha) : Color.clear);
            }
        }
        instanceSparkleTex.Apply(false, false);
        instanceSparkleSprite = Sprite.Create(instanceSparkleTex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 16f);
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
