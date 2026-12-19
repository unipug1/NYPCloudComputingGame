using UnityEngine;

// Typewriter "blip" for dialogue and pop-up cards (no audio file needed: the blip is made in code).
// Each speaker gets their own pitch, so Nimbus, BYTE and the staff sound different.
// To use a real sound instead, assign TypeSound.CustomClip (e.g. from a component in your scene).
public static class TypeSound
{
    public static AudioClip CustomClip;
    public static float Volume = 0.26f;
    public static bool Enabled = true;

    static AudioSource source;
    static AudioClip blip;

    // call once per revealed character; plays on every 2nd letter, never on spaces / punctuation
    public static void Tick(char c, int index, string speaker)
    {
        if (!Enabled || !char.IsLetterOrDigit(c) || index % 2 != 0) return;
        Ensure();
        float vol = Volume;
        if (!string.IsNullOrEmpty(speaker) && speaker.ToLowerInvariant().Contains("narrator"))
            vol *= 0.6f;
        source.pitch = PitchFor(speaker) * Random.Range(0.95f, 1.05f);
        source.PlayOneShot(CustomClip != null ? CustomClip : blip, vol);
    }

    // extra wait after punctuation, so sentences "breathe"
    public static float PauseAfter(char c)
    {
        switch (c)
        {
            case '.': case '!': case '?': return 0.16f;
            case ',': case ';': case ':': return 0.08f;
            default: return 0f;
        }
    }

    public static float PauseAfter(string text, int index)
    {
        if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length) return 0f;
        char c = text[index];
        // pause slightly longer at the end of an ellipsis group
        if (c == '.')
        {
            bool nextIsDot = index + 1 < text.Length && text[index + 1] == '.';
            if (nextIsDot) return 0.10f;
            return 0.18f;
        }
        return PauseAfter(c);
    }

    static float PitchFor(string speaker)
    {
        if (string.IsNullOrEmpty(speaker)) return 0.92f;
        var s = speaker.ToLowerInvariant();
        if (s.Contains("nimbus")) return 1.32f;
        if (s.Contains("byte")) return 0.74f;
        if (s.Contains("tan")) return 0.84f;
        if (s.Contains("wei li") || s.Contains("ray")) return 1.12f;
        if (s.Contains("denni") || s.Contains("archie")) return 1.05f;
        if (s.Contains("bez") || s.Contains("nimbus")) return 1.00f;
        if (s.Contains("network") || s.Contains("tech")) return 0.95f;
        if (s.Contains("pixel")) return 1.22f;
        if (s.Contains("narrator")) return 0.90f;
        int h = 0; foreach (var ch in s) h = h * 31 + ch;
        return 0.9f + (Mathf.Abs(h) % 7) * 0.05f;
    }

    static void Ensure()
    {
        if (source != null) return;
        var go = new GameObject("[TypeSound]");
        Object.DontDestroyOnLoad(go);
        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0;
        AudioMixerRouter.RouteAsSFX(source);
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
            wave = Mathf.Clamp(wave * 2.2f, -1f, 1f);
            data[i] = wave * env * 0.6f;
        }
        var clip = AudioClip.Create("type-blip", n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
