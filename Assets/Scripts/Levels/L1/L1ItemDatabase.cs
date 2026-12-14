using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared item metadata for the L1 loot UI. Add future items here instead of
/// hard-coding names/icons in the UI. Loaded from Resources/L1ItemDatabase.
/// </summary>
[CreateAssetMenu(menuName = "House Arrest/L1 Item Database", fileName = "L1ItemDatabase")]
public sealed class L1ItemDatabase : ScriptableObject
{
    [System.Serializable]
    public sealed class Entry
    {
        public L1ItemType type;
        public string displayName;
        public Sprite icon;
    }

    [SerializeField] private List<Entry> entries = new List<Entry>();

    private static L1ItemDatabase instance;

    public static L1ItemDatabase Instance
    {
        get
        {
            if (instance == null)
                instance = Resources.Load<L1ItemDatabase>("L1ItemDatabase");
            return instance;
        }
    }

    public string GetDisplayName(L1ItemType type)
    {
        var entry = Find(type);
        if (entry != null && !string.IsNullOrEmpty(entry.displayName))
            return entry.displayName;
        return L1ItemNames.DisplayName(type);
    }

    public Sprite GetIcon(L1ItemType type)
    {
        var entry = Find(type);
        return entry != null ? entry.icon : null;
    }

    private Entry Find(L1ItemType type)
    {
        for (int i = 0; i < entries.Count; i++)
            if (entries[i] != null && entries[i].type == type)
                return entries[i];
        return null;
    }
}
