// SUMO inside the game: the website is placed exactly over the content area of the game's SUMO panel
// (SumoEmbed.cs draws the panel in Unity and sends where its content area is, as fractions of the canvas).
mergeInto(LibraryManager.library, {
  SumoEmbed_Show: function (urlPtr, x, y, w, h) {
    var url = UTF8ToString(urlPtr);
    var f = document.getElementById("sumo-embed");
    if (!f) {
      f = document.createElement("iframe");
      f.id = "sumo-embed";
      f.setAttribute("allow", "clipboard-read; clipboard-write; fullscreen");
      f.style.cssText = "position:fixed;border:0;background:#fff;z-index:50";
      document.body.appendChild(f);
    }
    if (f.getAttribute("data-url") !== url) { f.setAttribute("data-url", url); f.src = url; }
    var c = document.querySelector("#unity-canvas") || document.querySelector("canvas");
    var r = c ? c.getBoundingClientRect() : { left: 0, top: 0, width: window.innerWidth, height: window.innerHeight };
    f.style.left = (r.left + x * r.width) + "px";
    f.style.top = (r.top + y * r.height) + "px";
    f.style.width = (w * r.width) + "px";
    f.style.height = (h * r.height) + "px";
  },

  SumoEmbed_Hide: function () {
    var f = document.getElementById("sumo-embed");
    if (f) f.parentNode.removeChild(f);
    var c = document.querySelector("#unity-canvas") || document.querySelector("canvas");
    if (c) c.focus();
  },

  SumoEmbed_OpenTab: function (urlPtr) {
    window.open(UTF8ToString(urlPtr), "_blank");
  }
});
