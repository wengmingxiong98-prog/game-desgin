using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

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
        if (TryGetComponent(out L4DepthSort depth)) depth.SetOpenLeaf(open ? visual : null, open ? OpenLeafBias() : 0f);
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

    // An open leaf swings into the room. Sort it just in front of the furniture it overlaps (a bookshelf
    // beside the doorway), and no further: a person standing in front of the door must stay visible.
    private float OpenLeafBias()
    {
        if (!TryGetComponent(out UnityEngine.Rendering.SortingGroup group)) return 0f;
        var leaf = visual.bounds;
        leaf.Expand(new Vector3(-0.1f, -0.1f, 0f));
        int best = int.MinValue;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.forceRenderingOff || r.transform.IsChildOf(transform)) continue;
            // A SortingGroup decides the layer and order of everything inside it, whatever the renderer says.
            var g = r.GetComponentInParent<UnityEngine.Rendering.SortingGroup>();
            if ((g ? g.sortingLayerID : r.sortingLayerID) != group.sortingLayerID) continue;
            if (r.GetComponentInParent<L4Door>()) continue;
            var sorter = r.GetComponentInParent<L4DepthSort>();
            if (sorter != null && sorter.IsCharacter) continue; // players, staff and classmates
            if (!Overlaps(r, leaf)) continue;
            best = Mathf.Max(best, g ? g.sortingOrder : r.sortingOrder);
        }
        if (best == int.MinValue) return 0f; // nothing beside this door; subtracting would overflow
        int delta = best - group.sortingOrder + 2;
        return delta > 0 ? delta / 200f : 0f; // L4DepthSort: 200 orders per world unit
    }

    // A tilemap's bounds can span several rooms, so only its painted cells count.
    private static bool Overlaps(Renderer r, Bounds leaf)
    {
        if (!r.TryGetComponent(out Tilemap map))
        {
            var b = r.bounds;
            return b.min.x < leaf.max.x && b.max.x > leaf.min.x && b.min.y < leaf.max.y && b.max.y > leaf.min.y;
        }
        var min = map.WorldToCell(new Vector3(leaf.min.x, leaf.min.y, map.transform.position.z));
        var max = map.WorldToCell(new Vector3(leaf.max.x, leaf.max.y, map.transform.position.z));
        for (int x = min.x; x <= max.x; x++)
            for (int y = min.y; y <= max.y; y++)
                if (map.HasTile(new Vector3Int(x, y, 0))) return true;
        return false;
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