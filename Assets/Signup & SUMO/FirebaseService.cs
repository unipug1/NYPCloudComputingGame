using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Saves sign-ups (name + email + password hash) and quest progress to Firebase Cloud Firestore.
// Uses Firestore's REST API (UnityWebRequest), so it works in WebGL builds,
// where the official Firebase Unity SDK does not.
//
// Firestore layout:  players/{sha256(email)} = { name, email, salt, hash, createdAt, done[], updatedAt, lastLogin, loginCount }
// lastLogin / loginCount are for QC: the admin page (admin.html on the GitHub Pages site) lists every account.
// The password itself is never sent: only a salted PBKDF2 hash (AccountManager.HashPassword).
// To wipe every account: Tools > Open House > Reset Login Database.
// Put your Firebase Project ID + Web API key on this component (GameSystems > FirebaseService).
public class FirebaseService : MonoBehaviour
{
    public static FirebaseService Instance;

    [Header("Firebase project (Project settings > General)")]
    public string projectId = "";
    public string webApiKey = "";
    public string collection = "players";
    public int timeoutSeconds = 10;

    public const string Refused = "Server refused the request (check Firestore rules).";

    public bool IsConfigured => !SiteLock.Blocked && !string.IsNullOrWhiteSpace(projectId) && !string.IsNullOrWhiteSpace(webApiKey);   // copies on other sites get no database

    void Awake()
    {
        if (Instance != null && Instance != this) { enabled = false; return; }
        Instance = this;
    }

    string Base => $"https://firestore.googleapis.com/v1/projects/{projectId.Trim()}/databases/(default)/documents/{collection}";
    string BaseFor(string coll) => $"https://firestore.googleapis.com/v1/projects/{projectId.Trim()}/databases/(default)/documents/{coll}";

    public static string DocId(string email)
    {
        using (var sha = SHA256.Create())
        {
            var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()));
            var sb = new StringBuilder();
            foreach (var b in bytes) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }

    // ------------------------------------------------------------ sign up
    // callback(error) - error is null on success
    public void SignUp(string name, string email, string salt, string hash, Action<string> callback) => SignUp(name, email, salt, hash, null, callback);
    public void SignUp(string name, string email, string salt, string hash, string phone, Action<string> callback)
    {
        if (SiteLock.Blocked) { callback?.Invoke("Not available on this site."); return; }
        StartCoroutine(SignUpRoutine(name, email, salt, hash, err =>
        {
            if (err == null && !string.IsNullOrEmpty(phone)) StartCoroutine(SaveContact(email, phone));
            callback(err);
        }));
    }

    // the phone number goes in its own record (contacts/<email hash>) that only QC admins can read:
    // the player record has to be readable for logging in, the phone number doesn't
    IEnumerator SaveContact(string email, string phone)
    {
        string url = $"{BaseFor("contacts")}?documentId={DocId(email)}&key={webApiKey.Trim()}";
        string body = "{\"fields\":{" +
                      "\"phone\":{\"stringValue\":" + Json(phone) + "}," +
                      "\"updatedAt\":{\"timestampValue\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\"}" +
                      "}}";
        using (var req = Request(url, "POST", body))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success && req.responseCode != 409)
                Debug.LogWarning("[Firebase] Couldn't save the phone number (publish the new Firestore rules: contacts): " + NetError(req));
        }
    }

    IEnumerator SignUpRoutine(string name, string email, string salt, string hash, Action<string> callback)
    {
        string url = $"{Base}?documentId={DocId(email)}&key={webApiKey.Trim()}";
        string body = "{\"fields\":{" +
                      "\"name\":{\"stringValue\":" + Json(name.Trim()) + "}," +
                      "\"email\":{\"stringValue\":" + Json(email.Trim().ToLowerInvariant()) + "}," +
                      "\"salt\":{\"stringValue\":" + Json(salt) + "}," +
                      "\"hash\":{\"stringValue\":" + Json(hash) + "}," +
                      "\"createdAt\":{\"timestampValue\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\"}," +
                      "\"done\":{\"arrayValue\":{}}" +
                      "}}";
        using (var req = Request(url, "POST", body))
        {
            yield return req.SendWebRequest();
            if (req.result == UnityWebRequest.Result.Success) { callback(null); yield break; }
            if (req.responseCode != 409) { callback(NetError(req)); yield break; }
        }

        // 409 = an account with this email exists. Old accounts from before passwords (no hash) count as
        // reset: signing up again takes the account over with the new password and fresh progress.
        string docUrl = $"{Base}/{DocId(email)}?key={webApiKey.Trim()}";
        using (var get = Request(docUrl, "GET", null))
        {
            yield return get.SendWebRequest();
            if (get.result != UnityWebRequest.Result.Success) { callback(NetError(get)); yield break; }
            var doc = JsonUtility.FromJson<Doc>(get.downloadHandler.text);
            if (!string.IsNullOrEmpty(doc?.fields?.hash?.stringValue)) { callback("That email already has an account. Log in instead."); yield break; }
        }
        string mask = "&updateMask.fieldPaths=name&updateMask.fieldPaths=email&updateMask.fieldPaths=salt&updateMask.fieldPaths=hash" +
                      "&updateMask.fieldPaths=createdAt&updateMask.fieldPaths=done";
        using (var put = Request(docUrl + mask, "PATCH", body))
        {
            yield return put.SendWebRequest();
            callback(put.result == UnityWebRequest.Result.Success ? null : NetError(put));
        }
    }

    // ------------------------------------------------------------ login
    // checks the password against the saved hash. callback(error, name, completedQuests, salt, hash)
    public void Login(string email, string password, Action<string, string, List<string>, string, string> callback)
    {
        if (SiteLock.Blocked) { callback?.Invoke("Not available on this site.", null, null, null, null); return; }
        StartCoroutine(LoginRoutine(email, password, callback));
    }

    const string WRONG = "Wrong email or password.";

    IEnumerator LoginRoutine(string email, string password, Action<string, string, List<string>, string, string> callback)
    {
        string url = $"{Base}/{DocId(email)}?key={webApiKey.Trim()}";
        using (var req = Request(url, "GET", null))
        {
            yield return req.SendWebRequest();
            if (req.responseCode == 404) { callback(WRONG, null, null, null, null); yield break; }
            if (req.result != UnityWebRequest.Result.Success) { callback(NetError(req), null, null, null, null); yield break; }

            var doc = JsonUtility.FromJson<Doc>(req.downloadHandler.text);
            string salt = doc?.fields?.salt?.stringValue, hash = doc?.fields?.hash?.stringValue;
            if (!AccountManager.CheckHash(password, salt, hash)) { callback(WRONG, null, null, null, null); yield break; }
            var done = new List<string>();
            if (doc?.fields?.done?.arrayValue?.values != null)
                foreach (var v in doc.fields.done.arrayValue.values) done.Add(v.stringValue);
            callback(null, doc?.fields?.name?.stringValue ?? "Player", done, salt, hash);
        }
    }

    // ------------------------------------------------------------ login record (QC)
    // lastLogin = server time, loginCount + 1. Called after every successful login / sign-up. Best effort.
    public void RecordLogin(string email) { if (!SiteLock.Blocked) StartCoroutine(RecordLoginRoutine(email)); }

    IEnumerator RecordLoginRoutine(string email)
    {
        string root = $"https://firestore.googleapis.com/v1/projects/{projectId.Trim()}/databases/(default)/documents";
        string doc = $"projects/{projectId.Trim()}/databases/(default)/documents/{collection}/{DocId(email)}";
        string body = "{\"writes\":[{\"transform\":{\"document\":" + Json(doc) + ",\"fieldTransforms\":[" +
                      "{\"fieldPath\":\"lastLogin\",\"setToServerValue\":\"REQUEST_TIME\"}," +
                      "{\"fieldPath\":\"loginCount\",\"increment\":{\"integerValue\":\"1\"}}]}}]}";
        using (var req = Request(root + ":commit?key=" + webApiKey.Trim(), "POST", body))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
                Debug.LogWarning("[Firebase] Couldn't record the login (publish the new Firestore rules): " + req.responseCode + " " + req.downloadHandler?.text);
        }
    }

    // ------------------------------------------------------------ progress
    // One save at a time, newest list wins: saves sent together could arrive out of order and an older
    // list overwrote a newer one (e.g. two quests finished at once).
    string queuedEmail; List<string> queuedDone; bool saving;

    public void SaveProgress(string email, List<string> done)
    {
        if (SiteLock.Blocked) return;
        queuedEmail = email; queuedDone = new List<string>(done);
        if (!saving) StartCoroutine(SaveQueue());
    }

    IEnumerator SaveQueue()
    {
        saving = true;
        while (queuedDone != null)
        {
            var email = queuedEmail; var done = queuedDone;
            queuedEmail = null; queuedDone = null;
            yield return SaveRoutine(email, done);
        }
        saving = false;
    }

    IEnumerator SaveRoutine(string email, List<string> done)
    {
        string url = $"{Base}/{DocId(email)}?updateMask.fieldPaths=done&updateMask.fieldPaths=updatedAt&key={webApiKey.Trim()}";
        var vals = new StringBuilder();
        for (int i = 0; i < done.Count; i++) vals.Append(i > 0 ? "," : "").Append("{\"stringValue\":").Append(Json(done[i])).Append("}");
        string body = "{\"fields\":{" +
                      "\"done\":{\"arrayValue\":{\"values\":[" + vals + "]}}," +
                      "\"updatedAt\":{\"timestampValue\":\"" + DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") + "\"}" +
                      "}}";
        bool ok = false; long code = 0;
        using (var req = Request(url, "PATCH", body))
        {
            yield return req.SendWebRequest();
            ok = req.result == UnityWebRequest.Result.Success;
            code = req.responseCode;
            if (!ok) Debug.LogWarning("[Firebase] Couldn't save progress (" + code + "): " + req.downloadHandler?.text);
        }
        if (ok || code == 0) yield break;     // saved, or offline (the device copy is kept)

        // The account's record is missing online (the database was reset, or the account was made while
        // Firebase refused it): saving progress can't create a record, so rebuild it from this device's copy
        // of the account (name, email, salt + hash - never the password) and save again.
        var acc = AccountManager.Current;
        if (acc == null || string.IsNullOrEmpty(acc.hash) || !string.Equals(acc.email, email.Trim().ToLowerInvariant())) yield break;
        bool missing;
        using (var get = Request($"{Base}/{DocId(email)}?key={webApiKey.Trim()}", "GET", null))
        {
            yield return get.SendWebRequest();
            missing = get.responseCode == 404;
        }
        if (!missing) yield break;
        string err = "x";
        yield return SignUpRoutine(acc.name, acc.email, acc.salt, acc.hash, e => err = e);
        if (err != null) { Debug.LogWarning("[Firebase] Couldn't recreate the account record: " + err); yield break; }
        Debug.Log("[Firebase] Recreated the missing account record for " + acc.email + " - saving progress again");
        RecordLogin(acc.email);
        using (var again = Request(url, "PATCH", body))
        {
            yield return again.SendWebRequest();
            if (again.result != UnityWebRequest.Result.Success)
                Debug.LogWarning("[Firebase] Still couldn't save progress: " + NetError(again));
        }
    }

    // ------------------------------------------------------------ helpers
    UnityWebRequest Request(string url, string method, string body)
    {
        var req = new UnityWebRequest(url, method);
        if (body != null)
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.SetRequestHeader("Content-Type", "application/json");
        }
        req.downloadHandler = new DownloadHandlerBuffer();
        req.timeout = timeoutSeconds;
        return req;
    }

    static string NetError(UnityWebRequest req)
    {
        if (req.result == UnityWebRequest.Result.ConnectionError) return "Can't reach the server. Check the internet connection.";
        Debug.LogWarning($"[Firebase] {req.responseCode} {req.error}\n{req.downloadHandler?.text}");
        if (req.responseCode == 403) return Refused;
        return "Something went wrong. Please try again.";
    }

    static string Json(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (char c in s ?? "")
        {
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }

    // Firestore document shape (only the fields we read)
    [Serializable] class Doc { public Fields fields; }
    [Serializable] class Fields { public Str name; public Str email; public Str salt; public Str hash; public Arr done; }
    [Serializable] class Str { public string stringValue; }
    [Serializable] class Arr { public ArrInner arrayValue; }
    [Serializable] class ArrInner { public List<Str> values; }
}
