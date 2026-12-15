using UnityEngine;

/// <summary>
/// Shared input/UI gate for the search system. Any level can set InteractionBlocked
/// (for example on a level-complete or cutscene state) to suppress search/backpack input.
/// </summary>
public static class SearchUIState
{
    public static bool InteractionBlocked { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        InteractionBlocked = false;
    }
}
