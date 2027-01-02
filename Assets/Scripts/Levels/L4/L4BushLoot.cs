using UnityEngine;

[RequireComponent(typeof(SearchContainer))]
[DisallowMultipleComponent]
public sealed class L4BushLoot : MonoBehaviour
{
    // Roll once per bush on scene entry. A placed item takes priority over random loot.
    private void Awake()
    {
        var bush = GetComponent<SearchContainer>();
        if (bush.UsedSlots == 0)
            bush.TryAddItem(Random.value < 0.5f ? SearchItemType.Pebble : SearchItemType.Stick);
    }
}
