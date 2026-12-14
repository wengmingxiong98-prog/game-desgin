using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Wardrobe hide spot:
/// E once -> doors open, player is pulled to HidePoint, doors close, player stays hidden.
/// E again -> doors open, player walks back out (hide pose reversed), doors close.
/// Attach to HidingSpot_Wardrobe. The player must have AlexMovement + SpriteResolver + Animator.
/// </summary>
public sealed class Wardrobe : MonoBehaviour
{
    [Header("Visual")]
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;

    [Header("Anchors")]
    [SerializeField] private Transform interactPoint;
    [SerializeField] private Transform hidePoint;

    [Header("Motion")]
    [SerializeField, Min(0.05f)] private float motionDuration = 0.36f;
    [SerializeField, Min(0f)] private float doorOpenDelay = 0.16f;
    [SerializeField, Min(0.1f)] private float interactRadius = 1.6f;

    public bool IsOpen { get; private set; }
    public bool IsOccupied => occupant != null;
    public bool IsBusy => busy;
    public Vector3 InteractionPosition => interactPoint != null ? interactPoint.position : transform.position;
    public AlexMovement NearbyPlayer { get; private set; }

    public string Prompt
    {
        get
        {
            if (IsBusy) return null;
            if (IsOccupied) return "F  离开衣柜";
            if (NearbyPlayer != null) return "F  躲进衣柜";
            return null;
        }
    }

    private AlexMovement occupant;
    private Vector3 outsidePosition;
    private bool busy;
    private Collider2D[] solidColliders;

    private void Awake()
    {
        if (interactRadius <= 0.01f) interactRadius = 1.6f;
        if (doorOpenDelay < 0f) doorOpenDelay = 0f;

        var colliders = GetComponents<Collider2D>();
        var solids = new List<Collider2D>();
        for (int i = 0; i < colliders.Length; i++)
            if (!colliders[i].isTrigger)
                solids.Add(colliders[i]);
        solidColliders = solids.ToArray();

        SetOpen(false);
    }

    private void Update()
    {
        if (L1ContainerUI.IsOpen || L1LevelCompletePanel.Completed)
            return;

        if (busy)
        {
            NearbyPlayer = occupant;
            return;
        }

        NearbyPlayer = FindNearbyPlayer();

        var keyboard = Keyboard.current;
        if (keyboard == null || NearbyPlayer == null)
            return;

        if (keyboard.fKey.wasPressedThisFrame)
            TryInteract(NearbyPlayer);
    }

    /// <summary>Can be called by a central interaction demo as well as by this component's Update.</summary>
    public bool TryInteract(AlexMovement player)
    {
        if (!isActiveAndEnabled || player == null || busy)
            return false;

        if (IsOccupied)
        {
            if (occupant != player)
                return false;

            StartCoroutine(ExitSequence());
            return true;
        }

        if (player.IsHiding)
            return false;

        if (!IsPlayerInRange(player))
            return false;

        StartCoroutine(EnterSequence(player));
        return true;
    }

    /// <summary>Debug helper: open/close doors when nobody is inside.</summary>
    public bool TryToggleDoors()
    {
        if (!isActiveAndEnabled || IsOccupied || busy)
            return false;

        SetOpen(!IsOpen);
        return true;
    }

    public bool IsPlayerInRange(AlexMovement player)
    {
        if (player == null || !player.isActiveAndEnabled)
            return false;

        if (occupant == player)
            return true;

        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;
        Vector2 playerPoint = player.transform.position;

        // Prefer the player's collider so the wardrobe's interaction area is a real overlap test.
        Collider2D[] hits = Physics2D.OverlapCircleAll(point, interactRadius);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            var found = hits[i].GetComponentInParent<AlexMovement>();
            if (found == player)
                return true;
        }

        // Fallback: the collider can be disabled while a character is hidden/selected.
        return Vector2.Distance(point, playerPoint) <= interactRadius;
    }

    private AlexMovement FindNearbyPlayer()
    {
        if (occupant != null)
            return occupant;

        Vector2 point = interactPoint != null ? interactPoint.position : transform.position;
        Collider2D[] hits = Physics2D.OverlapCircleAll(point, interactRadius);
        AlexMovement best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            var player = hits[i].GetComponentInParent<AlexMovement>();
            if (player == null || !player.isActiveAndEnabled || player.IsHiding)
                continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        if (best != null)
            return best;

        // Fallback for scenes where the player collider is a trigger and the query misses it.
        var players = Object.FindObjectsByType<AlexMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < players.Length; i++)
        {
            var player = players[i];
            if (player == null || !player.isActiveAndEnabled || player.IsHiding)
                continue;

            float distance = Vector2.SqrMagnitude((Vector2)player.transform.position - point);
            if (distance <= interactRadius * interactRadius && distance < bestDistance)
            {
                bestDistance = distance;
                best = player;
            }
        }

        return best;
    }

    private IEnumerator EnterSequence(AlexMovement player)
    {
        busy = true;
        occupant = player;
        outsidePosition = player.transform.position;
        player.SetMovementLocked(true);

        SetOpen(true);
        SetSolid(false);
        player.PlayInteract();

        if (doorOpenDelay > 0f)
            yield return new WaitForSeconds(doorOpenDelay);

        if (!player.BeginHiding(hidePoint != null ? hidePoint.position : transform.position))
        {
            occupant = null;
            busy = false;
            player.SetMovementLocked(false);
            SetOpen(false);
            SetSolid(true);
            yield break;
        }

        yield return MoveOccupant(true);

        if (occupant != null)
            occupant.SetHidden(true);

        SetOpen(false);
        busy = false;
    }

    private IEnumerator ExitSequence()
    {
        busy = true;
        SetOpen(true);
        SetSolid(false);

        if (occupant != null)
            occupant.SetHidden(false);

        if (doorOpenDelay > 0f)
            yield return new WaitForSeconds(doorOpenDelay);

        yield return MoveOccupant(false);

        ReleaseOccupant();
        SetOpen(false);
        SetSolid(true);
        busy = false;
    }

    private IEnumerator MoveOccupant(bool entering)
    {
        float elapsed = 0f;
        while (occupant != null && elapsed < motionDuration)
        {
            float fraction = Mathf.Clamp01(elapsed / motionDuration);
            ApplyPose(entering ? fraction : 1f - fraction);
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (occupant != null)
            ApplyPose(entering ? 1f : 0f);
    }

    private void ApplyPose(float progress)
    {
        if (occupant == null)
            return;

        float eased = Mathf.SmoothStep(0f, 1f, progress);
        Vector3 target = hidePoint != null ? hidePoint.position : transform.position;
        occupant.transform.position = Vector3.Lerp(outsidePosition, target, eased);
        occupant.SetHidePose(progress);
    }

    private void SetOpen(bool open)
    {
        IsOpen = open;
        if (visual != null)
            visual.sprite = open ? openSprite : closedSprite;
    }

    private void SetSolid(bool enabled)
    {
        if (solidColliders == null) return;
        for (int i = 0; i < solidColliders.Length; i++)
            if (solidColliders[i] != null)
                solidColliders[i].enabled = enabled;
    }

    private void ReleaseOccupant()
    {
        if (occupant != null)
        {
            occupant.transform.position = outsidePosition;
            occupant.EndHiding();
        }
        occupant = null;
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        busy = false;
        ReleaseOccupant();
        SetOpen(false);
        SetSolid(true);
        NearbyPlayer = null;
    }

    private void OnGUI()
    {
        if (L1ContainerUI.IsOpen || L1LevelCompletePanel.Completed)
            return;

        string text = Prompt;
        if (string.IsNullOrEmpty(text))
            return;

        const float width = 230f;
        const float height = 30f;
        var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 144f, width, height);
        GUI.Box(rect, text);
    }
}
