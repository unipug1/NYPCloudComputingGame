#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Phone app builds for the App Store and Google Play (the OFFICIAL game: login required, phone controls on).
//   Tools > Build > Android App Bundle (.aab for Google Play)   -> AppBuilds/Android/NYPCloudGame.aab
//   Tools > Build > Android APK (install on your own phone)    -> AppBuilds/Android/NYPCloudGame.apk
//   Tools > Build > iOS Xcode project (finish on a Mac)        -> AppBuilds/iOS/  (open Unity-iPhone.xcodeproj in Xcode)
// Or drop a file "AppBuild.request" in the project folder containing  aab / apk / ios  (result in AppBuild.status).
//
// Every .aab / iOS build bumps the build number (the stores refuse the same number twice).
// Google Play needs the .aab signed with YOUR upload key: make one once in
//   Edit > Project Settings > Player > Android > Publishing Settings > Keystore Manager,
// then put its details in  AppSigning.local.json  next to Assets (never commit it):
//   { "keystore": "C:/path/nypcloud.keystore", "keystorePass": "...", "alias": "upload", "aliasPass": "..." }
// Building switches Unity's platform (the first switch re-imports assets and takes a while).
[InitializeOnLoad]
public static class AppBuilder
{
    // ---- app identity: change these to match the App Store Connect / Play Console listing ----
    public const string AppName = "NYP Cloud Game";
    public const string BundleId = "sg.nypcloud.openhouse";      // must be unique; can't change after the first upload
    public const string Company = "NYP Cloud Computing CCA";
    public const string Version = "1.0.0";

    static string Root => Path.GetDirectoryName(Application.dataPath);
    static string RequestFile => Path.Combine(Root, "AppBuild.request");
    static string StatusFile => Path.Combine(Root, "AppBuild.status");
    static double nextCheck;

    static AppBuilder() { EditorApplication.update += Poll; }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextCheck) return;
        nextCheck = EditorApplication.timeSinceStartup + 2;
        if (!File.Exists(RequestFile) || EditorApplication.isCompiling || EditorApplication.isPlaying) return;
        string what = File.ReadAllText(RequestFile).Trim().ToLower();
        File.Delete(RequestFile);
        EditorApplication.delayCall += () =>
        {
            if (what.Contains("ios")) BuildIOS();
            else if (what.Contains("apk")) BuildApk();
            else BuildAab();
        };
    }

    static void Status(string s) { File.WriteAllText(StatusFile, System.DateTime.Now.ToString("HH:mm:ss") + " " + s); Debug.Log("[AppBuilder] " + s); }

    [MenuItem("Tools/Build/Android App Bundle (Google Play)")] public static void BuildAab() => BuildAndroid(true);
    [MenuItem("Tools/Build/Android APK (test on a phone)")] public static void BuildApk() => BuildAndroid(false);

    static void Common(NamedBuildTarget t)
    {
        PlayerSettings.productName = AppName;
        PlayerSettings.companyName = Company;
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.SetApplicationIdentifier(t, BundleId);
        PlayerSettings.SetScriptingBackend(t, ScriptingImplementation.IL2CPP);
        // landscape only (the game is 16:9)
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.statusBarHidden = true;
        SetIcon(t);
    }

    static void BuildAndroid(bool bundle)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        { Status("FAILED: Android Build Support isn't installed (Unity Hub > Installs > Manage > Add modules)."); return; }
        var t = NamedBuildTarget.Android;
        Common(t);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;      // Google Play requires 64-bit
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;   // newest installed
        PlayerSettings.Android.forceInternetPermission = true;
        EditorUserBuildSettings.buildAppBundle = bundle;
        if (bundle) PlayerSettings.Android.bundleVersionCode++;
        bool signed = ApplySigning();
        if (bundle && !signed)
        { Status("FAILED: no upload key yet - make one in Keystore Manager and fill AppSigning.local.json (see AppBuilder.cs)."); return; }

        string dir = Path.Combine(Root, "AppBuilds", "Android");
        Directory.CreateDirectory(dir);
        string file = Path.Combine(dir, "NYPCloudGame." + (bundle ? "aab" : "apk"));
        Run(BuildTarget.Android, BuildTargetGroup.Android, file,
            (bundle ? "AAB" : "APK") + " v" + Version + " (" + PlayerSettings.Android.bundleVersionCode + ")" + (signed ? "" : " debug-signed"));
    }

    [MenuItem("Tools/Build/iOS Xcode project (finish on a Mac)")]
    public static void BuildIOS()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
        { Status("FAILED: iOS Build Support isn't installed (Unity Hub > Installs > Manage > Add modules)."); return; }
        var t = NamedBuildTarget.iOS;
        Common(t);
        PlayerSettings.iOS.targetOSVersionString = "13.0";
        PlayerSettings.iOS.appleEnableAutomaticSigning = true;     // the Mac picks the team in Xcode
        PlayerSettings.iOS.requiresFullScreen = true;
        int n = 0; int.TryParse(PlayerSettings.iOS.buildNumber, out n);
        PlayerSettings.iOS.buildNumber = (n + 1).ToString();
        string dir = Path.Combine(Root, "AppBuilds", "iOS");
        Run(BuildTarget.iOS, BuildTargetGroup.iOS, dir, "iOS Xcode project v" + Version + " (" + PlayerSettings.iOS.buildNumber + ")");
    }

    static void Run(BuildTarget target, BuildTargetGroup group, string path, string label)
    {
        Status("BUILDING " + label + "...");
        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes, locationPathName = path, target = target, targetGroup = group, options = BuildOptions.None
        });
        var r = report.summary;
        if (r.result == BuildResult.Succeeded)
            Status("SUCCEEDED " + label + " " + (r.totalSize / (1024f * 1024f)).ToString("0.0") + " MB in " + r.totalTime.TotalMinutes.ToString("0.0") + " min -> " + path);
        else
        {
            var errs = report.steps.SelectMany(s => s.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Take(15);
            Status("FAILED " + label + " (" + r.result + ", " + r.totalErrors + " errors)\n" + string.Join("\n", errs));
        }
    }

    [System.Serializable] class Signing { public string keystore, keystorePass, alias, aliasPass; }

    // upload key from AppSigning.local.json (kept out of git). Returns false if there isn't one yet.
    static bool ApplySigning()
    {
        string f = Path.Combine(Root, "AppSigning.local.json");
        if (!File.Exists(f)) { PlayerSettings.Android.useCustomKeystore = false; return false; }
        var s = JsonUtility.FromJson<Signing>(File.ReadAllText(f));
        if (s == null || string.IsNullOrEmpty(s.keystore) || !File.Exists(s.keystore)) { PlayerSettings.Android.useCustomKeystore = false; return false; }
        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = s.keystore;
        PlayerSettings.Android.keystorePass = s.keystorePass;
        PlayerSettings.Android.keyaliasName = s.alias;
        PlayerSettings.Android.keyaliasPass = s.aliasPass;
        return true;
    }

    // app icon: Assets/AppIcon/app_icon.png (1024x1024). Replace that file to change the icon.
    static void SetIcon(NamedBuildTarget t)
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/AppIcon/app_icon.png");
        if (icon == null) { Debug.LogWarning("[AppBuilder] No Assets/AppIcon/app_icon.png - the default Unity icon will be used."); return; }
        PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
    }
}
#endif
