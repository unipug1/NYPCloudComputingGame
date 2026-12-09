using UnityEngine;

// Info point you can drop anywhere on the map (prefab: Assets/OpenHouse/Prefabs/InfoPoint.prefab).
// Walk up + press E -> a card with more detail. Pick one of the NYP SIT courses, or "Custom" and type your own text.
// The floating icon is just a placeholder - swap the sprite on the "Icon" child for your own.
public class InfoPoint : MonoBehaviour
{
    public enum Topic { Custom = -1, AppliedAIAndAnalytics = 0, BusinessAndFinancialTechnology = 1, Computing = 2, CybersecurityAndDigitalForensics = 3, CommonICTProgramme = 4 }

    public Topic topic = Topic.Computing;

    [Header("Only used when Topic = Custom")]
    public string customTitle = "Title";
    [TextArea(4, 10)] public string customText = "More information...";
    public Color customColor = new Color32(245, 192, 74, 255);

    [Header("Optional")]
    public Sprite image;                 // logo / picture shown on the card
    public Transform icon;               // floating indicator (bobs up and down)
    public float bobHeight = 0.15f, bobSpeed = 2.5f;

    Vector3 iconBase;

    public string Title
    {
        get
        {
            if (topic == Topic.Custom) return customTitle;
            var c = OHContent.Courses[(int)topic];
            return "Diploma in " + c.name + " (" + c.code + ")";
        }
    }

    void Start() { if (icon != null) iconBase = icon.localPosition; }

    void Update()
    {
        if (icon != null) icon.localPosition = iconBase + Vector3.up * Mathf.Sin(Time.time * bobSpeed) * bobHeight;
    }

    // Interactable -> On Interact
    public void Open()
    {
        if (OHPopup.IsOpen) return;
        if (topic == Topic.Custom) { OHPopup.Show(customTitle, customText, image, 0f, 0f, "Close", null, customColor); return; }
        var c = OHContent.Courses[(int)topic];
        string body = !string.IsNullOrEmpty(c.more) ? c.more : c.details + "\n\n";
        OHPopup.ShowScroll(Title, c.blurb, body + "<color=#AEB8DA>Find out more at nyp.edu.sg or ask our student helpers!</color>",
            image, 0f, "Close", null, c.color);
    }

#if UNITY_EDITOR
    // keep the "E" prompt in step with the topic
    void OnValidate()
    {
        var it = GetComponent<Interactable>();
        if (it == null) return;
        var so = new UnityEditor.SerializedObject(it);
        var p = so.FindProperty("prompt");
        string want = topic == Topic.Custom ? "Read: " + customTitle : "About " + OHContent.Courses[(int)topic].name;
        if (p != null && p.stringValue != want) { p.stringValue = want; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
#endif
}
