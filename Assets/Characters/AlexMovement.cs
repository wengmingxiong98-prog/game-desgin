using UnityEngine;
using UnityEngine.InputSystem;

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

    private void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.constraints |= RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void Update()
    {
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
        body.linearVelocity = desiredVelocity;
    }

    private void OnDisable()
    {
        desiredVelocity = Vector2.zero;
        if (body != null) body.linearVelocity = Vector2.zero;
    }

    private void TryInteract()
    {
        if (testTarget == null ||
            animator.GetCurrentAnimatorStateInfo(0).IsName("Alex_Interact"))
        {
            return;
        }

        Vector2 offset = testTarget.transform.position - transform.position;
        if (offset.sqrMagnitude > interactRange * interactRange)
        {
            return;
        }

        animator.SetTrigger(Interact);
        testTarget.color = testTarget.color == Color.green ? Color.white : Color.green;
    }
}