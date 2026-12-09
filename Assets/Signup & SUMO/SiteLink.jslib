// "Paste" for the Harness finish screen (SiteLink.cs): Unity's text box can't read the browser clipboard,
// so read it here (asks permission once) or fall back to the browser's own box, where Ctrl+V / long-press works.
mergeInto(LibraryManager.library, {
  SiteLink_Paste: function (goPtr, methodPtr, currentPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr), current = UTF8ToString(currentPtr);
    function send(text) { if (text != null) SendMessage(go, method, String(text)); }
    function ask() {
      var text = window.prompt("Paste the link of your website (it ends in .github.io):", current || "");
      send(text);
    }
    if (navigator.clipboard && navigator.clipboard.readText && window.isSecureContext) {
      navigator.clipboard.readText().then(function (t) {
        if (t && t.indexOf(".github.io") >= 0) send(t); else ask();
      }).catch(ask);
    } else {
      ask();
    }
  }
});
