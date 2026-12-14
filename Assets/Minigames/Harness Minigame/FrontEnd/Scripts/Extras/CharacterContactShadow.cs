using UnityEngine;
using UnityEngine.SceneManagement;

public class CharacterContactShadow : MonoBehaviour
{
    static bool managerCreated;
    static Sprite cachedShadowSprite;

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
    }

    public static void AttachToRoot(GameObject root)
    {
        if (root == null) return;
        if (root.GetComponent<CharacterContactShadow>() != null) return;
        root.AddComponent<CharacterContactShadow>();
    }

    void Start()
    {
        EnsureShadow();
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
        shadowObject.transform.localScale = new Vector3(0.92f, 0.72f, 1f);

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
        // mirror the parent layer and sorting so room hiding hides the shadow cleanly
        shadowObject.layer = parentRenderer.gameObject.layer;
        shadowRenderer.sortingLayerID = parentRenderer.sortingLayerID;
        shadowRenderer.sortingOrder = parentRenderer.sortingOrder - 1;
        shadowRenderer.enabled = parentRenderer.enabled && parentRenderer.gameObject.activeInHierarchy;
    }
}
