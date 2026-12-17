using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(SortingGroup))]
public sealed class GroundYSort : MonoBehaviour
{
    [SerializeField] private Transform groundPoint;

    private const float OrdersPerUnit = 100f;
    private const string CharacterLayer = "Characters";
    private SortingGroup sortingGroup;

    private void OnEnable()
    {
        sortingGroup = GetComponent<SortingGroup>();
        if (!string.IsNullOrEmpty(CharacterLayer) && SortingLayer.NameToID(CharacterLayer) != 0)
            sortingGroup.sortingLayerName = CharacterLayer;
        UpdateSortingOrder();
    }

    private void LateUpdate()
    {
        UpdateSortingOrder();
    }

    private void UpdateSortingOrder()
    {
        Transform point = groundPoint != null ? groundPoint : transform;
        float orderAtGround = Mathf.Clamp(-point.position.y * OrdersPerUnit, short.MinValue, short.MaxValue);
        int order = Mathf.RoundToInt(orderAtGround);
        if (sortingGroup.sortingOrder != order)
            sortingGroup.sortingOrder = order;
    }
}
