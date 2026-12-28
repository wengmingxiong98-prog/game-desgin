using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>Sort freestanding prefabs and painted furniture on the L4 world depth scale.</summary>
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

    private void Start()
    {
        if (!TryGetComponent(out Tilemap source) || source.GetUsedTilesCount() == 0) return;

        // One TilemapRenderer has one order. Group edge-connected painted cells by
        // their lowest row, so a tall cabinet never splits when an actor walks past.
        var rows = new Dictionary<int, List<Vector3Int>>();
        var seen = new HashSet<Vector3Int>();
        var pending = new Stack<Vector3Int>();
        var piece = new List<Vector3Int>();
        void Visit(Vector3Int cell)
        {
            if (source.HasTile(cell) && seen.Add(cell)) pending.Push(cell);
        }

        foreach (var cell in source.cellBounds.allPositionsWithin)
        {
            Visit(cell);
            if (pending.Count == 0) continue;
            piece.Clear();
            int bottom = cell.y;
            while (pending.Count > 0)
            {
                var p = pending.Pop();
                piece.Add(p);
                bottom = Mathf.Min(bottom, p.y);
                Visit(p + Vector3Int.left);
                Visit(p + Vector3Int.right);
                Visit(p + Vector3Int.up);
                Visit(p + Vector3Int.down);
            }
            if (!rows.TryGetValue(bottom, out var cells))
                rows[bottom] = cells = new List<Vector3Int>();
            cells.AddRange(piece);
        }

        var original = source.GetComponent<TilemapRenderer>();
        foreach (var row in rows)
        {
            var origin = new Vector3Int(0, row.Key, 0);
            if (rows.Count == 1)
            {
                original.sortingOrder = L4DepthSort.OrderAt(source.CellToWorld(origin).y, false);
                return;
            }

            // Runtime only. The child's origin is its baseline for L4DepthSort.
            var layer = new GameObject($"Furniture row {row.Key}", typeof(Tilemap), typeof(TilemapRenderer));
            layer.layer = gameObject.layer;
            layer.transform.SetParent(transform, false);
            layer.transform.localPosition = source.CellToLocal(origin);
            var target = layer.GetComponent<Tilemap>();
            target.tileAnchor = source.tileAnchor;
            target.color = source.color;
            var visual = layer.GetComponent<TilemapRenderer>();
            visual.sharedMaterial = original.sharedMaterial;
            visual.sortOrder = original.sortOrder;
            visual.enabled = original.enabled;
            foreach (var cell in row.Value)
                target.SetTile(new TileChangeData(cell - origin, source.GetTile(cell),
                    source.GetColor(cell), source.GetTransformMatrix(cell)), true);
        }
        if (rows.Count > 1) original.forceRenderingOff = true;
    }
}
