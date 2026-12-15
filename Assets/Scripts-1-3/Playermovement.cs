using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [System.Serializable]
    private class DirectionSprites
    {
        public Sprite idle;
        public Sprite[] walkFrames = new Sprite[3];
    }

    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField, Min(1f)] private float walkFramesPerSecond = 8f;

    [SerializeField] private DirectionSprites down = new DirectionSprites();
    [SerializeField] private DirectionSprites left = new DirectionSprites();
    [SerializeField] private DirectionSprites right = new DirectionSprites();
    [SerializeField] private DirectionSprites up = new DirectionSprites();

    private Rigidbody2D rb;
    private Vector2 moveInput;
    private bool movementBlocked;

    private Vector2 previousPhysicsPosition;
    private bool movedLastPhysicsStep;

    private DirectionSprites facing;
    private bool wasWalking;
    private float walkTime;
    private bool cutsceneWalking;
    private Vector2 cutsceneDir;

    public bool IsMovementBlocked => movementBlocked;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        previousPhysicsPosition = rb.position;
        facing = down;
    }

    private void Update()
    {
        moveInput = Vector2.zero;
        Keyboard keyboard = Keyboard.current;

        bool dialogueLocked = DialogueManager.Instance != null && DialogueManager.Instance.IsDialogueRunning;
        if (movementBlocked || TypingGuard.IsTyping || dialogueLocked || PauseMenu.MapOpen || ScreenFader.IsTransitioning)
            return;

        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                moveInput.y += 1f;

            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                moveInput.y -= 1f;

            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                moveInput.x -= 1f;

            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                moveInput.x += 1f;
        }

        // phone joystick (demo build only, see MobileControls.cs)
        if (moveInput == Vector2.zero && MobileControls.Move.sqrMagnitude > 0.04f)
        {
            Vector2 m = MobileControls.Move;
            // snap to 8 directions so the walk animation picks a clear facing
            float a = Mathf.Round(Mathf.Atan2(m.y, m.x) / (Mathf.PI / 4f)) * (Mathf.PI / 4f);
            moveInput = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            if (Mathf.Abs(moveInput.x) < 0.01f) moveInput.x = 0f;
            if (Mathf.Abs(moveInput.y) < 0.01f) moveInput.y = 0f;
        }

        // keep diagonal movement at the same speed
        moveInput = moveInput.normalized;
    }

    private void FixedUpdate()
    {
        // check how far the player moved during the last physics step
        Vector2 movement = rb.position - previousPhysicsPosition;
        float minimumDistance = 0.01f * Time.fixedDeltaTime;
        movedLastPhysicsStep = movement.sqrMagnitude > minimumDistance * minimumDistance;
        previousPhysicsPosition = rb.position;

        rb.linearVelocity = moveInput * moveSpeed;
    }

    private void LateUpdate()
    {
        if (spriteRenderer == null)
            return;

        // drive directional walk sprites when moved automatically by a cutscene
        if (cutsceneWalking)
        {
            DirectionSprites cutFacing = PickDirection(cutsceneDir, facing);
            bool switched = cutFacing != facing;
            facing = cutFacing;
            if (!wasWalking || switched) walkTime = 0f;
            else walkTime += Time.unscaledDeltaTime;
            wasWalking = true;
            Sprite[] cutFrames = facing.walkFrames;
            if (cutFrames != null && cutFrames.Length > 0)
            {
                int fi = Mathf.FloorToInt(walkTime * walkFramesPerSecond) % cutFrames.Length;
                ShowSprite(cutFrames[fi] != null ? cutFrames[fi] : facing.idle);
            }
            else
            {
                ShowSprite(facing.idle);
            }
            return;
        }

        bool hasMoveInput = moveInput != Vector2.zero;
        DirectionSprites nextFacing = PickDirection(moveInput, facing);

        bool changedDirection = nextFacing != facing;
        facing = nextFacing;

        // show idle when a wall stops the player
        if (!hasMoveInput || !movedLastPhysicsStep)
        {
            wasWalking = false;
            ShowSprite(facing.idle);
            return;
        }

        if (!wasWalking || changedDirection)
            walkTime = 0f;
        else
            walkTime += Time.deltaTime;

        wasWalking = true;
        Sprite[] frames = facing.walkFrames;

        if (frames == null || frames.Length == 0)
        {
            ShowSprite(facing.idle);
            return;
        }

        int frameIndex = Mathf.FloorToInt(walkTime * walkFramesPerSecond) % frames.Length;
        ShowSprite(frames[frameIndex] != null ? frames[frameIndex] : facing.idle);
    }

    private void ShowSprite(Sprite sprite)
    {
        if (sprite != null && spriteRenderer.sprite != sprite)
            spriteRenderer.sprite = sprite;
    }

    private DirectionSprites PickDirection(Vector2 dir, DirectionSprites fallback)
    {
        if (Mathf.Abs(dir.x) >= Mathf.Abs(dir.y) && Mathf.Abs(dir.x) > 0.01f)
            return dir.x > 0f ? right : left;
        if (Mathf.Abs(dir.y) > 0.01f)
            return dir.y > 0f ? up : down;
        return fallback;
    }

    public void SetCutsceneWalk(Vector2 dir)
    {
        cutsceneWalking = true;
        cutsceneDir = dir;
        facing = PickDirection(dir, facing);
    }

    public void SetCutsceneFacing(Vector2 dir)
    {
        cutsceneWalking = false;
        facing = PickDirection(dir, facing);
        if (spriteRenderer != null) ShowSprite(facing.idle);
    }

    public void ClearCutsceneWalk()
    {
        cutsceneWalking = false;
        wasWalking = false;
        if (spriteRenderer != null) ShowSprite(facing.idle);
    }

    public void SetMovementBlocked(bool blocked)
    {
        movementBlocked = blocked;
        moveInput = Vector2.zero;
        movedLastPhysicsStep = false;

        if (rb == null)
            rb = GetComponent<Rigidbody2D>();

        rb.linearVelocity = Vector2.zero;
        previousPhysicsPosition = rb.position;
    }
}