using System;
using System.Collections;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

// The Harness game's finish line: the visitor pastes the link of the website SUMO published for them
// (https://<github-name>.github.io/<repo>/) and the game checks that the page really is live.
//
// GitHub Pages answers with "Access-Control-Allow-Origin: *", so the web build can load the page itself:
// no backend needed. A brand-new site can take a minute or two to appear, so "not found" asks them to wait.
public static class SiteLink
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern void SiteLink_Paste(string gameObject, string method, string current);
#endif

    public const string PrefKey = "harness.siteUrl";

    // https://name.github.io/  or  https://name.github.io/repo/...  (user names: letters, digits, single dashes)
    static readonly Regex Pages = new Regex(@"^https://[a-z0-9](?:[a-z0-9-]{0,38})\.github\.io(?:/[^\s?#]*)?$", RegexOptions.IgnoreCase);

    // The site this visitor published (empty if none yet). The game resets PlayerPrefs per visitor elsewhere.
    public static string Saved => PlayerPrefs.GetString(PrefKey, "");
    public static void Save(string url) { PlayerPrefs.SetString(PrefKey, url ?? ""); PlayerPrefs.Save(); }

    // Tidies what was typed or pasted: spaces, missing https://, http://, a trailing slash for the repo.
    public static string Normalise(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "";
        string s = raw.Trim().Trim('"', '\'', '<', '>');
        int space = s.IndexOfAny(new[] { ' ', '\n', '\r', '\t' });
        if (space > 0) s = s.Substring(0, space);
        if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s.Substring(7);
        if (!s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s;
        int cut = s.IndexOfAny(new[] { '?', '#' });
        if (cut > 0) s = s.Substring(0, cut);
        // "https://name.github.io/repo" -> ".../repo/" (GitHub would redirect; a redirect is one more thing to fail)
        var path = s.Substring(s.IndexOf('/', 8) < 0 ? s.Length : s.IndexOf('/', 8));
        if (path.Length > 1 && !path.EndsWith("/") && !path.Substring(path.LastIndexOf('/')).Contains(".")) s += "/";
        if (s.IndexOf('/', 8) < 0) s += "/";
        return s;
    }

    public static bool LooksLikePages(string url) => !string.IsNullOrEmpty(url) && Pages.IsMatch(url);

    // Loads the page; done(ok, message). Message is shown to the visitor as-is.
    public static IEnumerator Check(string raw, Action<bool, string, string> done)
    {
        string url = Normalise(raw);
        if (url.Length == 0) { done(false, "Paste the link SUMO gave you after publishing.", url); yield break; }
        if (!LooksLikePages(url))
        {
            done(false, "That doesn't look like a GitHub Pages link. It should look like <b>https://yourname.github.io/your-site/</b>", url);
            yield break;
        }
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = 15;
            yield return req.SendWebRequest();
            long code = req.responseCode;
            string body = req.downloadHandler != null ? req.downloadHandler.text ?? "" : "";
            bool html = body.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 || body.IndexOf("<!doctype", StringComparison.OrdinalIgnoreCase) >= 0
                        || body.IndexOf("<body", StringComparison.OrdinalIgnoreCase) >= 0;
            if (req.result == UnityWebRequest.Result.Success && code == 200 && html && body.Length > 40)
            {
                done(true, "Your website is live!", url);
            }
            else if (code == 404 || req.result == UnityWebRequest.Result.ConnectionError)
            {
                // a 404 from Pages has no CORS header, so in the browser it shows up as a connection error
                done(false, "GitHub is still putting your site online (this can take 1-2 minutes). Check the link, wait a moment, then press <b>CHECK</b> again.", url);
            }
            else
            {
                done(false, "That page didn't load properly (" + (code > 0 ? "error " + code : req.error) + "). Check the link and try again.", url);
            }
        }
    }

    // "Paste" button: Unity's text box can't read the browser clipboard, so ask the page for it
    // (clipboard permission, or the browser's own paste box). The text comes back via SendMessage(gameObject, method).
    public static void RequestPaste(GameObject receiver, string method, string current)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        SiteLink_Paste(receiver.name, method, current ?? "");
#else
        receiver.SendMessage(method, GUIUtility.systemCopyBuffer ?? "", SendMessageOptions.DontRequireReceiver);
#endif
    }
}
