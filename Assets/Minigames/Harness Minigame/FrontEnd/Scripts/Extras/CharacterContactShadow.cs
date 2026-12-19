using UnityEngine;
using UnityEngine.SceneManagement;

public class CharacterContactShadow : MonoBehaviour
{
    static bool managerCreated;
    static Sprite cachedShadowSprite;
    static SpriteRenderer cachedPlayerRenderer;

    bool isPlayer;
    SpriteRenderer parentRenderer;
    SpriteRenderer shadowRenderer;
    GameObject shadowObject;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (managerCreated) return;
        managerCreated = true;
        var host = new GameObject("[CharacterContactShadowBootstrap]");
        DontDestroyOnLoad(host);
        host.AddComponent<ShadowSceneInjector>();
    }

    class ShadowSceneInjector : MonoBehaviour
    {
        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
        void Start() => AttachAllInScene();
        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachAllInScene();
    }

    public static void AttachAllInScene()
    {
        // only run in scenes that have a main player character
        var player = GameObject.FindWithTag("Player");
        if (player == null) return;

        AttachToRoot(player);

        // attach shadows to all main scene npcs that have a body sprite or roamer
        foreach (var dt in FindObjectsByType<DialogueTrigger>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (dt == null) continue;
            if (dt.transform.Find("Body") != null || dt.GetComponent<NpcRoamer>() != null)
            {
                AttachToRoot(dt.gameObject);
            }
        }

        foreach (var roamer in FindObjectsByType<NpcRoamer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (roamer != null) AttachToRoot(roamer.gameObject);
        }

        // attach dynamic depth sorting and bigger shadows to standing floor props like tvs and stands
        foreach (var ss in FindObjectsByType<StoryScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (ss != null) PropDepthAndShadow.Attach(ss.gameObject);
        }
        foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (tr == null) continue;
            string n = tr.name;
            if (n.StartsWith("Story Screen") || n.StartsWith("Trophy -") || n.StartsWith("Palm ")
                || n.StartsWith("Course - C") || n.EndsWith(" plant") || n.EndsWith(" prop L") || n.EndsWith(" prop R"))
            {
                PropDepthAndShadow.Attach(tr.gameObject);
            }
        }
    }

    public static void AttachToRoot(GameObject root)
    {
        if (root == null) return;
        if (root.GetComponent<CharacterContactShadow>() != null) return;
        root.AddComponent<CharacterContactShadow>();
    }

    void Start()
    {
        isPlayer = CompareTag("Player");
        EnsureShadow();
        if (isPlayer && parentRenderer != null) cachedPlayerRenderer = parentRenderer;
    }

    void EnsureShadow()
    {
        if (shadowObject != null) return;

        // prefer the body child sprite renderer for npcs or fall back to root sprite
        Transform body = transform.Find("Body");
        if (body != null) parentRenderer = body.GetComponent<SpriteRenderer>();
        if (parentRenderer == null) parentRenderer = GetComponent<SpriteRenderer>();
        if (parentRenderer == null) parentRenderer = GetComponentInChildren<SpriteRenderer>();
        if (parentRenderer == null) return;

        if (cachedShadowSprite == null)
            cachedShadowSprite = Resources.Load<Sprite>("PixelHUD/pixel_char_shadow");
        if (cachedShadowSprite == null) return;

        // place the shadow under the parent sprite renderer so movement follows automatically
        shadowObject = new GameObject("ContactShadow");
        shadowObject.transform.SetParent(parentRenderer.transform, false);

        float footOffsetY = -0.75f;
        if (parentRenderer.sprite != null)
            footOffsetY = parentRenderer.sprite.bounds.min.y + 0.04f;

        shadowObject.transform.localPosition = new Vector3(0f, footOffsetY, 0f);
        shadowObject.transform.localRotation = Quaternion.identity;
        shadowObject.transform.localScale = new Vector3(0.76f, 0.56f, 1f);

        shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
        shadowRenderer.sprite = cachedShadowSprite;
        shadowRenderer.color = Color.white;
        if (parentRenderer.sharedMaterial != null)
            shadowRenderer.sharedMaterial = parentRenderer.sharedMaterial;

        SyncWithParent();
    }

    void LateUpdate()
    {
        if (shadowObject == null || parentRenderer == null) return;
        SyncWithParent();
    }

    void SyncWithParent()
    {
        // sort player and npcs by actual visual foot y so lower feet always draw in front
        if (cachedPlayerRenderer == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayerRenderer = p.GetComponentInChildren<SpriteRenderer>();
        }
        if (isPlayer)
        {
            parentRenderer.sortingOrder = 60;
        }
        else if (cachedPlayerRenderer != null)
        {
            float playerFootY = cachedPlayerRenderer.bounds.min.y;
            float npcFootY = parentRenderer.bounds.min.y;
            float dy = playerFootY - npcFootY;
            parentRenderer.sortingOrder = Mathf.Clamp(60 + Mathf.RoundToInt(dy * 20f), 20, 120);
        }

        // keep shadow right above floor tiles and below walls furniture and all characters
        shadowObject.layer = parentRenderer.gameObject.layer;
        shadowRenderer.sortingLayerID = parentRenderer.sortingLayerID;
        shadowRenderer.sortingOrder = 1;
        shadowRenderer.enabled = parentRenderer.enabled && parentRenderer.gameObject.activeInHierarchy;
    }

    public static Sprite GetShadowSprite()
    {
        if (cachedShadowSprite == null)
            cachedShadowSprite = Resources.Load<Sprite>("PixelHUD/pixel_char_shadow");
        return cachedShadowSprite;
    }

    public static SpriteRenderer GetPlayerRenderer()
    {
        if (cachedPlayerRenderer == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) cachedPlayerRenderer = p.GetComponentInChildren<SpriteRenderer>();
        }
        return cachedPlayerRenderer;
    }
}

// sorts standing floor props like tvs and stands in front or behind player and adds a larger shadow under them
public class PropDepthAndShadow : MonoBehaviour
{
    UnityEngine.Rendering.SortingGroup sortingGroup;
    SpriteRenderer[] propRenderers;
    int[] baseOffsets;
    GameObject shadowObject;
    SpriteRenderer shadowRenderer;
    float footOffsetFromTransform;

    public static void Attach(GameObject root)
    {
        if (root == null) return;
        if (root.GetComponent<CharacterContactShadow>() != null) return;
        if (root.GetComponent<PropDepthAndShadow>() != null) return;
        root.AddComponent<PropDepthAndShadow>();
    }

    void Start()
    {
        sortingGroup = GetComponent<UnityEngine.Rendering.SortingGroup>();

        var all = GetComponentsInChildren<SpriteRenderer>(true);
        var list = new System.Collections.Generic.List<SpriteRenderer>();
        for (int i = 0; i < all.Length; i++)
        {
            var r = all[i];
            if (r == null || r.sprite == null) continue;
            string n = r.gameObject.name;
            if (n == "ContactShadow" || n == "MinimapIcon" || n == "Backdrop" || n == "ExclamationMark") continue;
            list.Add(r);
        }
        if (list.Count == 0) { enabled = false; return; }

        propRenderers = list.ToArray();
        baseOffsets = new int[propRenderers.Length];
        int minOrder = int.MaxValue;
        Bounds combined = propRenderers[0].bounds;
        for (int i = 0; i < propRenderers.Length; i++)
        {
            if (propRenderers[i].sortingOrder < minOrder) minOrder = propRenderers[i].sortingOrder;
            combined.Encapsulate(propRenderers[i].bounds);
        }
        for (int i = 0; i < propRenderers.Length; i++)
            baseOffsets[i] = Mathf.Clamp(propRenderers[i].sortingOrder - minOrder, 0, 4);

        footOffsetFromTransform = combined.min.y - transform.position.y;

        Sprite shadowSpr = CharacterContactShadow.GetShadowSprite();
        if (shadowSpr != null)
        {
            shadowObject = new GameObject(gameObject.name + "_ContactShadow");
            // place shadow on parent when sorting group is used so shadow stays below tv and player
            Transform shadowParent = sortingGroup != null && transform.parent != null ? transform.parent : transform;
            shadowObject.transform.SetParent(shadowParent, false);
            shadowObject.transform.position = new Vector3(combined.center.x, combined.min.y + 0.06f, transform.position.z);
            float sx = Mathf.Clamp(combined.size.x * 0.85f, 1.05f, 2.35f);
            float sy = Mathf.Clamp(combined.size.x * 0.42f, 0.62f, 1.05f);
            shadowObject.transform.localScale = new Vector3(sx, sy, 1f);
            shadowRenderer = shadowObject.AddComponent<SpriteRenderer>();
            shadowRenderer.sprite = shadowSpr;
            shadowRenderer.color = new Color(1f, 1f, 1f, 0.92f);
            shadowRenderer.sortingLayerID = propRenderers[0].sortingLayerID;
            shadowRenderer.sortingOrder = 1;
            if (propRenderers[0].sharedMaterial != null)
                shadowRenderer.sharedMaterial = propRenderers[0].sharedMaterial;
        }

        SyncDepthAndShadow();
    }

    void OnDestroy()
    {
        if (shadowObject != null) Destroy(shadowObject);
    }

    void LateUpdate()
    {
        if (propRenderers == null || propRenderers.Length == 0) return;
        SyncDepthAndShadow();
    }

    void SyncDepthAndShadow()
    {
        var playerSr = CharacterContactShadow.GetPlayerRenderer();
        if (playerSr != null)
        {
            float playerFootY = playerSr.bounds.min.y;
            float propFootY = transform.position.y + footOffsetFromTransform;
            float dy = playerFootY - propFootY;
            int baseOrder = Mathf.Clamp(60 + Mathf.RoundToInt(dy * 20f), 18, 120);

            // when a sorting group is present sort only the group so child screen and text layers stay intact
            if (sortingGroup != null)
            {
                sortingGroup.sortingOrder = baseOrder;
            }
            else
            {
                for (int i = 0; i < propRenderers.Length; i++)
                {
                    if (propRenderers[i] != null)
                        propRenderers[i].sortingOrder = baseOrder + baseOffsets[i];
                }
            }
        }

        if (shadowObject != null && shadowRenderer != null && propRenderers[0] != null)
        {
            shadowObject.layer = propRenderers[0].gameObject.layer;
            shadowRenderer.sortingLayerID = propRenderers[0].sortingLayerID;
            shadowRenderer.sortingOrder = 1;
            shadowRenderer.enabled = propRenderers[0].enabled && propRenderers[0].gameObject.activeInHierarchy;
        }
    }
}
