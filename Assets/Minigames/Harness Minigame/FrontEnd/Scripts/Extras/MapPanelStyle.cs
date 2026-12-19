using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Re-skins the big map (M) at runtime: dark backdrop, framed panel with a title, friendly room names
// as buttons down the side (no dropdown), a legend, a close button, an undistorted map view, and "Teleport here" for the picked room.
// The map draws above the game HUD (progress bar, quest list, controls bar, pause button).
// Works on top of the team's MinimapManager (nothing in it changes). Added by Build Map Gameplay.
[RequireComponent(typeof(MinimapManager))]
public class MapPanelStyle : MonoBehaviour
{
    static readonly Color Navy = new Color32(20, 27, 46, 250), Ink = new Color32(11, 15, 28, 255), Cream = new Color32(251, 246, 233, 255),
        Amber = new Color32(245, 192, 74, 255), Muted = new Color32(174, 184, 218, 255);
    const float SideW = 300f;                     // left column with the room buttons

    MinimapManager mm;
    GameObject backdrop;
    readonly System.Collections.Generic.List<Image> roomButtons = new System.Collections.Generic.List<Image>();
    readonly System.Collections.Generic.List<TextMeshProUGUI> roomLabels = new System.Collections.Generic.List<TextMeshProUGUI>();
    TextMeshProUGUI teleportLabel;
    Sprite roomSlate, roomAmber;

    IEnumerator Start()
    {
        yield return null;                    // let MinimapManager fill its dropdown first
        mm = GetComponent<MinimapManager>();
        if (mm == null || mm.mapUIPanel == null) yield break;
        Style();
    }

    void Update()
    {
        if (backdrop != null && mm != null && mm.mapUIPanel != null)
        {
            bool open = mm.mapUIPanel.activeSelf;
            backdrop.SetActive(open);
            // nested canvases drop their sorting override while hidden: put it back every time the map is open
            if (open) { OnTop(backdrop, 344); OnTop(mm.mapUIPanel, 345); }
            PauseMenu.MapOpen = open;      // hides the pause button (it sits where the map's close button is)
        }
    }

    public void Close()
    {
        mm.mapUIPanel.SetActive(false);
        if (mm.smallMinimap != null) mm.smallMinimap.SetActive(true);
    }

    void Style()
    {
        var panel = mm.mapUIPanel.GetComponent<RectTransform>();
        if (panel == null) return;

        // dim everything behind the map; clicking it closes the map
        backdrop = new GameObject("Map Backdrop", typeof(RectTransform));
        backdrop.transform.SetParent(panel.parent, false);
        backdrop.transform.SetSiblingIndex(panel.GetSiblingIndex());
        Stretch((RectTransform)backdrop.transform, 0, 0, 0, 0);
        var bimg = backdrop.AddComponent<Image>(); bimg.color = new Color(0, 0, 0, 0.72f);
        backdrop.AddComponent<Button>().onClick.AddListener(Close);
        OnTop(backdrop, 344);
        backdrop.SetActive(mm.mapUIPanel.activeSelf);
        OnTop(panel.gameObject, 345);

        // framed textured pixel map panel (matching user's red sketch: textured BG + corner tech sweeps + squiggly map border!)
        panel.anchorMin = new Vector2(0.05f, 0.05f); panel.anchorMax = new Vector2(0.95f, 0.94f);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var img = panel.GetComponent<Image>(); if (img == null) img = panel.gameObject.AddComponent<Image>();
        var bgTexSpr    = Resources.Load<Sprite>("PixelHUD/hud_map_bg_textured");
        var squigglySpr = Resources.Load<Sprite>("PixelHUD/hud_map_squiggly_frame");
        var panelSpr    = Resources.Load<Sprite>("PixelHUD/hud_map_panel");
        var btnAmber    = Resources.Load<Sprite>("PixelHUD/hud_btn_amber");
        var btnSlate    = Resources.Load<Sprite>("PixelHUD/hud_btn_slate");
        var btnRed      = Resources.Load<Sprite>("PixelHUD/hud_btn_red");
        var btnCream    = Resources.Load<Sprite>("PixelHUD/hud_btn_cream");
        var keySpr      = Resources.Load<Sprite>("PixelHUD/hud_keycap");

        if (bgTexSpr != null) { img.sprite = bgTexSpr; img.type = Image.Type.Simple; img.color = Color.white; }
        else if (panelSpr != null) { img.sprite = panelSpr; img.type = Image.Type.Sliced; img.color = Color.white; }
        else { img.sprite = null; img.color = Navy; }
        var ol = panel.GetComponent<Outline>(); if (ol != null) ol.enabled = false;

        var title = OHPopup.Text("Map Title", panel, "SIT LEVEL 3  -  CAMPUS MAP", 40, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -72), new Vector2(0, -16));
        title.fontStyle = FontStyles.Bold;

        // Locate the ACTUAL square map viewport RawImage (MinimapView), NOT the root mapUIPanel!
        var raw = panel.GetComponentInChildren<RawImage>(true);
        RectTransform view = raw != null ? raw.rectTransform : null;
        if (view != null)
        {
            mm.minimapRect = view; // make drag-panning operate accurately on the actual map square

            var area = new GameObject("Map Area", typeof(RectTransform));
            area.transform.SetParent(panel, false);
            var art = (RectTransform)area.transform;
            // Generous top (156) & bottom (106) clearance so map + squiggly frame NEVER touches title, dropdown, legend, or zoom!
            // left column for the room buttons; generous top/bottom so the squiggly frame never touches title, legend or zoom
            Stretch(art, SideW + 72, 106, 56, 120);
            area.transform.SetSiblingIndex(0);

            view.SetParent(art, false);
            view.localScale = Vector3.one;
            Stretch(view, 0, 0, 0, 0);
            if (raw.texture != null)
            {
                var fit = view.GetComponent<AspectRatioFitter>(); if (fit == null) fit = view.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = raw.texture.width / (float)Mathf.Max(1, raw.texture.height);
            }
            var oldOutline = view.gameObject.GetComponent<Outline>();
            if (oldOutline != null) oldOutline.enabled = false;

            // Remove any stale SquigglyBorder accidentally placed on panel
            var staleSq = panel.Find("SquigglyBorder");
            if (staleSq != null) Destroy(staleSq.gameObject);

            // Squiggly hand-crafted pixel border hugging STRICTLY the square MinimapView viewport!
            if (squigglySpr != null && view.Find("SquigglyBorder") == null)
            {
                var sq = new GameObject("SquigglyBorder", typeof(RectTransform), typeof(Image));
                sq.transform.SetParent(view, false);
                var sqRt = sq.GetComponent<RectTransform>();
                sqRt.anchorMin = Vector2.zero; sqRt.anchorMax = Vector2.one;
                sqRt.offsetMin = new Vector2(-10f, -10f); sqRt.offsetMax = new Vector2(10f, 10f);
                var sqImg = sq.GetComponent<Image>();
                sqImg.sprite = squigglySpr;
                sqImg.type = Image.Type.Simple;
                sqImg.color = Color.white;
                sqImg.raycastTarget = false;
            }
        }

        // room buttons down the left side (easier than a dropdown), then "Teleport to <room>"
        roomSlate = btnSlate; roomAmber = btnAmber;
        if (mm.allRooms != null && mm.allRooms.Count > 0)
        {
            if (mm.roomDropdown != null) mm.roomDropdown.gameObject.SetActive(false);
            var head = OHPopup.Text("Rooms Label", panel, "ROOMS  -  tap one to look", 22, Muted, TextAlignmentOptions.MidlineLeft);
            OHPopup.Place(head.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -118), new Vector2(40 + SideW, -84));
            float y = -124;
            roomButtons.Clear(); roomLabels.Clear();
            for (int i = 0; i < mm.allRooms.Count; i++)
            {
                var room = mm.allRooms[i];
                if (room == null) { roomButtons.Add(null); roomLabels.Add(null); continue; }
                string name = string.IsNullOrEmpty(room.roomName) ? room.name : room.roomName;
                var r = OHPopup.Rect("Room " + name, panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36 + SideW / 2f, y - 25), new Vector2(SideW, 50));
                var bi = r.gameObject.AddComponent<Image>(); Skin(bi, btnSlate, Ink);
                var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = bi;
                int idx = i;
                b.onClick.AddListener(() => mm.ShowRoom(idx));
                var l = OHPopup.Text("Label", r, name, 24, Cream, TextAlignmentOptions.MidlineLeft);
                OHPopup.Place(l.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 0), new Vector2(-10, 0));
                l.textWrappingMode = TextWrappingModes.NoWrap; l.enableAutoSizing = true; l.fontSizeMin = 16; l.fontSizeMax = 24;
                roomButtons.Add(bi); roomLabels.Add(l);
                y -= 58;
            }
            var tpb = OHPopup.Rect("Teleport Button", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(36 + SideW / 2f, y - 40), new Vector2(SideW, 64));
            var timg = tpb.gameObject.AddComponent<Image>(); Skin(timg, btnAmber, Amber);
            var tbtn = tpb.gameObject.AddComponent<Button>(); tbtn.targetGraphic = timg; tbtn.onClick.AddListener(TeleportToPicked);
            teleportLabel = OHPopup.Text("Label", tpb, "Teleport here", 26, Ink, TextAlignmentOptions.Center);
            OHPopup.Place(teleportLabel.rectTransform, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
            teleportLabel.fontStyle = FontStyles.Bold; teleportLabel.enableAutoSizing = true; teleportLabel.fontSizeMin = 16; teleportLabel.fontSizeMax = 26;
        }

        // zoom buttons: right under the map, centred on it (not in the panel's corner)
        if (view != null)
        {
            var zoom = panel.Find("ButtonContainer") as RectTransform;
            if (zoom != null)
            {
                var mapBox = view.parent as RectTransform;
                if (mapBox != null) zoom.SetParent(mapBox, false);
                zoom.anchorMin = zoom.anchorMax = new Vector2(0.5f, 0); zoom.pivot = new Vector2(0.5f, 1);
                zoom.sizeDelta = new Vector2(300f, 52f);
                zoom.anchoredPosition = new Vector2(0f, -22f);
                var hlg = zoom.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = zoom.gameObject.AddComponent<HorizontalLayoutGroup>();
                hlg.spacing = 14f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true; hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true; hlg.childForceExpandHeight = true;
                foreach (var b in zoom.GetComponentsInChildren<Button>(true))
                {
                    var bi = b.GetComponent<Image>();
                    if (bi != null && btnSlate != null) { bi.sprite = btnSlate; bi.type = Image.Type.Sliced; bi.pixelsPerUnitMultiplier = 0.25f; bi.color = Color.white; }
                    var bt = b.GetComponentInChildren<TMP_Text>(true);
                    if (bt != null) { bt.color = Cream; bt.fontSize = 22; bt.fontStyle = FontStyles.Bold; }
                }
            }
        }

        // legend, bottom left: coloured squares + words
        float lx = 28;
        foreach (var (col, words) in new[] { (new Color32(255, 70, 70, 255), "You"), (new Color32(255, 220, 60, 255), "People & quests"),
                                             (new Color32(90, 200, 255, 255), "Teleport pads"), (new Color32(0, 0, 0, 0), "Drag to move, scroll to zoom") })
        {
            if (col.a > 0)
            {
                var sq = OHPopup.Rect("Key", panel, Vector2.zero, Vector2.zero, new Vector2(lx + 9, 44), new Vector2(18, 18));
                sq.gameObject.AddComponent<Image>().color = col;
                lx += 28;
            }
            var t = OHPopup.Text("Legend " + words, panel, words, 22, col.a > 0 ? Cream : Muted, TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            OHPopup.Place(t.rectTransform, Vector2.zero, Vector2.zero, new Vector2(lx, 26), new Vector2(lx + 260, 62));
            lx += words.Length * 12f + 36;   // rough width (the map panel may be inactive here, so TMP can't measure yet)
        }

        // close button + [M] keycap badge, top right
        var close = OHPopup.Rect("Close", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-56, -50), new Vector2(60, 52));
        var cimg = close.gameObject.AddComponent<Image>();
        if (btnRed != null) { cimg.sprite = btnRed; cimg.type = Image.Type.Sliced; cimg.color = Color.white; }
        else cimg.color = Amber;
        var cb = close.gameObject.AddComponent<Button>(); cb.targetGraphic = cimg; cb.onClick.AddListener(Close);
        var cx = OHPopup.Text("X", close, "X", 28, Cream, TextAlignmentOptions.Center);
        OHPopup.Place(cx.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); cx.fontStyle = FontStyles.Bold;

        var mkc = OHPopup.Rect("KeyM", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-150, -50), new Vector2(96, 38));
        var mki = mkc.gameObject.AddComponent<Image>();
        if (keySpr != null) { mki.sprite = keySpr; mki.type = Image.Type.Sliced; mki.color = Color.white; }
        else mki.color = Ink;
        var mkt = OHPopup.Text("M", mkc, "M  CLOSE", 18, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(mkt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); mkt.fontStyle = FontStyles.Bold;
    }

    static void Skin(Image img, Sprite spr, Color fallback)
    {
        if (spr != null) { img.sprite = spr; img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.25f; img.color = Color.white; }
        else img.color = fallback;
    }

    // highlight the room you're looking at, and name it on the teleport button
    void LateUpdate()
    {
        if (mm == null || roomButtons.Count == 0 || !mm.MapOpen) return;
        int s = mm.ShownRoom;
        for (int i = 0; i < roomButtons.Count; i++)
        {
            if (roomButtons[i] == null) continue;
            bool on = i == s;
            Skin(roomButtons[i], on ? roomAmber : roomSlate, on ? Amber : (Color)Ink);
            roomLabels[i].color = on ? Ink : Cream;
        }
        if (teleportLabel != null && s >= 0 && s < mm.allRooms.Count && mm.allRooms[s] != null)
        {
            string n = string.IsNullOrEmpty(mm.allRooms[s].roomName) ? mm.allRooms[s].name : mm.allRooms[s].roomName;
            teleportLabel.text = "Teleport to " + n;
        }
    }

    // sends the player to the room shown on the map, then closes the map
    void TeleportToPicked()
    {
        if (mm == null) return;
        if (EndGameFlow.BlockTeleport()) { Close(); return; }   // final minutes in the Hall of Fame
        if (ScreenFader.IsTransitioning || CampusStoryDirector.IsOpeningCutsceneRunning) return;
        if (!CampusStoryDirector.IsFullTeleportUnlocked)      // story: meet Nimbus in the lobby before teleporting around
        {
            OHPopup.Show("Locked", "Talk to Nimbus in the lobby first!", null, 0f, 0f, "OK", null, Amber);
            return;
        }
        int i = mm.ShownRoom;
        if (i < 0 || i >= mm.allRooms.Count || mm.allRooms[i] == null) return;
        string room = mm.allRooms[i].roomName;
        if (room == WinnerRoom.AreaName && !WinnerRoom.Unlocked)
        {
            OHPopup.Show("Locked", "The Winner Room opens when every quest is done. Keep going!", null, 0f, 0f, "OK", null, Amber);
            return;
        }
        var tp = MapTeleportPoint.For(room);
        if (tp == null) return;
        Close();
        PlayerTeleport.To(tp.Position, "Teleporting to " + room + "...");
    }

    // its own canvas sorting, so the map covers the HUD canvases
    static void OnTop(GameObject go, int order)
    {
        var c = go.GetComponent<Canvas>(); if (c == null) c = go.AddComponent<Canvas>();
        if (c.overrideSorting && c.sortingOrder == order) return;
        c.overrideSorting = true; c.sortingOrder = order;
        if (go.GetComponent<GraphicRaycaster>() == null) go.AddComponent<GraphicRaycaster>();
    }

    static void Stretch(RectTransform rt, float l, float b, float r, float t)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
    }
}
