using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.U2D.Animation;

[RequireComponent(typeof(Animator), typeof(Rigidbody2D))]
public class AlexMovement : MonoBehaviour
{
    [SerializeField] private float speed = 3f;
    [SerializeField] private SpriteRenderer visualRenderer;
    [SerializeField] private float sneakSpeed = 1.4f;
    [SerializeField] private SpriteRenderer testTarget;
    [SerializeField] private float interactRange = 1.5f;

    private static readonly int IsMoving = Animator.StringToHash("IsMoving");
    private static readonly int IsSneaking = Animator.StringToHash("IsSneaking");
    private static readonly int Interact = Animator.StringToHash("Interact");

    private Animator animator;
    private Rigidbody2D body;
    private Vector2 desiredVelocity;
    private SpriteResolver spriteResolver;
    private Renderer[] hideRenderers;
    private bool[] priorVisibility;
    private Vector3 standingScale;

    public bool IsHiding { get; private set; }
    public bool IsHidden { get; private set; }
    public bool MovementLocked { get; private set; }
    public void SetMovementLocked(bool locked) { MovementLocked = locked; if (locked) { desiredVelocity = Vector2.zero; if(body != null) body.linearVelocity = Vector2.zero; animator.SetBool(IsMoving,false); animator.SetBool(IsSneaking,false); } }

    private static readonly string[] HideFrames = { "Sneak_0", "Sneak_1", "Sneak_2" };

    private void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        if (visualRenderer != null)
            spriteResolver = visualRenderer.GetComponent<SpriteResolver>();
        hideRenderers = GetComponentsInChildren<Renderer>(true);
        priorVisibility = new bool[hideRenderers.Length];
    }

    private void Update()
    {
        if (IsHiding || MovementLocked)
        {
            desiredVelocity = Vector2.zero;   // stay put while hiding (Rigidbody movement)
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
        desiredVelocity = (Vector2)direction * currentSpeed;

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
        body.linearVelocity = (MovementLocked || IsHiding) ? Vector2.zero : desiredVelocity;
    }

    private void OnDisable()
    {
        desiredVelocity = Vector2.zero;
        if (body != null) body.linearVelocity = Vector2.zero;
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
        if (!IsHiding)
            animator.SetTrigger(Interact);
    }

    public bool BeginHiding(Vector3 hidePosition)
    {
        if (IsHiding || !isActiveAndEnabled || spriteResolver == null)
            return false;

        IsHiding = true;
        animator.SetBool(IsMoving, false);
        animator.SetBool(IsSneaking, false);
        animator.ResetTrigger(Interact);
        animator.enabled = false;
        standingScale = visualRenderer.transform.localScale;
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
        int frame = Mathf.Min((int)(progress * HideFrames.Length), HideFrames.Length - 1);
        spriteResolver.SetCategoryAndLabel("Sneak", HideFrames[frame]);
        Vector3 scale = standingScale;
        scale.y *= Mathf.Lerp(1f, 0.82f, progress);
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

    public void EndHiding()
    {
        if (!IsHiding)
            return;

        SetHidden(false);
        IsHiding = false;
        visualRenderer.transform.localScale = standingScale;
        spriteResolver.SetCategoryAndLabel("Idle", "Idle_0");
        animator.enabled = true;
        animator.Play("Idle", 0, 0f);
    }
}
