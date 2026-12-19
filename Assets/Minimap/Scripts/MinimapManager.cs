using UnityEngine;
using TMPro;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class MinimapManager : MonoBehaviour
{
    [Header("UI Elements")]
    public GameObject mapUIPanel;
    public TMP_Dropdown roomDropdown;
    public RectTransform minimapRect; // ui panel
    public GameObject smallMinimap;

    [Header("Camera Settings")]
    public Camera minimapCamera;
    public Transform mapCamera;
    public float zoomStep = 1.0f;

    [Header("Room Configuration")]
    public List<RoomData> allRooms;
    public RoomData currentRoom;

    [Header("Map Bounds")]
    public Vector2 worldMin, worldMax;

    private int activeRoomIndex = 0;
    private bool isDragging = false;

    // the room shown on the big map: the camera fits it and can't drift into empty space or zoom out past it
    Bounds view;
    bool hasView;
    float fitSize, minSize = 3f;
    float lastPinch = -1f;
    static readonly Color EmptyColor = new Color32(20, 27, 46, 255);   // outside the map = panel navy, not grey

    private void Start()
    {
        mapUIPanel.SetActive(false); // hide map by default
        SetupDropdown();
    }

    private void Update()
    {
        // toggle map UI with 'M' key
        bool locked = (DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
                      || ScreenFader.IsTransitioning || PauseMenu.IsPaused || OHPopup.IsOpen;
        if (!locked && Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame && !TypingGuard.IsTyping)
            ToggleMap();

        // Only process map movement if the map is open
        if (mapUIPanel.activeSelf && minimapRect != null)
        {
            if (!HandlePinch()) HandleMapDragging();
            HandleWheel();
        }
    }

    // mouse wheel over the map: zoom in/out around the room
    void HandleWheel()
    {
        var m = Mouse.current;
        if (m == null || minimapCamera == null) return;
        float s = m.scroll.ReadValue().y;
        if (Mathf.Abs(s) < 0.01f) return;
        if (!RectTransformUtility.RectangleContainsScreenPoint(minimapRect, m.position.ReadValue(), null)) return;
        SetZoom(minimapCamera.orthographicSize * (s > 0 ? 0.88f : 1.0f / 0.88f));
    }

    // phones: two fingers pinch to zoom, one finger drags
    bool HandlePinch()
    {
        var ts = Touchscreen.current;
        if (ts == null || minimapCamera == null) return false;
        int down = 0; Vector2 a = default, b = default;
        foreach (var t in ts.touches)
        {
            if (!t.press.isPressed) continue;
            if (down == 0) a = t.position.ReadValue(); else if (down == 1) b = t.position.ReadValue();
            down++;
        }
        if (down < 2) { lastPinch = -1f; return false; }
        float d = Vector2.Distance(a, b);
        if (lastPinch > 0f && d > 1f) SetZoom(minimapCamera.orthographicSize * lastPinch / d);
        lastPinch = d;
        isDragging = false;
        return true;
    }

    void SetZoom(float size)
    {
        float max = hasView ? fitSize : (allRooms.Count > 0 && allRooms[activeRoomIndex] != null ? allRooms[activeRoomIndex].maxZoom : 30f);
        minimapCamera.orthographicSize = Mathf.Clamp(size, minSize, Mathf.Max(minSize, max));
        ClampToView();
    }

    // keep the camera inside the room (at full zoom-out the whole room is centred)
    void ClampToView()
    {
        if (!hasView || minimapCamera == null) return;
        float h = minimapCamera.orthographicSize, w = h * minimapCamera.aspect;
        var p = minimapCamera.transform.position;
        p.x = view.size.x * 0.5f <= w ? view.center.x : Mathf.Clamp(p.x, view.min.x + w, view.max.x - w);
        p.y = view.size.y * 0.5f <= h ? view.center.y : Mathf.Clamp(p.y, view.min.y + h, view.max.y - h);
        minimapCamera.transform.position = p;
    }

    // M key and the phone MAP button
    public void ToggleMap()
    {
        if ((DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
            || ScreenFader.IsTransitioning || PauseMenu.IsPaused || OHPopup.IsOpen)
            return;
        bool isActive = !mapUIPanel.activeSelf;
        mapUIPanel.SetActive(isActive);
        smallMinimap.SetActive(!isActive);
        if (isActive) UpdateDropdownToCurrentRoom();
    }

    public bool MapOpen => mapUIPanel != null && mapUIPanel.activeSelf;

    // room buttons on the big map (MapPanelStyle)
    public int ShownRoom => activeRoomIndex;
    public void ShowRoom(int index)
    {
        FocusCameraOnRoom(index);
        if (roomDropdown != null && index >= 0 && index < allRooms.Count) roomDropdown.SetValueWithoutNotify(index);
    }

    private void HandleMapDragging()
    {
        if (Mouse.current == null) return;
        Vector2 mousePosition = Mouse.current.position.ReadValue();

        // check if mouse is inside rect transform boundaries
        bool isInsideMinimap = RectTransformUtility.RectangleContainsScreenPoint(
            minimapRect,
            mousePosition,
            null // null since overlay
        );

        // detect left-click down inside mini,ap
        if (Mouse.current.leftButton.wasPressedThisFrame && isInsideMinimap)
        {
            isDragging = true;
        }

        // detect left-click release to stop dragging
        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDragging = false;
        }

        // while holding down left-click and dragging inside the map
        if (isDragging && Mouse.current.leftButton.isPressed)
        {
            Vector2 mouseDelta = Mouse.current.delta.ReadValue();
            PanCamera(mouseDelta);
        }
    }

    private void PanCamera(Vector2 delta)
    {
        if (minimapCamera == null || minimapRect == null) return;

        // calculate world movement based on screen drag delta and current camera zoom
        // can add in sensitivity later
        float scaleFactor = minimapCamera.orthographicSize / minimapRect.rect.height;
        Vector3 move = new Vector3(-delta.x * scaleFactor, -delta.y * scaleFactor, 0f);

        Vector3 newPos = minimapCamera.transform.position + move;

        // clamp position to world bounds
        newPos.x = Mathf.Clamp(newPos.x, worldMin.x, worldMax.x);
        newPos.y = Mathf.Clamp(newPos.y, worldMin.y, worldMax.y);

        minimapCamera.transform.position = newPos;
        ClampToView();
    }

    void SetupDropdown()
    {
        roomDropdown.ClearOptions();
        List<string> options = new List<string>();

        foreach (RoomData roomData in allRooms)
        {
            options.Add(roomData.name);
        }

        roomDropdown.AddOptions(options);
        roomDropdown.onValueChanged.AddListener(OnDropdownRoomChanged);
    }

    // when player enters a new room physically
    public void SetCurrentPhysicalRoom(RoomData newRoom)
    {
        currentRoom = newRoom;
    }

    void UpdateDropdownToCurrentRoom()
    {
        if (currentRoom == null) return;
        int index = allRooms.IndexOf(currentRoom);
        if (index != -1)
        {
            roomDropdown.value = index;
            roomDropdown.RefreshShownValue();
            FocusCameraOnRoom(index);
        }
    }


    void OnDropdownRoomChanged(int index)
    {
        Debug.Log("Dropdown selected index: " + index);
        FocusCameraOnRoom(index);
    }


    void FocusCameraOnRoom(int index)
    {
        if (index < 0 || index >= allRooms.Count) return;

        RoomData targetRoom = allRooms[index];

        if (targetRoom == null || minimapCamera == null) return;
        activeRoomIndex = index;
        minimapCamera.backgroundColor = EmptyColor;

        // fit the camera to the room's floor (MapZone bounds), so only that room fills the map
        MapZone zone = null;
        foreach (var z in MapZone.All)
            if (z != null && (z.minimapRoom == targetRoom || z.gameObject == targetRoom.gameObject)) { zone = z; break; }
        if (zone != null && zone.bounds.size.sqrMagnitude > 0.01f)
        {
            view = zone.bounds;
            view.Expand(new Vector3(2f, 2f, 0f));                       // a little margin around the walls
            float aspect = Mathf.Max(0.1f, minimapCamera.aspect);
            fitSize = Mathf.Max(view.extents.y, view.extents.x / aspect);
            minSize = Mathf.Max(2.5f, fitSize * 0.25f);
            hasView = true;
            var c = view.center; c.z = minimapCamera.transform.position.z;
            minimapCamera.transform.position = c;
            minimapCamera.orthographicSize = fitSize;
            return;
        }

        hasView = false;
        Vector3 targetPosition = targetRoom.cameraPosition;

        // Preserve the camera's current Z position.
        targetPosition.z = minimapCamera.transform.position.z;

        minimapCamera.transform.position = targetPosition;
        minimapCamera.orthographicSize = targetRoom.defaultZoom;

        Debug.Log(
            "Selected room: " + targetRoom.name +
            " | Camera position: " + minimapCamera.transform.position +
            " | Zoom: " + minimapCamera.orthographicSize
        );
    }


    // zoom in / out buttons (also mouse wheel and pinch) - never further out than the whole room
    public void ZoomIn() { if (minimapCamera != null) SetZoom(minimapCamera.orthographicSize * 0.8f); }
    public void ZoomOut() { if (minimapCamera != null) SetZoom(minimapCamera.orthographicSize / 0.8f); }
}