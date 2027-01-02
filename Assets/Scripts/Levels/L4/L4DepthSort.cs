using System.Collections.Generic;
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
    // Moves the sorting baseline down (toward the viewer) without moving anything. Used by open doors.
    [System.NonSerialized] public float depthBias;
    private SpriteRenderer[] sprites;

    // Open door leaves are raised above the furniture beside them. Anyone standing in front of
    // the doorway must be raised with them, or the leaf would cover that person.
    private static readonly List<L4DepthSort> openLeaves = new();
    private Renderer openLeaf;
    public bool IsCharacter => character;

    /// <summary>Called by L4Door. Pass null when the door closes.</summary>
    public void SetOpenLeaf(Renderer leaf, float bias)
    {
        openLeaf = leaf;
        depthBias = leaf != null ? bias : 0f;
        openLeaves.Remove(this);
        if (leaf != null) openLeaves.Add(this);
    }

    private void OnDisable() => openLeaves.Remove(this);

    private void OnEnable()
    {
        group = GetComponent<SortingGroup>();
        group.sortingLayerName = "Characters";
        if (groundPoint == null) groundPoint = transform.Find("GroundPoint");
        if (groundPoint == null) sprites = GetComponentsInChildren<SpriteRenderer>(true);
        if (openLeaf != null && !openLeaves.Contains(this)) openLeaves.Add(this);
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
    private const float BodyHalfWidth = 0.7f;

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
        float baseline = Baseline();
        int order = OrderAt(baseline - depthBias, character);
        if (character)
        {
            float x = groundPoint != null ? groundPoint.position.x : transform.position.x;
            foreach (var door in openLeaves)
            {
                if (door.openLeaf == null) continue;
                var leaf = door.openLeaf.bounds;
                if (Mathf.Abs(x - leaf.center.x) > leaf.extents.x + BodyHalfWidth) continue;
                // In front of the threshold by the normal rule, so stay in front of the raised leaf.
                float threshold = door.Baseline();
                if (OrderAt(baseline, true) > OrderAt(threshold, false))
                    order = Mathf.Max(order, OrderAt(threshold - door.depthBias, false) + 1);
            }
        }
        if (group.sortingOrder != order) group.sortingOrder = order;
    }
}