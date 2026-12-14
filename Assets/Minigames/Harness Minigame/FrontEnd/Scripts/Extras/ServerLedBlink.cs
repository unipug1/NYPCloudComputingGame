using UnityEngine;

public class ServerLedBlink : MonoBehaviour
{
    public Sprite frame0;
    public Sprite frame1;
    public float blinkInterval = 0.55f;

    SpriteRenderer sr;
    float phaseOffset;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        // keep blinking server leds above server racks and below walking characters
        if (sr != null) sr.sortingOrder = 5;
        if (frame0 == null) frame0 = Resources.Load<Sprite>("PixelProps/prop_server_led_0");
        if (frame1 == null) frame1 = Resources.Load<Sprite>("PixelProps/prop_server_led_1");
        phaseOffset = Mathf.Abs(transform.position.x * 0.37f + transform.position.y * 0.23f);
    }

    void Update()
    {
        if (sr == null || frame0 == null || frame1 == null) return;
        int idx = Mathf.FloorToInt((Time.time + phaseOffset) / Mathf.Max(0.1f, blinkInterval)) % 2;
        Sprite next = idx == 0 ? frame0 : frame1;
        if (sr.sprite != next) sr.sprite = next;
    }
}
