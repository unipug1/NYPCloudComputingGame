using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// routes every audio source in the game through the master music and sfx mixer groups
public class AudioMixerRouter : MonoBehaviour
{
    public static AudioMixerRouter Instance { get; private set; }

    public const string PrefMaster = "oh_vol_master";
    public const string PrefMusic = "oh_vol_music";
    public const string PrefSfx = "oh_vol_sfx";

    public const string ParamMaster = "MasterVolume";
    public const string ParamMusic = "MusicVolume";
    public const string ParamSfx = "SFXVolume";

    static AudioMixer mixer;
    static AudioMixerGroup masterGroup;
    static AudioMixerGroup musicGroup;
    static AudioMixerGroup sfxGroup;

    public static float MasterVolume { get; private set; } = 1f;
    public static float MusicVolume { get; private set; } = 1f;
    public static float SfxVolume { get; private set; } = 1f;

    float nextScanAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        EnsureMixerLoaded();
        LoadSavedVolumes();
        var go = new GameObject("[AudioMixerRouter]");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<AudioMixerRouter>();
    }

    static void EnsureMixerLoaded()
    {
        if (mixer != null) return;
        mixer = Resources.Load<AudioMixer>("GameAudioMixer");
        if (mixer == null) return;

        var masters = mixer.FindMatchingGroups("Master");
        if (masters != null && masters.Length > 0) masterGroup = masters[0];

        var musics = mixer.FindMatchingGroups("Music");
        if (musics != null && musics.Length > 0) musicGroup = musics[0];

        var sfxs = mixer.FindMatchingGroups("SFX");
        if (sfxs != null && sfxs.Length > 0) sfxGroup = sfxs[0];
    }

    static void LoadSavedVolumes()
    {
        // migrate old sound toggle preference if present
        float fallback = PlayerPrefs.GetInt("oh_sound", 1) == 1 ? 1f : 0f;
        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, fallback));
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, 1f));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, 1f));
        ApplyAllToMixer();
    }

    public static void SetMasterVolume(float value)
    {
        EnsureMixerLoaded();
        MasterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PrefMaster, MasterVolume);
        PlayerPrefs.SetInt("oh_sound", MasterVolume > 0.01f ? 1 : 0);
        ApplyAllToMixer();
    }

    public static void SetMusicVolume(float value)
    {
        EnsureMixerLoaded();
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PrefMusic, MusicVolume);
        ApplyAllToMixer();
    }

    public static void SetSfxVolume(float value)
    {
        EnsureMixerLoaded();
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(PrefSfx, SfxVolume);
        ApplyAllToMixer();
    }

    static void ApplyAllToMixer()
    {
        EnsureMixerLoaded();
        if (mixer != null)
        {
            AudioListener.volume = 1f;
            mixer.SetFloat(ParamMaster, LinearToDb(MasterVolume));
            mixer.SetFloat(ParamMusic, LinearToDb(MusicVolume));
            mixer.SetFloat(ParamSfx, LinearToDb(SfxVolume));
        }
        else
        {
            AudioListener.volume = MasterVolume;
        }
    }

    static float LinearToDb(float linear)
    {
        if (linear <= 0.0001f) return -80f;
        return Mathf.Log10(Mathf.Clamp(linear, 0.0001f, 1f)) * 20f;
    }

    public static void RouteAsMusic(AudioSource src)
    {
        if (src == null) return;
        EnsureMixerLoaded();
        if (musicGroup != null) src.outputAudioMixerGroup = musicGroup;
    }

    public static void RouteAsSFX(AudioSource src)
    {
        if (src == null) return;
        EnsureMixerLoaded();
        if (sfxGroup != null) src.outputAudioMixerGroup = sfxGroup;
    }

    public static void RouteAllUnassignedSources()
    {
        EnsureMixerLoaded();
        if (musicGroup == null && sfxGroup == null) return;

        var sources = FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sources.Length; i++)
        {
            var src = sources[i];
            if (src == null || src.outputAudioMixerGroup != null) continue;
            string n = src.gameObject.name.ToLowerInvariant();
            bool isMusic = src.loop || n.Contains("bgm") || n.Contains("music");
            src.outputAudioMixerGroup = isMusic ? musicGroup : sfxGroup;
        }
    }

    void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void Start()
    {
        ApplyAllToMixer();
        RouteAllUnassignedSources();
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        ApplyAllToMixer();
        RouteAllUnassignedSources();
    }

    void Update()
    {
        // periodically catch dynamically created audio sources in any minigame scene
        if (Time.unscaledTime >= nextScanAt)
        {
            nextScanAt = Time.unscaledTime + 1.0f;
            RouteAllUnassignedSources();
        }
    }
}
