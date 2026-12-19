using System.Runtime.InteropServices;
using UnityEngine;

// Phone or PC? Decides whether the on-screen d-pad / buttons and the phone layouts show.
//   Web build: asks the browser (DeviceDetect.jslib): phones and tablets get the phone controls,
//              PCs and laptops (even touch-screen laptops) get keyboard + mouse.
//              Add ?mobile=1 or ?mobile=0 to the game's URL to force either one for testing.
//   Android / iOS app: always phone.   Editor: PC (press F11 in Play mode to preview the phone controls).
public static class DeviceDetect
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] static extern int DeviceDetect_IsMobile();
#endif
    static bool? cached;

    public static bool IsMobile
    {
        get
        {
            if (cached.HasValue) return cached.Value;
#if UNITY_WEBGL && !UNITY_EDITOR
            bool m;
            try { m = DeviceDetect_IsMobile() == 1; } catch { m = Application.isMobilePlatform; }
            cached = m;
#elif UNITY_ANDROID || UNITY_IOS
            cached = true;
#else
            cached = Application.isMobilePlatform;
#endif
            Debug.Log("[DeviceDetect] " + (cached.Value ? "phone / tablet" : "PC / laptop"));
            return cached.Value;
        }
    }
}
