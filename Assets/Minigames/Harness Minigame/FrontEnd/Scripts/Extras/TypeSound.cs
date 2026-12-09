using UnityEngine;

// Typewriter "blip" for dialogue and pop-up cards (no audio file needed: the blip is made in code).
// Each speaker gets their own pitch, so Nimbus, BYTE and the staff sound different.
// To use a real sound instead, assign TypeSound.CustomClip (e.g. from a component in your scene).
public static class TypeSound
{
    public static AudioClip CustomClip;
    public static float Volume = 0.35f;
    public static bool Enabled = true;

    static AudioSource source;
    static AudioClip blip;

    // call once per revealed character; plays on every 2nd letter, never on spaces / punctuation
    public static void Tick(char c, int index, string speaker)
    {
        if (!Enabled || !char.IsLetterOrDigit(c) || index % 2 != 0) return;
        Ensure();
        source.pitch = PitchFor(speaker) * Random.Range(0.94f, 1.06f);
        source.PlayOneShot(CustomClip != null ? CustomClip : blip, Volume);
    }

    // extra wait after punctuation, so sentences "breathe"
    public static float PauseAfter(char c)
    {
        switch (c)
        {
            case '.': case '!': case '?': return 0.18f;
            case ',': case ';': case ':': return 0.08f;
            default: return 0f;
        }
    }

    static float PitchFor(string speaker)
    {
        if (string.IsNullOrEmpty(speaker)) return 1f;
        var s = speaker.ToLower();
        if (s.Contains("nimbus")) return 1.35f;        // light, bubbly cloud
        if (s.Contains("byte")) return 0.75f;          // robot
        int h = 0; foreach (var ch in s) h = h * 31 + ch;
        return 0.9f + (Mathf.Abs(h) % 7) * 0.05f;      // everyone else: 0.9 - 1.2
    }

    static void Ensure()
    {
        if (source != null) return;
        var go = new GameObject("[TypeSound]");
        Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        if (blip == null) blip = MakeBlip();
    }

    // 45 ms soft square-ish blip with a quick fade
    static AudioClip MakeBlip()
    {
        const int rate = 22050;
        int n = (int)(rate * 0.045f);
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)rate;
            float env = Mathf.Clamp01(i / 40f) * (1f - i / (float)n);
            float wave = Mathf.Sin(2 * Mathf.PI * 620f * t);
            wave = Mathf.Clamp(wave * 2.2f, -1f, 1f);      // soften toward square
            data[i] = wave * env * 0.6f;
        }
        var clip = AudioClip.Create("type-blip", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
