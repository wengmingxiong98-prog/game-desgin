using UnityEngine;

/// <summary>
/// Shared input/UI gate for the search system. Any level can set InteractionBlocked
/// (for example on a level-complete or cutscene state) to suppress search/backpack input.
/// </summary>
public static class SearchUIState
{
    public static bool InteractionBlocked { get; set; }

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
        LastInteractionFrame = -1;
    }
}
