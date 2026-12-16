using UnityEngine;

// Hides a pickup's picture once its item has been taken out of the search container on the same object
// (e.g. the screwdriver on the study desk). The container itself stays usable.
[RequireComponent(typeof(SearchContainer))]
public sealed class L2ContainerPickupVisual : MonoBehaviour
{
    public SearchItemType item = SearchItemType.Screwdriver;
    SearchContainer container;
    Renderer[] renderers;
    bool shown = true;

    void Awake()
    {
        container = GetComponent<SearchContainer>();
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    void Update()
    {
        bool has = false;
        for (int i = 0; i < container.Capacity; i++) if (container.GetSlot(i) == item) { has = true; break; }
        if (has == shown) return;
        shown = has;
        foreach (var r in renderers) if (r != null) r.enabled = has;
    }
}
