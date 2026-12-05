using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// A separate, invisible boundary. Black background is never collision geometry.
public static class L2AirWalls
{
    public const int UpperWallRows = 3;
    public static void Build(Transform floor, TileBase collisionTile)
    {
        var ground = floor.Find("Ground").GetComponent<Tilemap>();
        var area = new HashSet<Vector3Int>();
        foreach (var cell in ground.cellBounds.allPositionsWithin)
            if (ground.HasTile(cell))
                for (int row = 0; row <= UpperWallRows; row++)
                    area.Add(cell + Vector3Int.up * row);

        var node = floor.Find("AirWalls");
        if (node == null)
        {
            node = new GameObject("AirWalls").transform;
            node.SetParent(floor, false);
        }
        var map = node.GetComponent<Tilemap>(); if (map == null) map = node.gameObject.AddComponent<Tilemap>();
        map.ClearAllTiles();
        var edges = new HashSet<Vector3Int>();
        var directions = new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
        foreach (var cell in area)
            foreach (var direction in directions)
                if (!area.Contains(cell + direction)) edges.Add(cell + direction);
        foreach (var cell in edges) map.SetTile(cell, collisionTile);
        map.CompressBounds();
        var body = node.GetComponent<Rigidbody2D>(); if (body == null) body = node.gameObject.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        var tiles = node.GetComponent<TilemapCollider2D>(); if (tiles == null) tiles = node.gameObject.AddComponent<TilemapCollider2D>();
        tiles.compositeOperation = Collider2D.CompositeOperation.Merge;
        var composite = node.GetComponent<CompositeCollider2D>(); if (composite == null) composite = node.gameObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        var refresh = node.GetComponent<WallCollisionRefresh>(); if (refresh == null) refresh = node.gameObject.AddComponent<WallCollisionRefresh>();
        refresh.Rebuild();

        // Visual layers retain their art, but only AirWalls blocks movement.
        var visual = floor.Find("Wall-True");
        if (visual != null)
        {
            var oldRefresh = visual.GetComponent<WallCollisionRefresh>();
            if (oldRefresh != null) oldRefresh.enabled = false;
            var oldBody = visual.GetComponent<Rigidbody2D>(); if (oldBody != null) oldBody.simulated = false;
            var oldTiles = visual.GetComponent<TilemapCollider2D>(); if (oldTiles != null) oldTiles.compositeOperation = Collider2D.CompositeOperation.None;
            foreach (var collider in visual.GetComponents<Collider2D>()) collider.enabled = false;
        }
    }
}
