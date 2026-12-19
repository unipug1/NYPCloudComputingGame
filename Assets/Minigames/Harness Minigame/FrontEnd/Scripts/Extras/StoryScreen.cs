using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Story visuals: a booth screen that shows what the Traffic Storm broke, and changes as quests are fixed.
//   Booth     : flickers "OFFLINE" until the Wire Game is done, then lights up; plays the showcase video after File Transfer
//   Showcase  : "Upload stuck 47%" until File Transfer is done, then plays the SIT showcase video
//   Website   : "Error 503" until the Harness Game is done, then shows the booth website
// When a screen comes back it flashes once, so visitors notice what they fixed.
// Placed by Tools > Gameplay > Build Map Gameplay (newmap). The screen frame is a Map sprite; the display is drawn on top.
public class StoryScreen : MonoBehaviour
{
    public enum Kind { Booth, Showcase, Website }
    public Kind kind;
    public SpriteRenderer display;      // the coloured screen area
    public SpriteRenderer bar;          // progress / video bar
    public TextMeshPro text;
    public int baseOrder = 20;

    const string WIRE = "Wire Game", FILES = "Download/Upload Game", WEB = "Harness Game";
    static readonly string[] BoothLines = { "NYP OPEN HOUSE", "School of IT", "Welcome!", "Scan to play" };

    int state = -1;              // 0 offline, 1 on, 2 video, 3 stuck upload, 4 error 503, 5 website
    float flash;                 // > 0 while the "it's back!" flash plays
    SortingGroup group;
    Transform player;

    void Start()
    {
        group = GetComponent<SortingGroup>();
        var p = GameObject.FindWithTag("Player");
        if (p != null) player = p.transform;
    }

    static bool Done(string quest)
    {
        var qm = QuestManager.Instance;
        if (qm == null) return false;
        var q = qm.quests.Find(x => x.questName == quest);
        return q != null && q.completed;
    }

    int Want()
    {
        bool wired = Done(WIRE);
        switch (kind)
        {
            case Kind.Booth: return !wired ? 0 : Done(FILES) ? 2 : 1;
            // light up the showcase tv immediately once vpc firewall is finished
            case Kind.Showcase: return Done(FILES) ? 2 : (!wired ? 0 : 3);
            default: return Done(WEB) ? 5 : 4;
        }
    }

    void Update()
    {
        if (display == null || text == null) return;
        int want = Want();
        if (want != state)
        {
            bool fixedNow = state >= 0 && (want == 1 || want == 2 || want == 5);
            state = want;
            if (fixedNow) flash = 1f;
        }

        float t = Time.time + transform.position.x * 0.37f;   // so screens don't all blink in sync
        Color c; string s; float barFill = 0f;
        switch (state)
        {
            case 0:   // offline: static flicker
                bool on = Mathf.PerlinNoise(t * 7f, transform.position.y) > 0.45f;
                c = on ? new Color(0.35f, 0.05f, 0.08f) : new Color(0.08f, 0.08f, 0.1f);
                s = on ? "<color=#FF5A5A>OFFLINE</color>" : "";
                break;
            case 1:   // lit, cycling welcome text
                c = new Color(0.12f, 0.35f, 0.75f);
                s = BoothLines[(int)Mathf.Repeat(Mathf.FloorToInt(t / 2.2f), BoothLines.Length)];   // t can be negative
                break;
            case 2:   // online emerald showcase tv with progress bar
                c = new Color(0.10f, 0.48f, 0.28f);
                s = "<color=#7CFFBA>ONLINE</color>\n<size=68%>> SIT SHOWCASE</size>";
                barFill = Mathf.Repeat(t * 0.08f, 1f);
                break;
            case 3:   // upload stuck halfway
                c = new Color(0.15f, 0.15f, 0.2f);
                s = (Mathf.Repeat(t, 1.2f) < 0.8f ? "UPLOAD STUCK" : "") + "\n<size=70%>47%</size>";
                barFill = 0.47f;
                break;
            case 4:   // website down
                c = new Color(0.92f, 0.92f, 0.92f);
                s = "<color=#D02020>Error 503</color>";
                break;
            default:  // website back
                c = new Color(0.92f, 0.97f, 0.92f);
                s = "<color=#1A7A3A>nyp.edu.sg/sit\nONLINE</color>";
                break;
        }

        if (flash > 0f)
        {
            flash -= Time.deltaTime * 0.8f;
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(flash) * (Mathf.Repeat(flash * 6f, 1f) < 0.5f ? 1f : 0.4f));
        }
        display.color = c;
        if (text.text != s) text.text = s;
        if (bar != null)
        {
            bar.enabled = barFill > 0f;
            var ls = bar.transform.localScale; ls.x = Mathf.Max(0.001f, barFill * 1.3f); bar.transform.localScale = ls;
            var lp = bar.transform.localPosition; lp.x = -0.65f + ls.x / 2f; bar.transform.localPosition = lp;
        }
    }

    void LateUpdate()
    {
        // sort entire tv sorting group around player order 60 so text stays intact and tv draws in front when player is behind
        if (group == null) return;
        var playerSr = CharacterContactShadow.GetPlayerRenderer();
        if (playerSr == null) return;
        float playerFootY = playerSr.bounds.min.y;
        float tvBaseY = transform.position.y - 0.55f;
        float dy = playerFootY - tvBaseY;
        group.sortingOrder = Mathf.Clamp(60 + Mathf.RoundToInt(dy * 20f), 20, 120);
    }
}
