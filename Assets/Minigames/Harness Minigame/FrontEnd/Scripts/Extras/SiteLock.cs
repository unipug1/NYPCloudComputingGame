using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Anti-copy lock for the web build.
// If someone downloads the WebGL files and hosts them on their own site, the game refuses to start there:
// it shows a "not an official copy" screen, freezes the game and switches off all Firebase traffic
// (FirebaseService checks SiteLock.Blocked), so a copied build can't read or write player accounts either.
//
// Allowed sites (stored XOR'd below so they don't sit in the build files as plain text):
//   dennixdreal.github.io, nypcloudcomputinggame.github.io, unipug1.github.io, localhost, 127.0.0.1
// To add a site: Tools > Open House > Site Lock - encode a host, then paste the bytes into Hosts.
// Only web builds are checked. The editor, Android and iOS builds are never blocked.
public static class SiteLock
{
    const byte K = 0x5A;
    static readonly byte[][] Hosts =
    {
        new byte[] { 62, 63, 52, 52, 51, 34, 62, 40, 63, 59, 54, 116, 61, 51, 46, 50, 47, 56, 116, 51, 53 },
        new byte[] { 52, 35, 42, 57, 54, 53, 47, 62, 57, 53, 55, 42, 47, 46, 51, 52, 61, 61, 59, 55, 63, 116, 61, 51, 46, 50, 47, 56, 116, 51, 53 },
        new byte[] { 47, 52, 51, 42, 47, 61, 107, 116, 61, 51, 46, 50, 47, 56, 116, 51, 53 },
        new byte[] { 54, 53, 57, 59, 54, 50, 53, 41, 46 },
        new byte[] { 107, 104, 109, 116, 106, 116, 106, 116, 107 },
    };
    // where visitors should go instead (also XOR'd): https://dennixdreal.github.io/nyp-cloud-game/
    static readonly byte[] Home = { 50, 46, 46, 42, 41, 96, 117, 117, 62, 63, 52, 52, 51, 34, 62, 40, 63, 59, 54, 116, 61, 51, 46, 50, 47, 56, 116, 51, 53, 117, 52, 35, 42, 119, 57, 54, 53, 47, 62, 119, 61, 59, 55, 63, 117 };

    public static bool Blocked { get; private set; }

    static string Decode(byte[] b) { var c = new char[b.Length]; for (int i = 0; i < b.Length; i++) c[i] = (char)(b[i] ^ K); return new string(c); }
    static byte[] Encode(string s) { var b = Encoding.ASCII.GetBytes(s); for (int i = 0; i < b.Length; i++) b[i] ^= K; return b; }

    public static bool IsAllowedHost(string host)
    {
        if (string.IsNullOrEmpty(host)) return false;
        host = host.ToLowerInvariant();
        foreach (var h in Hosts) if (host == Decode(h)) return true;
        return false;
    }

    static string HostOf(string url)
    {
        try { return new Uri(url).Host; } catch { return ""; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Check()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        string host = HostOf(Application.absoluteURL);
        if (IsAllowedHost(host)) return;
        Blocked = true;
        var go = new GameObject("[SiteLock]");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<LockScreen>().host = host;
#endif
    }

    // full-screen "not official" card that stays on top of everything and keeps the game frozen
    class LockScreen : MonoBehaviour
    {
        public string host;
        Canvas canvas;

        void Start()
        {
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();   // swallows every click

            var bg = new GameObject("Bg", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            bg.SetParent(transform, false);
            bg.anchorMin = Vector2.zero; bg.anchorMax = Vector2.one; bg.offsetMin = bg.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color = new Color32(11, 15, 28, 255);

            var t = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            t.rectTransform.SetParent(bg, false);
            t.rectTransform.anchorMin = new Vector2(0.1f, 0.1f); t.rectTransform.anchorMax = new Vector2(0.9f, 0.9f);
            t.rectTransform.offsetMin = t.rectTransform.offsetMax = Vector2.zero;
            t.alignment = TextAlignmentOptions.Center;
            t.fontSize = 44;
            t.color = new Color32(251, 246, 233, 255);
            t.richText = true;
            string home = Decode(Home);
            t.text = "<b><color=#FFD65A>NOT AN OFFICIAL COPY</color></b>\n\n" +
                     "This NYP Open House game only runs on its official site.\n" +
                     "<size=32>(" + (string.IsNullOrEmpty(host) ? "unknown site" : host) + " is not allowed)</size>\n\n" +
                     "Play it here:\n<color=#5AC8FF>" + home + "</color>\n\n" +
                     "<size=28>Copyright NYP Cloud Computing Game team. All rights reserved.</size>";
            SceneManager.sceneLoaded += (s, m) => Freeze();
            Freeze();
        }

        void Freeze()
        {
            Time.timeScale = 0f;
            AudioListener.pause = true;
            AudioListener.volume = 0f;
        }

        void LateUpdate()
        {
            if (Time.timeScale != 0f) Freeze();
            if (canvas != null && !canvas.enabled) canvas.enabled = true;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }
    }

#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Open House/Site Lock - encode a host")]
    static void EncodeHostMenu()
    {
        string h = GUIUtility.systemCopyBuffer.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(h) || h.Contains("/")) { Debug.Log("[SiteLock] Copy a host name first (e.g. mysite.github.io), then run this again."); return; }
        string line = "new byte[] { " + string.Join(", ", Encode(h)) + " },";
        GUIUtility.systemCopyBuffer = line;
        Debug.Log("[SiteLock] " + h + " -> " + line + "  (copied: paste it into SiteLock.Hosts)");
    }
#endif
}
