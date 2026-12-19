// Which version of the game this build is.
//   Official (default, unipug1 repo / event kiosks / App Store + Google Play apps): visitors must log in or make an
//            account before playing, no "Play as guest".
//   Demo (OH_DEMO define, Denni's GitHub Pages site): "Play as guest".
// Both: on-screen phone controls only on phones / tablets (DeviceDetect), keyboard + mouse on PCs.
// The demo web build is made with Tools > Build > WebGL DEMO (or a WebBuild.request file containing "demo"),
// which adds OH_DEMO for that build only. Every other build is the official one.
public static class BuildFlavor
{
#if OH_DEMO
    public const bool Demo = true;
#else
    public const bool Demo = false;
#endif
#if UNITY_ANDROID || UNITY_IOS
    public const bool NativeMobile = true;     // the App Store / Google Play app
#else
    public const bool NativeMobile = false;
#endif
    public static bool Official => !Demo;
    public static bool AllowGuest => Demo;
    public static bool PhoneControls => NativeMobile || DeviceDetect.IsMobile;
}
