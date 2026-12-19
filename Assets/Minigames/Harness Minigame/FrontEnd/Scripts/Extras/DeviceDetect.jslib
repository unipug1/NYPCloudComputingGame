// Is the page open on a phone / tablet browser? (DeviceDetect.cs)
// Phones and tablets: a touch screen and NO mouse/trackpad. A laptop with a touch screen still has a
// trackpad (a "fine" pointer), so it counts as a PC. ?mobile=1 / ?mobile=0 in the URL forces either way.
mergeInto(LibraryManager.library, {
  DeviceDetect_IsMobile: function () {
    try {
      var q = new URLSearchParams(window.location.search).get("mobile");
      if (q === "1" || q === "true") return 1;
      if (q === "0" || q === "false") return 0;
      var ua = navigator.userAgent || "";
      if (navigator.userAgentData && typeof navigator.userAgentData.mobile === "boolean" && navigator.userAgentData.mobile) return 1;
      if (/Android|iPhone|iPad|iPod|Mobile|Silk|Kindle|BlackBerry|Opera Mini|IEMobile/i.test(ua)) return 1;
      // iPadOS pretends to be a Mac: a "Mac" with a touch screen is an iPad
      if (/Macintosh/i.test(ua) && navigator.maxTouchPoints > 1) return 1;
      var mm = window.matchMedia ? function (m) { return window.matchMedia(m).matches; } : function () { return false; };
      var touchOnly = mm("(pointer: coarse)") && !mm("(any-pointer: fine)");
      return touchOnly ? 1 : 0;
    } catch (e) { return 0; }
  }
});
