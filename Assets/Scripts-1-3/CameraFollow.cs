using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.15f;
    [SerializeField] private BoxCollider2D areaBounds;

    private Camera followCamera;
    private Vector3 followVelocity;

    private bool cutsceneOverrideActive;
    private bool cutsceneBypassClamp;
    private Vector3 cutsceneBasePos;
    private Vector2 shakeOffset;
    private bool returningFromCutscene;
    private Vector3 returnStartPos;
    private float returnStartSize;
    private float returnElapsed;
    private float returnDuration;

    public float DefaultOrthoSize { get; private set; }
    public bool IsCutsceneControlled => cutsceneOverrideActive || returningFromCutscene;

    private void Awake()
    {
        followCamera = GetComponent<Camera>();
        DefaultOrthoSize = followCamera != null ? followCamera.orthographicSize : 6f;
        cutsceneBasePos = transform.position;
    }

    private void LateUpdate()
    {
        if (cutsceneOverrideActive)
        {
            // apply linear cutscene position plus any active shake offset
            Vector3 pos = cutsceneBypassClamp ? cutsceneBasePos : ClampToArea(cutsceneBasePos);
            pos.x += shakeOffset.x;
            pos.y += shakeOffset.y;
            pos.z = transform.position.z;
            transform.position = pos;
            return;
        }

        if (returningFromCutscene)
        {
            // linearly glide back to player follow without bouncy overshoot
            returnElapsed += Time.unscaledDeltaTime;
            float t = returnDuration > 0.001f ? Mathf.Clamp01(returnElapsed / returnDuration) : 1f;
            Vector3 goal = target != null ? ClampToArea(GetTargetPosition()) : returnStartPos;
            Vector3 nextPos = Vector3.Lerp(returnStartPos, goal, t);
            nextPos.x += shakeOffset.x;
            nextPos.y += shakeOffset.y;
            nextPos.z = transform.position.z;
            transform.position = nextPos;

            if (followCamera != null)
                followCamera.orthographicSize = Mathf.Lerp(returnStartSize, DefaultOrthoSize, t);

            if (t >= 1f)
            {
                returningFromCutscene = false;
                followVelocity = Vector3.zero;
                shakeOffset = Vector2.zero;
                if (followCamera != null) followCamera.orthographicSize = DefaultOrthoSize;
            }
            return;
        }

        if (target == null)
            return;

        Vector3 destination = ClampToArea(GetTargetPosition());

        Vector3 nextPosition = Vector3.SmoothDamp(
            transform.position,
            destination,
            ref followVelocity,
            smoothTime
        );

        // keep the view inside the area while the camera follows
        Vector3 clamped = ClampToArea(nextPosition);
        clamped.x += shakeOffset.x;
        clamped.y += shakeOffset.y;
        transform.position = clamped;
    }

    public void BeginCutsceneOverride(bool bypassAreaClamp = true)
    {
        cutsceneOverrideActive = true;
        returningFromCutscene = false;
        cutsceneBypassClamp = bypassAreaClamp;
        cutsceneBasePos = transform.position;
        followVelocity = Vector3.zero;
    }

    public void SetCutscenePosition(Vector3 worldPos)
    {
        cutsceneBasePos = new Vector3(worldPos.x, worldPos.y, transform.position.z);
    }

    public void SetCutsceneZoom(float orthoSize)
    {
        if (followCamera != null && orthoSize > 0.5f)
            followCamera.orthographicSize = orthoSize;
    }

    public void SetShakeOffset(Vector2 offset)
    {
        shakeOffset = offset;
    }

    public void EndCutsceneOverride(float smoothReturnDuration = 0.45f)
    {
        if (!cutsceneOverrideActive && !returningFromCutscene)
        {
            shakeOffset = Vector2.zero;
            if (followCamera != null) followCamera.orthographicSize = DefaultOrthoSize;
            return;
        }

        cutsceneOverrideActive = false;
        shakeOffset = Vector2.zero;
        followVelocity = Vector3.zero;

        if (smoothReturnDuration <= 0.01f || target == null)
        {
            returningFromCutscene = false;
            if (followCamera != null) followCamera.orthographicSize = DefaultOrthoSize;
            if (target != null) transform.position = ClampToArea(GetTargetPosition());
            return;
        }

        returningFromCutscene = true;
        returnStartPos = transform.position;
        returnStartSize = followCamera != null ? followCamera.orthographicSize : DefaultOrthoSize;
        returnElapsed = 0f;
        returnDuration = smoothReturnDuration;
    }

    public void SwitchArea(BoxCollider2D newAreaBounds)
    {
        areaBounds = newAreaBounds;
        followVelocity = Vector3.zero;

        if (cutsceneOverrideActive) return;

        // snap to the new area after the player teleports
        if (target != null)
            transform.position = ClampToArea(GetTargetPosition());
    }

    private Vector3 GetTargetPosition()
    {
        return new Vector3(
            target.position.x,
            target.position.y,
            transform.position.z
        );
    }

    private Vector3 ClampToArea(Vector3 position)
    {
        if (areaBounds == null || followCamera == null)
            return position;

        Bounds bounds = areaBounds.bounds;
        float halfHeight = followCamera.orthographicSize;
        float halfWidth = halfHeight * followCamera.aspect;

        position.x = ClampAxis(position.x, bounds.min.x, bounds.max.x, halfWidth);
        position.y = ClampAxis(position.y, bounds.min.y, bounds.max.y, halfHeight);

        return position;
    }

    private float ClampAxis(float position, float min, float max, float halfViewSize)
    {
        float minCenter = min + halfViewSize;
        float maxCenter = max - halfViewSize;

        // center the view when the area is smaller than the camera
        if (minCenter > maxCenter)
            return (min + max) * 0.5f;

        return Mathf.Clamp(position, minCenter, maxCenter);
    }
}
