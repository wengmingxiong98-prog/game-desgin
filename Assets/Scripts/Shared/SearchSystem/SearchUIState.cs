using UnityEngine;

/// <summary>
/// Shared input/UI gate for the search system. Any level can set InteractionBlocked
/// (for example on a level-complete or cutscene state) to suppress search/backpack input.
/// </summary>
public static class SearchUIState
{
    public static bool InteractionBlocked { get; set; }
    /// <summary>Frame on which a modal UI (search/crafting/wardrobe) consumed Escape to close.</summary>
    public static int LastModalEscapeFrame { get; private set; } = -1;
    public static void MarkModalEscape() => LastModalEscapeFrame = Time.frameCount;
    // Optional level-specific scope (e.g. stacked floors). Unset in other levels.
    public static System.Func<Component, bool> InteractionScope { get; set; }
    public static bool Allows(Component target) => InteractionScope == null || InteractionScope(target);
    // A level with its own target selection can supply the exact key for each world prompt.
    public static System.Func<InteractablePromptEffect, string> LevelPromptKey { get; set; }
    public static System.Func<bool> LevelModalOpen { get; set; }
    // A level can hold back a pickup while its prompt is showing a different target.
    public static System.Func<Component, bool> PickupAllowed { get; set; }
    public static bool HasOpenModal => SearchContainerUI.IsOpen || CraftingUI.IsOpen ||
        LevelModalOpen?.Invoke() == true;

    public static bool InteractPressed
    {
        get
        {
#if UNITY_EDITOR
            if (EditorInteractFrame == Time.frameCount) return true;
#endif
            return UnityEngine.InputSystem.Keyboard.current?.eKey.wasPressedThisFrame == true;
        }
    }

#if UNITY_EDITOR
    // Batch Play Mode can inject the E press while still using the normal interaction handlers.
    public static int EditorInteractFrame { get; set; } = -1;
#endif

    /// <summary>Frame on which an E interaction was already claimed (e.g. by a collectible).</summary>
    public static int LastInteractionFrame { get; private set; } = -1;

    public static bool IsInteractionUsedThisFrame => LastInteractionFrame == Time.frameCount;

    public static void MarkInteractionUsed()
    {
        LastInteractionFrame = Time.frameCount;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        InteractionBlocked = false;
        InteractionScope = null;
        LevelPromptKey = null;
        LevelModalOpen = null;
        PickupAllowed = null;
        LastInteractionFrame = -1;
        LastModalEscapeFrame = -1;
    }
}
