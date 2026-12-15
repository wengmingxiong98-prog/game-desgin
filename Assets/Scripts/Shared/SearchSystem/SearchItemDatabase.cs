using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared item metadata for the L1 loot UI. Add future items here instead of
/// hard-coding names/icons in the UI. Loaded from Resources/SearchItemDatabase.
/// </summary>
[CreateAssetMenu(menuName = "House Arrest/L1 Item Database", fileName = "SearchItemDatabase")]
public sealed class SearchItemDatabase : ScriptableObject
{
    [System.Serializable]
    public sealed class Entry
    {
        public SearchItemType type;
        public string displayName;
        public Sprite icon;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    private static SearchItemDatabase instance;

    public static SearchItemDatabase Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<SearchItemDatabase>("SearchItemDatabase");
            return instance;
        }
    }

    public string GetDisplayName(SearchItemType type)
    {
        var entry = Find(type);
        if (entry != null && !string.IsNullOrEmpty(entry.displayName))
            return entry.displayName;
        return SearchItemNames.DisplayName(type);
    }

    public Sprite GetIcon(SearchItemType type)
    {
        var entry = Find(type);
        return entry != null ? entry.icon : null;
    }

    private Entry Find(SearchItemType type)
    {
        for (int i = 0; i < entries.Count; i++)
            if (entries[i] != null && entries[i].type == type)
                return entries[i];
        return null;
    }
}
