using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// Story opening: the first time a visitor starts the game (no quests done yet) the screen flashes red three
// times with an alarm beep and a "Traffic Storm" warning, so the "NYP Cloud crashed" story lands straight away.
// Created automatically; nothing to place in the scene.
public class StoryAlarm : MonoBehaviour
{
    static StoryAlarm instance;
    static AudioClip beep;
    Image tint;
    TMPro.TMP_Text banner;
    AudioSource audioSrc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (instance != null) return;
        var go = new GameObject("Story Alarm");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<StoryAlarm>();
    }

    void OnEnable() { FrontEndUI.OnGameStarted += OnStart; }
    void OnDisable() { FrontEndUI.OnGameStarted -= OnStart; }

    void OnStart()
    {
        var qm = QuestManager.Instance;
        if (qm != null && qm.quests.Exists(q => q.completed)) return;      // returning player: story already started
        StopAllCoroutines();
        StartCoroutine(Play());
    }

    void Build()
    {
        var c = new GameObject("Alarm Canvas").AddComponent<Canvas>();
        c.transform.SetParent(transform, false);
        c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 340;
        var scaler = c.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;

        tint = OHPopup.Rect("Red", c.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        tint.color = new Color(1, 0, 0, 0); tint.raycastTarget = false;

        var bg = OHPopup.Rect("Banner", c.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -125), new Vector2(980, 110));
        var bgi = bg.gameObject.AddComponent<Image>(); bgi.color = new Color32(60, 8, 12, 235); bgi.raycastTarget = false;
        banner = OHPopup.Text("Text", bg, "! TRAFFIC STORM DETECTED !\n<size=70%>NYP Cloud offline - booth screens, video, AI guide and website are down</size>", 40,
            new Color32(255, 110, 110, 255), TMPro.TextAlignmentOptions.Center);
        OHPopup.Place(banner.rectTransform, Vector2.zero, Vector2.one, new Vector2(16, 8), new Vector2(-16, -8));
        banner.raycastTarget = false;

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false; audioSrc.volume = 0.35f;
        if (beep == null)
        {
            // two-tone alarm beep, generated (no sound file needed)
            int rate = 22050, n = rate / 4;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float f = i < n / 2 ? 880f : 660f;
                float env = Mathf.Min(1f, i / 200f) * Mathf.Min(1f, (n - i) / 400f);
                data[i] = (Mathf.Sin(2 * Mathf.PI * f * i / rate) > 0 ? 0.5f : -0.5f) * env;
            }
            beep = AudioClip.Create("alarm", n, 1, rate, false);
            beep.SetData(data, 0);
        }
    }

    IEnumerator Play()
    {
        if (tint == null) Build();
        tint.gameObject.SetActive(true); banner.transform.parent.gameObject.SetActive(true);
        bool sound = PlayerPrefs.GetInt("oh_sound", 1) == 1;
        for (int k = 0; k < 3; k++)
        {
            if (sound && audioSrc != null) audioSrc.PlayOneShot(beep);
            for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime)
            {
                tint.color = new Color(1, 0, 0, 0.28f * Mathf.Sin(t / 0.6f * Mathf.PI));
                yield return null;
            }
        }
        tint.color = new Color(1, 0, 0, 0);
        yield return new WaitForSecondsRealtime(1.2f);
        tint.gameObject.SetActive(false); banner.transform.parent.gameObject.SetActive(false);
    }
}
