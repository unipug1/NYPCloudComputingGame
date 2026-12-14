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
            baseLocalPos = visualRenderer.transform.localPosition;
            baseColor = visualRenderer.color;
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
