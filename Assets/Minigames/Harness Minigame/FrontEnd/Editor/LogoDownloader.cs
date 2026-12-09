#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

// Tools > Open House > Download company logos
// Downloads the 4 cloud company logos (PNG renders from Wikimedia Commons) into Assets/OpenHouse/Logos/,
// then rebuilds the map gameplay so they show on the billboards and cards. Run again any time to refresh them.
public static class LogoDownloader
{
    static readonly (string file, string url)[] Logos =
    {
        ("aws.png",           "https://upload.wikimedia.org/wikipedia/commons/thumb/9/93/Amazon_Web_Services_Logo.svg/960px-Amazon_Web_Services_Logo.svg.png"),
        ("azure.png",         "https://upload.wikimedia.org/wikipedia/commons/thumb/f/fa/Microsoft_Azure.svg/960px-Microsoft_Azure.svg.png"),
        ("google-cloud.png",  "https://upload.wikimedia.org/wikipedia/commons/thumb/5/51/Google_Cloud_logo.svg/960px-Google_Cloud_logo.svg.png"),
        ("alibaba-cloud.png", "https://upload.wikimedia.org/wikipedia/commons/thumb/b/b3/AlibabaCloudLogo.svg/960px-AlibabaCloudLogo.svg.png"),
    };
    const string DIR = "Assets/OpenHouse/Logos";

    [MenuItem("Tools/Open House/Download company logos")]
    public static void Download()
    {
        Directory.CreateDirectory(DIR);
        int ok = 0;
        foreach (var (file, url) in Logos)
        {
            using (var req = UnityWebRequest.Get(url))
            {
                req.SetRequestHeader("User-Agent", "NYPOpenHouseGame/1.0 (Unity editor; logo import)");
                req.timeout = 30;
                var op = req.SendWebRequest();
                while (!op.isDone) System.Threading.Thread.Sleep(20);
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError("[Logos] " + file + " failed: " + req.responseCode + " " + req.error);
                    continue;
                }
                File.WriteAllBytes(Path.Combine(DIR, file), req.downloadHandler.data);
                ok++;
                Debug.Log("[Logos] Saved " + DIR + "/" + file + " (" + req.downloadHandler.data.Length / 1024 + " KB)");
            }
        }
        AssetDatabase.Refresh();
        Debug.Log("[Logos] " + ok + " of " + Logos.Length + " logos downloaded. Now run Tools > Open House > Build Trophy Hall to put them on the billboards.");
    }
}
#endif
