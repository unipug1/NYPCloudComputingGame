using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// On-screen phone controls for the DEMO web build (BuildFlavor.PhoneControls): a joystick to walk,
// an ACTION button (same as E: talk / use) and a MAP button (same as M).
// Only on phones/tablets, only on the map, and hidden while the home screen, a pop-up, a chat or the SUMO card is open.
// Minigames and dialogue already work by tapping (Unity treats a tap as a mouse click).
// Editor testing: F11 shows/hides them in Play mode (any build flavour).
public class MobileControls : MonoBehaviour
{
    public static Vector2 Move { get; private set; }
    static MobileControls instance;
#if UNITY_EDITOR
    static bool editorForce;
#endif

    GameObject root;
    RectTransform stickBase, stickKnob;
    Image actImg;
    TextMeshProUGUI actLabel;
    PlayerInteraction player;
    MinimapManager map;
    float nextFind;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
#if !UNITY_EDITOR
        if (!BuildFlavor.PhoneControls || !Application.isMobilePlatform) return;
#endif
        var go = new GameObject("[MobileControls]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<MobileControls>();
    }

    void Start()
    {
        root = new GameObject("Phone Controls", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        var c = root.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 300;
        var sc = root.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;   // phones: size by height

        // joystick (bottom left)
        stickBase = OHPopup.Rect("Stick", root.transform, Vector2.zero, Vector2.zero, new Vector2(260, 260), new Vector2(320, 320));
        var bi = stickBase.gameObject.AddComponent<Image>(); bi.sprite = Circle(); bi.color = new Color(1, 1, 1, 0.18f);
        stickKnob = OHPopup.Rect("Knob", stickBase, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 140));
        var ki = stickKnob.gameObject.AddComponent<Image>(); ki.sprite = Circle(); ki.color = new Color(1, 1, 1, 0.55f); ki.raycastTarget = false;
        stickBase.gameObject.AddComponent<Stick>().owner = this;

        // ACTION button (bottom right) = E
        var act = OHPopup.Rect("Action", root.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-230, 230), new Vector2(230, 230));
        actImg = act.gameObject.AddComponent<Image>(); actImg.sprite = Circle(); actImg.color = new Color32(245, 192, 74, 200);
        var ab = act.gameObject.AddComponent<Button>(); ab.targetGraphic = actImg; ab.onClick.AddListener(Act);
        actLabel = OHPopup.Text("Label", act, "TALK", 44, new Color32(11, 15, 28, 255), TextAlignmentOptions.Center);
        OHPopup.Place(actLabel.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        actLabel.fontStyle = FontStyles.Bold;

        // MAP button = M
        var mp = OHPopup.Rect("Map", root.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-470, 140), new Vector2(170, 110));
        var mi = mp.gameObject.AddComponent<Image>(); mi.color = new Color32(20, 27, 46, 210);
        var mb = mp.gameObject.AddComponent<Button>(); mb.targetGraphic = mi; mb.onClick.AddListener(ToggleMap);
        var ml = OHPopup.Text("Label", mp, "MAP", 40, new Color32(251, 246, 233, 255), TextAlignmentOptions.Center);
        OHPopup.Place(ml.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        ml.fontStyle = FontStyles.Bold;

        OHPopup.EnsureEventSystem();
        root.SetActive(false);
    }

    void Update()
    {
#if UNITY_EDITOR
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.f11Key.wasPressedThisFrame) editorForce = !editorForce;
        if (!editorForce) { Show(false); return; }
#endif
        if (Time.unscaledTime > nextFind || player == null)
        {
            nextFind = Time.unscaledTime + 1f;
            player = FindFirstObjectByType<PlayerInteraction>();
            map = FindFirstObjectByType<MinimapManager>();
        }

        bool on = player != null && player.isActiveAndEnabled
                  && !(FrontEndUI.Instance != null && FrontEndUI.Instance.frontEndRoot != null && FrontEndUI.Instance.frontEndRoot.activeInHierarchy)
                  && !OHPopup.IsOpen && !SumoEmbed.IsOpen
                  && !(DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning)
                  && !PauseMenu.IsPaused;
        Show(on);
        if (!on) return;

        bool canAct = player.CurrentTarget != null;
        actImg.color = canAct ? new Color32(245, 192, 74, 230) : new Color32(245, 192, 74, 90);
        actLabel.text = canAct ? "TALK" : "-";
        // the map hides the joystick (you drag the map instead)
        stickBase.gameObject.SetActive(map == null || !map.MapOpen);
    }

    void Show(bool on)
    {
        if (root != null && root.activeSelf != on) root.SetActive(on);
        if (!on) { Move = Vector2.zero; if (stickKnob != null) stickKnob.anchoredPosition = Vector2.zero; }
    }

    void Act() { if (player != null) player.TryInteract(); }
    void ToggleMap() { if (map != null) map.ToggleMap(); }

    // ---- joystick ----
    class Stick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public MobileControls owner;
        public void OnPointerDown(PointerEventData e) => OnDrag(e);
        public void OnDrag(PointerEventData e)
        {
            var rt = owner.stickBase;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var local)) return;
            float r = rt.sizeDelta.x * 0.5f;
            var v = Vector2.ClampMagnitude(local / r, 1f);
            owner.stickKnob.anchoredPosition = v * r;
            Move = v;
        }
        public void OnPointerUp(PointerEventData e) { owner.stickKnob.anchoredPosition = Vector2.zero; Move = Vector2.zero; }
    }

    // a soft round sprite made in code (no art file needed)
    static Sprite circle;
    static Sprite Circle()
    {
        if (circle != null) return circle;
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(N / 2f, N / 2f)) / (N / 2f);
                byte a = (byte)(Mathf.Clamp01((1f - d) * 24f) * 255);
                px[y * N + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(px); tex.Apply();
        circle = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f));
        return circle;
    }
}
