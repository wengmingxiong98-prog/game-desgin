using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D.Animation;

[RequireComponent(typeof(Animator))]
public class AlexMovement : MonoBehaviour
{
    [SerializeField] private float speed = 3f;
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
    public bool IsStudying => animator != null && animator.enabled &&
        (animator.GetBool(StudyRequested) || animator.GetCurrentAnimatorStateInfo(0).IsTag("Study"));
    public bool MovementLocked { get; private set; }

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
            return;

        var keyboard = Keyboard.current;
        if (keyboard == null)
        {
            animator.SetBool(IsMoving, false);
            animator.SetBool(IsSneaking, false);
            return;
        }

        // Keep the character in place while the StudyExit animation is finishing.
        if (IsStudying)
        {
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
        Vector3 nextPosition = transform.position + direction * currentSpeed * Time.deltaTime;
        if (!IsBlocked(nextPosition))
            transform.position = nextPosition;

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
            animator.SetBool(IsMoving, false);
            animator.SetBool(IsSneaking, false);
        }
    }

    /// <summary>Starts the real Study animation state (StudyEnter -> Study).</summary>
    public bool BeginStudy()
    {
        if (IsHiding || IsStudying || animator == null || !animator.isActiveAndEnabled ||
            animator.GetCurrentAnimatorStateInfo(0).IsName("Interact"))
            return false;

        SetMovementLocked(true);
        animator.SetBool(IsMoving, false);
        animator.SetBool(IsSneaking, false);
        animator.ResetTrigger(Interact);
        animator.SetBool(StudyRequested, true);
        return true;
    }

    /// <summary>Requests StudyExit and releases the movement lock.</summary>
    public void EndStudy()
    {
        if (animator != null && animator.enabled)
            animator.SetBool(StudyRequested, false);
        MovementLocked = false;
    }

    /// <summary>
    /// Shared study state switch used by L1GoodStudentEnding. Uses the character's Study
    /// animation states (StudyEnter / Study / StudyExit) from the Animator Controller.
    /// </summary>
    public bool SetStudyState(bool studying)
    {
        if (studying)
            return BeginStudy();

        if (IsStudying || (animator != null && animator.enabled && animator.GetBool(StudyRequested)))
        {
            EndStudy();
            return true;
        }
        return false;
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
