#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Tools > Open House > Reset Login Database
// Deletes EVERY account (players collection) in Firebase Firestore, plus the accounts saved in this editor.
// Players' browsers also forget their old accounts, because the game now uses new save keys (accounts with passwords).
public static class LoginDatabaseTools
{
    const string PREFAB = "Assets/Minigames/Harness Minigame/FrontEnd/GameSystems.prefab";

    [MenuItem("Tools/Open House/Reset Login Database")]
    public static void ResetDatabase()
    {
        var fb = AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB)?.GetComponent<FirebaseService>();
        if (fb == null || !fb.IsConfigured) { Debug.LogError("[LoginDB] FirebaseService isn't set up on GameSystems."); return; }
        string baseUrl = $"https://firestore.googleapis.com/v1/projects/{fb.projectId.Trim()}/databases/(default)/documents/{fb.collection}";
        string key = fb.webApiKey.Trim();

        var names = new List<string>();
        string page = null;
        do
        {
            var list = Send(UnityWebRequest.Get(baseUrl + "?pageSize=300&key=" + key + (page != null ? "&pageToken=" + page : "")));
            if (list.result != UnityWebRequest.Result.Success)
            {
                AccountManager.ClearDeviceAccounts();
                Debug.LogWarning("[LoginDB] Firestore rules don't let the game key list/delete accounts (" + list.responseCode + "). " +
                    "Editor accounts were cleared. To wipe Firebase itself: Firebase console > Firestore Database > '" + fb.collection +
                    "' > ... > Delete collection. (Old accounts without a password are already ignored: signing up again replaces them.)");
                return;
            }
            string json = list.downloadHandler.text;
            foreach (Match m in Regex.Matches(json, "\"name\":\\s*\"(projects/[^\"]+)\"")) names.Add(m.Groups[1].Value);
            var pt = Regex.Match(json, "\"nextPageToken\":\\s*\"([^\"]+)\"");
            page = pt.Success ? pt.Groups[1].Value : null;
            list.Dispose();
        } while (page != null);

        if (!EditorUtility.DisplayDialog("Reset login database",
                "Delete all " + names.Count + " accounts in Firebase (" + fb.projectId + "/" + fb.collection + ")?\nThis can't be undone.",
                "Delete all", "Cancel")) return;

        int ok = 0, fail = 0;
        foreach (var n in names)
        {
            var del = Send(UnityWebRequest.Delete("https://firestore.googleapis.com/v1/" + n + "?key=" + key));
            if (del.result == UnityWebRequest.Result.Success) ok++;
            else { fail++; if (fail == 1) Debug.LogError("[LoginDB] Delete refused: " + del.responseCode + " " + del.error + " (check Firestore rules allow delete)"); }
            del.Dispose();
        }
        AccountManager.ClearDeviceAccounts();
        Debug.Log($"[LoginDB] Found {names.Count} accounts. Deleted {ok}, failed {fail}. Editor accounts cleared.");
    }

    static UnityWebRequest Send(UnityWebRequest req)
    {
        if (req.downloadHandler == null) req.downloadHandler = new DownloadHandlerBuffer();
        req.timeout = 20;
        var op = req.SendWebRequest();
        while (!op.isDone) System.Threading.Thread.Sleep(20);
        return req;
    }
}
#endif
