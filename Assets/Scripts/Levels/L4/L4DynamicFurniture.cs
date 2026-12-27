using UnityEngine;

/// <summary>Each direct child is one piece of furniture, including all of its child sprites.</summary>
[DisallowMultipleComponent]
public sealed class L4DynamicFurniture : MonoBehaviour
{
    private void OnEnable() => RegisterChildren();

    private void OnTransformChildrenChanged()
    {
        if (isActiveAndEnabled) RegisterChildren();
    }

    private void RegisterChildren()
    {
        foreach (Transform item in transform)
        {
            // A reused prefab may already carry the earlier levels' independent sorter.
            if (item.TryGetComponent(out GroundYSort previous)) previous.enabled = false;
            if (!item.TryGetComponent<L4DepthSort>(out _)) item.gameObject.AddComponent<L4DepthSort>();
        }
    }
}