using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Optional E interaction for L4 cabinets only. Rewards are handled separately.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(L4PropController))]
[DefaultExecutionOrder(170)]
public sealed class L4CabinetInteraction : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float range = 1.5f;
    [SerializeField] private SearchItemType requiredTool;
    [SerializeField] private Transform interactionPoint;

    private static readonly List<L4CabinetInteraction> active = new();
    private L4PropController prop;

    private void OnEnable()
    {
        prop = GetComponent<L4PropController>();
        active.Add(this);
    }

    private void OnDisable() => active.Remove(this);

    private void Update()
    {
        // One selection per press, even when several cabinet ranges overlap.
        if (active.Count == 0 || active[0] != this || !SearchUIState.InteractPressed ||
            SearchUIState.IsInteractionUsedThisFrame || SearchUIState.InteractionBlocked ||
            SearchUIState.HasOpenModal || Time.timeScale <= 0f) return;
        var keys = Keyboard.current;
        if (keys != null && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed)) return;

        L4CabinetInteraction closest = null;
        PlayerMovement player = null;
        float best = float.PositiveInfinity;
        foreach (var actor in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
        {
            if (!actor.isActiveAndEnabled || actor.MovementLocked || actor.IsHiding || actor.IsStudying) continue;
            Vector2 feet = RoomSlotSortingManager.CharacterFootPoint(actor.transform);
            foreach (var item in active)
            {
                if (!item.prop.isActiveAndEnabled || !SearchUIState.Allows(item) ||
                    item.gameObject.scene != actor.gameObject.scene) continue;
                Vector2 point = item.interactionPoint ? item.interactionPoint.position : item.transform.position;
                float distance = (point - feet).sqrMagnitude;
                if (distance >= best || distance > item.range * item.range || item.Obstructed(actor, feet, point))
                    continue;
                best = distance;
                closest = item;
                player = actor;
            }
        }

        if (closest != null) closest.Interact(player);
    }

    private bool Obstructed(PlayerMovement actor, Vector2 feet, Vector2 point)
    {
        foreach (var hit in Physics2D.LinecastAll(feet, point))
        {
            var c = hit.collider;
            if (!c.isTrigger && !c.transform.IsChildOf(actor.transform) &&
                !c.transform.IsChildOf(transform)) return true;
        }
        return false;
    }

    private void Interact(PlayerMovement actor)
    {
        var current = prop.CurrentState;
        if (current != L4PropState.Open && current != L4PropState.Closed) return;
        SearchUIState.MarkInteractionUsed();
        if (current == L4PropState.Closed && requiredTool != SearchItemType.None)
        {
            var pack = actor.GetComponent<PlayerBackpack>();
            if (!pack || pack.CountOf(requiredTool) == 0)
            {
                if (pack) pack.ShowMessage("Requires " + SearchItemNames.DisplayName(requiredTool));
                return;
            }
        }
        if (prop.TrySetState(current == L4PropState.Closed ? L4PropState.Open : L4PropState.Closed))
            actor.PlayInteract();
    }
}
