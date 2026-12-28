using UnityEngine;
using UnityEngine.Tilemaps;

[DisallowMultipleComponent]
[RequireComponent(typeof(TilemapRenderer), typeof(TilemapCollider2D))]
public sealed class L4FurnitureCollision : MonoBehaviour
{
    // Hide only the paint overlay. Physics must stay active even when saved visible.
    private void Awake() => GetComponent<TilemapRenderer>().enabled = false;
}