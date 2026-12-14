using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(SortingGroup))]
public sealed class GroundYSort : MonoBehaviour
{
    [SerializeField] private Transform groundPoint;

    private const float OrdersPerUnit = 100f;
    private SortingGroup sortingGroup;

    private void OnEnable()
    {
        sortingGroup = GetComponent<SortingGroup>();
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
