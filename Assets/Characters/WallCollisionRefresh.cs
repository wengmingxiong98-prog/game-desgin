using UnityEngine;
using UnityEngine.Tilemaps;

// Rebuild serialized Tilemap collision caches when a level becomes active.
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(Tilemap), typeof(TilemapCollider2D), typeof(CompositeCollider2D))]
public sealed class WallCollisionRefresh : MonoBehaviour
{
    private void OnEnable() => Rebuild();

    public void Rebuild()
    {
        var tiles = GetComponent<Tilemap>();
        var collider = GetComponent<TilemapCollider2D>();
        tiles.RefreshAllTiles();
        collider.enabled = false;
        collider.enabled = true;
        collider.ProcessTilemapChanges();
        GetComponent<CompositeCollider2D>().GenerateGeometry();
    }
}
