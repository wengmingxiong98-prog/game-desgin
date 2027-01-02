using UnityEngine;
using UnityEngine.Rendering;

/// <summary>One world-space baseline for L4 characters, door thresholds and freestanding furniture.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SortingGroup))]
public sealed class L4DepthSort : MonoBehaviour
{
    [Tooltip("Foot or threshold. If unset, use a GroundPoint child, then the bottom of the furniture sprites.")]
    [SerializeField] private Transform groundPoint;
    [Tooltip("Characters sort by their feet. Other objects use a slightly raised occlusion line.")]
    [SerializeField] private bool character;

    private SortingGroup group;
    private SpriteRenderer[] sprites;

    private void OnEnable()
    {
        group = GetComponent<SortingGroup>();
        group.sortingLayerName = "Characters";
        if (groundPoint == null) groundPoint = transform.Find("GroundPoint");
        if (groundPoint == null) sprites = GetComponentsInChildren<SpriteRenderer>(true);
        UpdateOrder();
    }

    private float Baseline()
    {
        if (groundPoint != null) return groundPoint.position.y;

        float bottom = float.PositiveInfinity;
        if (sprites != null)
        {
            foreach (var sprite in sprites)
            {
                if (sprite != null && sprite.enabled && sprite.sprite != null && sprite.gameObject.activeInHierarchy)
                    bottom = Mathf.Min(bottom, sprite.bounds.min.y);
            }
        }
        return float.IsPositiveInfinity(bottom) ? transform.position.y : bottom;
    }

    // Raise the visual threshold without moving colliders, interaction points or feet.
    private const float OcclusionOffset = 0.15f;

    // One pair of orders per 0.01 world units. Room boundaries never change depth.
    public static int OrderAt(float y, bool character)
    {
        if (!character) y += OcclusionOffset;
        int depth = Mathf.RoundToInt(Mathf.Clamp(-y * 100f, -16384f, 16383f));
        return depth * 2 + (character ? 0 : 1);
    }

    private void LateUpdate() => UpdateOrder();

    private void UpdateOrder()
    {
        int order = OrderAt(Baseline(), character);
        if (group.sortingOrder != order) group.sortingOrder = order;
    }
}