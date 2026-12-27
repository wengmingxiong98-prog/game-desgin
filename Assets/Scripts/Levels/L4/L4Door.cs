using System.Collections.Generic;
using UnityEngine;

/// <summary>Both L4 door prefabs use the centre of the opening as their origin.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
[DefaultExecutionOrder(150)] // Handle E after other interactables have had a chance to claim it.
public sealed class L4Door : MonoBehaviour
{
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite closedSprite;
    [SerializeField] private Sprite openSprite;
    [SerializeField] private BoxCollider2D blocker;
    [SerializeField, Min(0.1f)] private float interactionDistance = 1.45f;
    [SerializeField] private bool isLocked;

    private readonly List<Collider2D> occupants = new(4);
    private PlayerMovement player;

    public bool IsOpen { get; private set; }
    public bool IsLocked => isLocked;

    private void Awake()
    {
        visual.sprite = closedSprite;
        blocker.enabled = true;
    }

    // Only the solid foot collider may claim the proximity trigger, not the tall visual trigger.
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.isTrigger || !other.TryGetComponent(out PlayerMovement movement) ||
            !movement.isActiveAndEnabled) return;
        player = movement;
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.isTrigger || player == null || other.transform != player.transform) return;
        player = null;
    }

    private void Update()
    {
        if (player == null || !player.isActiveAndEnabled || !SearchUIState.InteractPressed ||
            SearchUIState.IsInteractionUsedThisFrame || Time.timeScale <= 0f ||
            player.MovementLocked || player.IsHiding || player.IsStudying ||
            SearchUIState.InteractionBlocked || SearchUIState.HasOpenModal || !SearchUIState.Allows(this))
            return;

        Vector2 feet = RoomSlotSortingManager.CharacterFootPoint(player.transform);
        Vector2 delta = transform.InverseTransformPoint(feet);
        bool front = blocker.size.x > blocker.size.y;
        float across = front ? delta.x : delta.y;
        float depth = front ? delta.y : delta.x;
        if (Mathf.Abs(across) > Mathf.Max(blocker.size.x, blocker.size.y) * .5f ||
            Mathf.Abs(depth) > interactionDistance) return;

        SearchUIState.MarkInteractionUsed();
        if (TrySetOpen(!IsOpen)) player.PlayInteract();
    }

    public bool TrySetOpen(bool open)
    {
        if (IsOpen == open) return true;
        if (open ? isLocked : IsOccupied()) return false;

        IsOpen = open;
        blocker.enabled = !open;
        visual.sprite = open ? openSprite : closedSprite;
        DoorOpeningAudio.Play(transform.position);
        return true;
    }

    // A failed close must never leave an open door marked as locked.
    public bool TrySetLocked(bool locked)
    {
        if (locked && !TrySetOpen(false)) return false;
        isLocked = locked;
        return true;
    }

    private bool IsOccupied()
    {
        // The disabled blocker has no bounds. Check its footprint, ignoring room and UI triggers.
        Vector2 size = Vector2.Scale(blocker.size, transform.lossyScale);
        var filter = new ContactFilter2D { useTriggers = false };
        Physics2D.OverlapBox(transform.TransformPoint(blocker.offset), size,
            transform.eulerAngles.z, filter, occupants);
        foreach (var hit in occupants)
        {
            if (hit.attachedRigidbody != null && hit.attachedRigidbody.bodyType != RigidbodyType2D.Static)
                return true;
            if (hit.GetComponentInParent<PlayerMovement>() != null) return true;
        }
        return false;
    }
}