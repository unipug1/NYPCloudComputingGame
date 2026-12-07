using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Re-skins the big map (M) at runtime: dark backdrop, framed panel with a title, friendly room names
// in the dropdown, a legend, a close button, an undistorted map view, and "Teleport here" for the picked room.
// The map draws above the game HUD (progress bar, quest list, controls bar, pause button).
// Works on top of the team's MinimapManager (nothing in it changes). Added by Build Map Gameplay.
[RequireComponent(typeof(MinimapManager))]
public class MapPanelStyle : MonoBehaviour
{
    static readonly Color Navy = new Color32(20, 27, 46, 250), Ink = new Color32(11, 15, 28, 255), Cream = new Color32(251, 246, 233, 255),
        Amber = new Color32(245, 192, 74, 255), Muted = new Color32(174, 184, 218, 255);

    MinimapManager mm;
    GameObject backdrop;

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

        // framed panel
        panel.anchorMin = new Vector2(0.06f, 0.06f); panel.anchorMax = new Vector2(0.9f, 0.92f);   // leaves the pause button (top right) clear
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var img = panel.GetComponent<Image>(); if (img == null) img = panel.gameObject.AddComponent<Image>();
        img.sprite = null; img.color = Navy;
        var ol = panel.GetComponent<Outline>(); if (ol == null) ol = panel.gameObject.AddComponent<Outline>();
        ol.effectColor = Amber; ol.effectDistance = new Vector2(5, 5);

        var title = OHPopup.Text("Map Title", panel, "SIT LEVEL 3  -  MAP", 38, Amber, TextAlignmentOptions.Center);
        OHPopup.Place(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(0, -14));
        title.fontStyle = FontStyles.Bold;

        // map view inside a margin box, kept at its real aspect ratio
        if (mm.minimapRect != null)
        {
            var area = new GameObject("Map Area", typeof(RectTransform));
            area.transform.SetParent(panel, false);
            var art = (RectTransform)area.transform;
            Stretch(art, 24, 86, 24, 132);
            area.transform.SetSiblingIndex(0);
            var view = mm.minimapRect;
            view.SetParent(art, false);
            Stretch(view, 0, 0, 0, 0);
            var raw = view.GetComponent<RawImage>();
            if (raw != null && raw.texture != null)
            {
                var fit = view.GetComponent<AspectRatioFitter>(); if (fit == null) fit = view.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fit.aspectRatio = raw.texture.width / (float)Mathf.Max(1, raw.texture.height);
            }
            var frame = view.gameObject.GetComponent<Outline>(); if (frame == null) frame = view.gameObject.AddComponent<Outline>();
            frame.effectColor = new Color32(44, 53, 96, 255); frame.effectDistance = new Vector2(4, 4);
        }

        // room dropdown: friendly names, top left
        if (mm.roomDropdown != null)
        {
            var d = (RectTransform)mm.roomDropdown.transform;
            d.anchorMin = d.anchorMax = new Vector2(0, 1); d.pivot = new Vector2(0, 1);
            d.anchoredPosition = new Vector2(24, -76); d.sizeDelta = new Vector2(420, 46);
            for (int i = 0; i < mm.roomDropdown.options.Count && i < mm.allRooms.Count; i++)
                if (mm.allRooms[i] != null && !string.IsNullOrEmpty(mm.allRooms[i].roomName))
                    mm.roomDropdown.options[i].text = mm.allRooms[i].roomName;
            mm.roomDropdown.RefreshShownValue();
            // teleport to the picked room
            var tpb = OHPopup.Rect("Teleport Button", panel, new Vector2(0, 1), new Vector2(0, 1), new Vector2(456 + 130, -99), new Vector2(260, 46));
            var timg = tpb.gameObject.AddComponent<Image>(); timg.color = Amber;
            var tbtn = tpb.gameObject.AddComponent<Button>(); tbtn.targetGraphic = timg; tbtn.onClick.AddListener(TeleportToPicked);
            var tl = OHPopup.Text("Label", tpb, "Teleport here", 24, Ink, TextAlignmentOptions.Center);
            OHPopup.Place(tl.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); tl.fontStyle = FontStyles.Bold;
            var jump = OHPopup.Text("Jump Label", panel, "pick a room, then teleport", 22, Muted, TextAlignmentOptions.MidlineLeft);
            OHPopup.Place(jump.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(736, -122), new Vector2(1100, -76));
        }

        // zoom buttons, bottom right
        if (mm.minimapRect != null)
        {
            var zoom = panel.Find("ButtonContainer") as RectTransform;
            if (zoom != null)
            {
                zoom.anchorMin = zoom.anchorMax = new Vector2(1, 0); zoom.pivot = new Vector2(1, 0);
                zoom.anchoredPosition = new Vector2(-150, 20);
            }
        }

        // legend, bottom left: coloured squares + words
        float lx = 28;
        foreach (var (col, words) in new[] { (new Color32(255, 70, 70, 255), "You"), (new Color32(255, 220, 60, 255), "People & quests"),
                                             (new Color32(90, 200, 255, 255), "Teleport pads"), (new Color32(0, 0, 0, 0), "Drag to look around") })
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

        // close button + hint, top right
        var close = OHPopup.Rect("Close", panel, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-46, -46), new Vector2(64, 56));
        var cimg = close.gameObject.AddComponent<Image>(); cimg.color = Amber;
        var cb = close.gameObject.AddComponent<Button>(); cb.targetGraphic = cimg; cb.onClick.AddListener(Close);
        var cx = OHPopup.Text("X", close, "X", 30, Ink, TextAlignmentOptions.Center);
        OHPopup.Place(cx.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); cx.fontStyle = FontStyles.Bold;
        var hint = OHPopup.Text("Hint", panel, "M to close", 22, Muted, TextAlignmentOptions.MidlineRight);
        OHPopup.Place(hint.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-300, -70), new Vector2(-90, -22));
    }

    // sends the player to the room picked in the dropdown, then closes the map
    void TeleportToPicked()
    {
        if (mm == null || mm.roomDropdown == null) return;
        if (EndGameFlow.BlockTeleport()) { Close(); return; }   // final minutes in the Hall of Fame
        int i = mm.roomDropdown.value;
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
