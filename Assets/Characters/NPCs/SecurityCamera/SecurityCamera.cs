using UnityEngine;
using UnityEngine.Events;

public sealed class SecurityCamera : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private Transform sweepPivot;
    [SerializeField] private Transform target;
    [SerializeField] private GameObject sockOverlay;

    [Header("Sweep")]
    [SerializeField, Range(0f, 180f)] private float sweepHalfAngle = 35f;
    [SerializeField, Min(0.1f)] private float sweepPeriod = 4f;

    [Header("Detection")]
    [SerializeField, Range(0f, 360f)] private float fieldOfView = 60f;
    [SerializeField, Min(0f)] private float viewDistance = 4f;
    [SerializeField] private LayerMask obstacleLayers;
    [SerializeField] private UnityEvent<bool> visibilityChanged = new UnityEvent<bool>();

    private const float BlindDuration = 30f;
    private Quaternion centerRotation;
    private float sweepTime;
    private float blindUntil;
    private PlayerMovement targetCharacter;

    public float BlindSecondsRemaining => Mathf.Max(0f, blindUntil - Time.time);
    public bool IsBlinded => BlindSecondsRemaining > 0f;
    public bool CanSeeTarget { get; private set; }

    private Transform Pivot => sweepPivot != null ? sweepPivot : transform;

    private void Awake()
    {
        centerRotation = Pivot.localRotation;
        if (target != null)
            targetCharacter = target.GetComponent<PlayerMovement>();
    }

    private void OnEnable()
    {
        UpdateSockOverlay();
    }

    private void OnDisable()
    {
        SetVisibility(false);
    }

    private void Update()
    {
        UpdateSockOverlay();
        if (IsBlinded)
            return;

        float period = Mathf.Max(0.1f, sweepPeriod);
        sweepTime = Mathf.Repeat(sweepTime + Time.deltaTime, period);
        float sweepAngle = Mathf.Sin(sweepTime / period * 2f * Mathf.PI) * sweepHalfAngle;
        Pivot.localRotation = centerRotation * Quaternion.AngleAxis(sweepAngle, Vector3.forward);
        SetVisibility(IsTargetInView());
    }

    public void SetTarget(Transform player)
    {
        target = player;
        targetCharacter = player != null ? player.GetComponent<PlayerMovement>() : null;
        SetVisibility(isActiveAndEnabled && !IsBlinded && IsTargetInView());
    }

    // Call after checking that the player can use a sock on this camera.
    // The inventory should consume the sock only when this returns true.
    public bool TryBlind()
    {
        if (!isActiveAndEnabled || IsBlinded)
            return false;

        blindUntil = Time.time + BlindDuration;
        UpdateSockOverlay();
        SetVisibility(false);
        return true;
    }

    private bool IsTargetInView()
    {
        if (target == null || !target.gameObject.activeInHierarchy ||
            (targetCharacter != null && targetCharacter.IsHidden))
            return false;

        Vector2 origin = Pivot.position;
        Vector2 offset = (Vector2)target.position - origin;
        float distance = offset.magnitude;
        if (!IsWithinSector(offset, Pivot.right, viewDistance, fieldOfView * 0.5f))
            return false;

        return distance <= Mathf.Epsilon ||
            Physics2D.Raycast(origin, offset / distance, distance, obstacleLayers).collider == null;
    }

    internal static bool IsWithinSector(Vector2 offset, Vector2 forward, float range, float halfAngle)
    {
        return offset.sqrMagnitude <= range * range && Vector2.Angle(forward, offset) <= halfAngle;
    }

    private void SetVisibility(bool visible)
    {
        if (CanSeeTarget == visible)
            return;

        CanSeeTarget = visible;
        visibilityChanged.Invoke(visible);
    }

    private void UpdateSockOverlay()
    {
        if (sockOverlay != null && sockOverlay.activeSelf != IsBlinded)
            sockOverlay.SetActive(IsBlinded);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 origin = Pivot.position;
        Vector3 forward = Pivot.right;
        float halfAngle = fieldOfView * 0.5f;
        Gizmos.color = CanSeeTarget ? Color.red : Color.yellow;

        const int segments = 24;
        Vector3 previous = origin + Quaternion.AngleAxis(-halfAngle, Vector3.forward) * forward * viewDistance;
        Gizmos.DrawLine(origin, previous);
        for (int segment = 1; segment <= segments; segment++)
        {
            float angle = Mathf.Lerp(-halfAngle, halfAngle, (float)segment / segments);
            Vector3 next = origin + Quaternion.AngleAxis(angle, Vector3.forward) * forward * viewDistance;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
        Gizmos.DrawLine(origin, previous);
    }
}

