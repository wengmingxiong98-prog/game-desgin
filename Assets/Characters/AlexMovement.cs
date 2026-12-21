using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D.Animation;

[RequireComponent(typeof(Animator))]
public class AlexMovement : MonoBehaviour
{
    private const float StandardSpeed = 3.3f, AgileSpeed = 3.7f;
    [SerializeField] private float speed = StandardSpeed;
    public void ApplyCharacterSpeed(bool isMia) => speed = isMia ? AgileSpeed : StandardSpeed;
    [SerializeField] private SpriteRenderer visualRenderer;
    [SerializeField] private float sneakSpeed = 1.4f;
    [SerializeField] private SpriteRenderer testTarget;
    [SerializeField] private float interactRange = 1.5f;

    [Header("Hide Pose")]
    [Tooltip("Visual scale multiplier when fully tucked inside the wardrobe.")]
    [SerializeField] private Vector2 hidePoseScale = new Vector2(0.66f, 0.62f);

    [Header("Solid Obstacles")]
    [SerializeField] private Vector2 blockCheckSize = new Vector2(0.8f, 0.45f);
    [SerializeField] private Vector2 blockCheckOffset = Vector2.zero;

    private static readonly int IsMoving = Animator.StringToHash("IsMoving");
    private static readonly int IsSneaking = Animator.StringToHash("IsSneaking");
    private static readonly int Interact = Animator.StringToHash("Interact");

    private static readonly int StudyRequested = Animator.StringToHash("IsStudying");
    private Animator animator;
    private SpriteResolver spriteResolver;
    private Rigidbody2D body;
    private bool bodyWasSimulated;
    private Renderer[] hideRenderers;
    private bool[] priorVisibility;
    private Vector3 standingScale;

    public bool IsHiding { get; private set; }
    public bool IsHidden { get; private set; }
    public bool IsStudying { get; private set; }
    public bool MovementLocked { get; private set; }

    /// <summary>
    /// Physics movement (Level 2): the player is moved by Rigidbody2D velocity so edge colliders, stacked-floor
    /// collision filtering and doorway steering work. Off by default: other levels keep the transform movement
    /// with the overlap-box block check below.
    /// </summary>
    public bool UsePhysicsMovement { get; set; }
    private Vector2 desiredVelocity;

    private static readonly string[] HideFrames = { "Sneak_0", "Sneak_1", "Sneak_2" };

    private void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        if (visualRenderer != null)
            spriteResolver = visualRenderer.GetComponent<SpriteResolver>();
        hideRenderers = GetComponentsInChildren<Renderer>(true);
        priorVisibility = new bool[hideRenderers.Length];
    }

    private void Update()
    {
        if (IsHiding || MovementLocked)
        {
            desiredVelocity = Vector2.zero;
            return;
        }

        if (Time.timeScale <= 0f || SearchUIState.InteractionBlocked)
        {
            desiredVelocity = Vector2.zero;
            animator.SetBool(IsMoving, false);
            animator.SetBool(IsSneaking, false);
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null)
        {
            desiredVelocity = Vector2.zero;
            animator.SetBool(IsMoving, false);
            animator.SetBool(IsSneaking, false);
            return;
        }

        float x = (keyboard.dKey.isPressed ? 1f : 0f)
                - (keyboard.aKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed ? 1f : 0f)
                - (keyboard.sKey.isPressed ? 1f : 0f);

        Vector3 direction = new Vector3(x, y, 0f).normalized;
        bool moving = direction.sqrMagnitude > 0f;
        bool sneaking = moving &&
            (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);

        float currentSpeed = sneaking ? sneakSpeed : speed;
        if (UsePhysicsMovement && body != null)
        {
            desiredVelocity = (Vector2)direction * currentSpeed;
        }
        else
        {
            Vector3 nextPosition = transform.position + direction * currentSpeed * Time.deltaTime;
            if (!IsBlocked(nextPosition))
                transform.position = nextPosition;
        }

        animator.SetBool(IsMoving, moving);
        animator.SetBool(IsSneaking, sneaking);

        if (visualRenderer != null && x != 0f)
        {
            visualRenderer.flipX = x > 0f;
        }

        if (keyboard.eKey.wasPressedThisFrame)
        {
            TryInteract();
        }
    }

    private void FixedUpdate()
    {
        if (!UsePhysicsMovement || body == null || !body.simulated) return;
        body.linearVelocity = (MovementLocked || IsHiding) ? Vector2.zero : desiredVelocity;
    }

    private void OnDisable()
    {
        desiredVelocity = Vector2.zero;
        if (UsePhysicsMovement && body != null) body.linearVelocity = Vector2.zero;
    }

    /// <summary>Called by a level that adds a Rigidbody2D at runtime after Awake.</summary>
    public void RefreshBody() => body = GetComponent<Rigidbody2D>();

    private void TryInteract()
    {
        if (testTarget == null ||
            animator.GetCurrentAnimatorStateInfo(0).IsName("Interact"))
        {
            return;
        }

        Vector2 offset = testTarget.transform.position - transform.position;
        if (offset.sqrMagnitude > interactRange * interactRange)
        {
            return;
        }

        PlayInteract();
        testTarget.color = testTarget.color == Color.green ? Color.white : Color.green;
    }

    public void PlayInteract()
    {
        if (!IsHiding && !IsStudying)
            animator.SetTrigger(Interact);
    }

    /// <summary>Locks movement during a multi-step interaction without disabling this component.</summary>
    public void SetMovementLocked(bool locked)
    {
        MovementLocked = locked;
        if (locked)
        {
            desiredVelocity = Vector2.zero;
            if (UsePhysicsMovement && body != null) body.linearVelocity = Vector2.zero;
            animator.SetBool(IsMoving, false);
            animator.SetBool(IsSneaking, false);
        }
    }

    // The desk owns Q input, interruption and completion. The animator owns enter/loop/exit.
    public void SetStudyState(bool studying)
    {
        if (IsStudying == studying) return;
        if (studying && (!isActiveAndEnabled || IsHiding)) return;
        IsStudying = studying;
        SetMovementLocked(studying);
        if (studying) animator.ResetTrigger(Interact);
        animator.SetBool(StudyRequested, studying);
    }

    public bool BeginHiding(Vector3 hidePosition)
    {
        if (IsHiding || IsStudying || !isActiveAndEnabled || spriteResolver == null)
            return false;

        IsHiding = true;
        animator.SetBool(IsMoving, false);
        animator.SetBool(IsSneaking, false);
        animator.ResetTrigger(Interact);
        animator.enabled = false;
        standingScale = visualRenderer.transform.localScale;
        if (body != null)
        {
            bodyWasSimulated = body.simulated;
            body.simulated = false;
        }
        float x = hidePosition.x - transform.position.x;
        if (Mathf.Abs(x) > 0.01f)
            visualRenderer.flipX = x > 0f;
        for (int i = 0; i < hideRenderers.Length; i++)
            priorVisibility[i] = hideRenderers[i].forceRenderingOff;
        return true;
    }

    public void SetHidePose(float progress)
    {
        if (!IsHiding)
            return;

        progress = Mathf.Clamp01(progress);
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        int frame = Mathf.Min((int)(eased * HideFrames.Length), HideFrames.Length - 1);
        spriteResolver.SetCategoryAndLabel("Sneak", HideFrames[frame]);
        Vector3 scale = standingScale;
        scale.x *= Mathf.Lerp(1f, hidePoseScale.x, eased);
        scale.y *= Mathf.Lerp(1f, hidePoseScale.y, eased);
        visualRenderer.transform.localScale = scale;
    }

    public void SetHidden(bool hidden)
    {
        if (!IsHiding)
            return;

        IsHidden = hidden;
        for (int i = 0; i < hideRenderers.Length; i++)
            hideRenderers[i].forceRenderingOff = hidden || priorVisibility[i];
    }

    private bool IsBlocked(Vector3 candidatePosition)
    {
        Vector2 center = (Vector2)candidatePosition + blockCheckOffset;
        Collider2D[] hits = Physics2D.OverlapBoxAll(center, blockCheckSize, 0f);
        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null || hit.isTrigger)
                continue;
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
                continue;
            return true;
        }
        return false;
    }

    public void EndHiding()
    {
        if (!IsHiding)
            return;

        SetHidden(false);
        IsHiding = false;
        MovementLocked = false;
        visualRenderer.transform.localScale = standingScale;
        if (body != null)
            body.simulated = bodyWasSimulated;
        spriteResolver.SetCategoryAndLabel("Idle", "Idle_0");
        animator.enabled = true;
        animator.Play("Idle", 0, 0f);
    }
}
