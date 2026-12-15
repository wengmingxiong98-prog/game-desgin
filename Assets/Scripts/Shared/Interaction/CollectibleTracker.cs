using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared per-level count of collected collectibles (e.g. textbooks). Collectibles such as
/// textbooks are tracked here instead of being placed in the backpack.
/// </summary>
public static class CollectibleTracker
{
    private static readonly Dictionary<SearchItemType, int> counts = new Dictionary<SearchItemType, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetAll()
    {
        counts.Clear();
    }

    public static void Add(SearchItemType type, int amount = 1)
    {
        if (type == SearchItemType.None || amount <= 0) return;
        counts.TryGetValue(type, out int current);
        counts[type] = current + amount;
    }

    public static int Count(SearchItemType type)
    {
        if (type == SearchItemType.None) return 0;
        return counts.TryGetValue(type, out int current) ? current : 0;
    }
}
