using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class LLM_Minigame_ChatMessage
{
    public string role;
    public string content;
}

[Serializable]
public class LLM_Minigame_BackendConfig
{
    public string backendUrl;
    public string gameKey;
}

[Serializable]
public class LLM_Minigame_TurnRequest
{
    public string requestId;
    public string sessionId;
    public string playerText;
    public float currentTrust;
    public string lockedReason;
    public List<LLM_Minigame_ChatMessage> history;
}

[Serializable]
public class LLM_Minigame_HistoryReply
{
    public string guardDialogue;
    public string reasonTag;
    public float trustChange;
    public bool isDeadEnd;
}

[Serializable]
public class LLM_Minigame_StreamEvent
{
    public string type;
    public string text;
    public string code;
    public string provider;
    public LLM_Minigame_ResponseData response;
}

// Decode network chunks without corrupting UTF-8 characters split across packets.
public class LLM_Minigame_StreamDownloadHandler : DownloadHandlerScript
{
    private readonly Decoder decoder = Encoding.UTF8.GetDecoder();
    private readonly StringBuilder pending = new StringBuilder();
    private readonly Action<LLM_Minigame_StreamEvent> onEvent;
    private int receivedBytes;
    public bool Failed { get; private set; }

    public LLM_Minigame_StreamDownloadHandler(Action<LLM_Minigame_StreamEvent> callback)
        : base(new byte[4096]) { onEvent = callback; }

    protected override bool ReceiveData(byte[] data, int dataLength)
    {
        if (data == null || dataLength <= 0) return true;
        receivedBytes += dataLength;
        if (receivedBytes > 131072) { Failed = true; return false; }
        char[] chars = new char[Encoding.UTF8.GetMaxCharCount(dataLength)];
        int count = decoder.GetChars(data, 0, dataLength, chars, 0, false);
        for (int i = 0; i < count; i++)
        {
            if (chars[i] == '\n')
            {
                string line = pending.ToString().Trim(); pending.Clear();
                if (line.Length == 0) continue;
                try
                {
                    LLM_Minigame_StreamEvent streamEvent = JsonUtility.FromJson<LLM_Minigame_StreamEvent>(line);
                    if (streamEvent != null) onEvent?.Invoke(streamEvent);
                }
                catch (Exception) { Failed = true; return false; }
            }
            else pending.Append(chars[i]);
        }
        return true;
    }

    protected override void CompleteContent()
    {
        if (pending.Length != 0) Failed = true;
    }
}

public class LLM_Minigame_ServiceBridge : MonoBehaviour
{
    [Header("AI backend (Vertex primary, OpenRouter backup)")]
    [SerializeField] private string backendUrl = "";
    [SerializeField] private string browserBackendUrl = "https://nyp-game-ai-jx6fyzmahq-as.a.run.app";
    [SerializeField] private int timeoutSeconds = 40;

    private readonly List<LLM_Minigame_ChatMessage> chatHistory = new List<LLM_Minigame_ChatMessage>();
    private string sessionId = Guid.NewGuid().ToString();
    private string gameKey = "";
    private UnityWebRequest activeRequest;
    private int generation;

    private void Awake()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        // A public browser has no kiosk or provider credentials.
        backendUrl = browserBackendUrl;
#else
        // Kiosk credentials live outside Assets, never in scenes or source control.
        string path = Path.Combine(Application.persistentDataPath, "nyp-ai-config.json");
#if UNITY_EDITOR
        string editorPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../UserSettings/nyp-ai-config.json"));
        if (File.Exists(editorPath)) path = editorPath;
#endif
        if (File.Exists(path))
        {
            try
            {
                LLM_Minigame_BackendConfig config = JsonUtility.FromJson<LLM_Minigame_BackendConfig>(File.ReadAllText(path));
                if (config != null) { backendUrl = config.backendUrl; gameKey = config.gameKey; }
            }
            catch (Exception) { Debug.LogWarning("AI configuration could not be read; using offline dialogue."); }
        }
        string environmentUrl = Environment.GetEnvironmentVariable("NYP_AI_URL");
        string environmentKey = Environment.GetEnvironmentVariable("NYP_AI_GAME_KEY");
        if (!string.IsNullOrEmpty(environmentUrl)) backendUrl = environmentUrl;
        if (!string.IsNullOrEmpty(environmentKey)) gameKey = environmentKey;
#endif
    }

    public LLM_Minigame_ResponseData GetInstantOpeningLine()
    {
        chatHistory.Clear();
        return new LLM_Minigame_ResponseData
        {
            guardDialogue = "BYTE crashed in the <color=#E60012>Traffic Storm</color> and needs a reboot inside my <color=#00A3FF>Server Room</color> - give me one good reason to let you in.",
            emotionKey = "Neutral", trustChange = 0f, reasonTag = "", isDeadEnd = false, deadEndReason = "",
            presetOptions = DefaultPresets()
        };
    }

    public void SendPlayerMessage(string playerText, float currentTrust, string lockedReason,
        Action<LLM_Minigame_ResponseData> onComplete, Action<string> onProgress = null, Action onStreamReset = null)
    {
        if (activeRequest != null) return;
        StartCoroutine(SendBackendRequest(playerText, currentTrust, lockedReason, onComplete, onProgress, onStreamReset));
    }

    public void SendPlayerMessage(string playerText, float currentTrust, Action<LLM_Minigame_ResponseData> onComplete)
    { SendPlayerMessage(playerText, currentTrust, "", onComplete); }

    public void SendPlayerMessage(string playerText, Action<LLM_Minigame_ResponseData> onComplete)
    { SendPlayerMessage(playerText, 10f, "", onComplete); }

    private IEnumerator SendBackendRequest(string playerText, float currentTrust, string lockedReason,
        Action<LLM_Minigame_ResponseData> onComplete, Action<string> onProgress, Action onStreamReset)
    {
        Uri endpoint;
        bool needsGameKey = true;
#if UNITY_WEBGL && !UNITY_EDITOR
        needsGameKey = false;
#endif
        if ((needsGameKey && string.IsNullOrEmpty(gameKey)) || !Uri.TryCreate(backendUrl, UriKind.Absolute, out endpoint) ||
            (endpoint.Scheme != "https" && !(endpoint.IsLoopback && endpoint.Scheme == "http")))
        {
            Debug.LogWarning("AI backend is not configured; using offline dialogue.");
            onComplete?.Invoke(GetOfflineResponse()); yield break;
        }
        int requestGeneration = generation;
        LLM_Minigame_ResponseData completedResponse = null;
        string errorCode = "";
        string effectiveReason = lockedReason ?? "";
        if (string.IsNullOrEmpty(effectiveReason) && CampusClueSystem.CollectedCount > 0)
        {
            effectiveReason = BuildCompactClueReason();
        }

        LLM_Minigame_TurnRequest payload = new LLM_Minigame_TurnRequest
        {
            requestId = Guid.NewGuid().ToString(), sessionId = sessionId,
            playerText = playerText, currentTrust = Mathf.Clamp(currentTrust, 0f, 100f),
            lockedReason = effectiveReason, history = chatHistory
        };
        string url = backendUrl.TrimEnd('/') + "/v1/turn";
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            activeRequest = request;
            request.timeout = Mathf.Clamp(timeoutSeconds, 10, 60);
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(payload)));
            LLM_Minigame_StreamDownloadHandler handler = new LLM_Minigame_StreamDownloadHandler(streamEvent =>
            {
                if (requestGeneration != generation) return;
                if (streamEvent.type == "dialogue") onProgress?.Invoke(streamEvent.text);
                else if (streamEvent.type == "reset") onStreamReset?.Invoke();
                else if (streamEvent.type == "result") completedResponse = streamEvent.response;
                else if (streamEvent.type == "error") { errorCode = streamEvent.code; completedResponse = null; }
            });
            request.downloadHandler = handler;
            request.SetRequestHeader("Content-Type", "application/json");
            if (needsGameKey) request.SetRequestHeader("X-Game-Key", gameKey);
            yield return request.SendWebRequest();
            activeRequest = null;
            if (requestGeneration != generation) yield break;
            if (request.result != UnityWebRequest.Result.Success || handler.Failed || !IsValid(completedResponse))
            {
                Debug.LogWarning("AI unavailable (" + request.responseCode + ", " + errorCode + "); using offline dialogue.");
                completedResponse = GetOfflineResponse();
            }
        }
        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "user", content = playerText });
        // Choices need not be resent on later turns. Keep the narrative context compact.
        LLM_Minigame_HistoryReply historyReply = new LLM_Minigame_HistoryReply
        {
            guardDialogue = completedResponse.guardDialogue, reasonTag = completedResponse.reasonTag,
            trustChange = completedResponse.trustChange, isDeadEnd = completedResponse.isDeadEnd
        };
        chatHistory.Add(new LLM_Minigame_ChatMessage { role = "assistant", content = JsonUtility.ToJson(historyReply) });
        while (chatHistory.Count > 8) chatHistory.RemoveRange(0, 2);
        onComplete?.Invoke(completedResponse);
    }

    private static bool IsValid(LLM_Minigame_ResponseData response)
    {
        return response != null && !string.IsNullOrWhiteSpace(response.guardDialogue) &&
            response.guardDialogue.Length <= 600 && response.presetOptions != null && response.presetOptions.Length == 3 &&
            !float.IsNaN(response.trustChange) && !float.IsInfinity(response.trustChange);
    }

    public void ResetSteps()
    {
        generation++;
        if (activeRequest != null) { activeRequest.Abort(); activeRequest.Dispose(); activeRequest = null; }
        StopAllCoroutines();
        chatHistory.Clear();
        sessionId = Guid.NewGuid().ToString();
    }

    private void OnDisable() { ResetSteps(); }

    public static string BuildCompactClueReason()
    {
        var tags = new List<string>();
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueRayPass)) tags.Add("RAY_PASS");
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueByteLog)) tags.Add("ERR_TRAFFIC_STORM");
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueTrafficChart)) tags.Add("SPIKE_CHART");
        if (tags.Count == 0) return "";
        string joined = "CLUES:" + string.Join(",", tags);
        return joined.Length > 80 ? joined.Substring(0, 80) : joined;
    }

    public static List<LLM_Minigame_PresetOption> GetCollectedCluePresets()
    {
        var list = new List<LLM_Minigame_PresetOption>();
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueByteLog))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Crash Log",
                fullDialogue = "Look at BYTE's crash printout: ERR_TRAFFIC_STORM overload happened right before he shut down. Please let me reboot him!"
            });
        }
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueRayPass))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Wei Li Note",
                fullDialogue = "I found Wei Li's Server Pass Note showing he accidentally locked himself out while rushing. He sent me to reboot WEI LI inside."
            });
        }
        if (CampusClueSystem.HasClue(CampusClueSystem.ClueTrafficChart))
        {
            list.Add(new LLM_Minigame_PresetOption
            {
                summaryText = "Clue: Spike Chart",
                fullDialogue = "The Open House Traffic Spike Chart shows a huge visitor surge that tripped the server room load."
            });
        }
        return list;
    }

    private static LLM_Minigame_PresetOption[] DefaultPresets()
    {
        var presets = new List<LLM_Minigame_PresetOption>();
        var cluePresets = GetCollectedCluePresets();
        for (int i = 0; i < cluePresets.Count && presets.Count < 3; i++)
        {
            presets.Add(cluePresets[i]);
        }

        LLM_Minigame_PresetOption[] fallback =
        {
            new LLM_Minigame_PresetOption { summaryText = "Help WEI LI", fullDialogue = "Wei Li the Server Admin sent me, WEI LI crashed in the Traffic Storm and needs a reboot." },
            new LLM_Minigame_PresetOption { summaryText = "Tour Guide", fullDialogue = "Yes, our tour guide said we could ask you for a quick look inside!" },
            new LLM_Minigame_PresetOption { summaryText = "Looks Cool", fullDialogue = "Neither, Sir, the glowing servers just look really cool and I wanted to see them." }
        };

        for (int i = 0; i < fallback.Length && presets.Count < 3; i++)
        {
            presets.Add(fallback[i]);
        }

        return presets.ToArray();
    }

    private static LLM_Minigame_ResponseData GetOfflineResponse()
    {
        return new LLM_Minigame_ResponseData
        {
            guardDialogue = "The connection is taking a break. Stay with your tour guide and try me again in a moment.",
            emotionKey = "Neutral", trustChange = 0f, reasonTag = "", isDeadEnd = false,
            deadEndReason = "", presetOptions = DefaultPresets()
        };
    }
}
