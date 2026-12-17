using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Shared by the editor setup and scene builder; does not change door lock state.
public static class L2DoorPassages
{
    public static Dictionary<Vector3Int, TileBase> Snapshot(Tilemap map)
    {
        var result = new Dictionary<Vector3Int, TileBase>();
        foreach (var cell in map.cellBounds.allPositionsWithin)
            if (map.HasTile(cell)) result[cell] = map.GetTile(cell);
        return result;
    }
    public static void Apply(Scene scene, TileBase boundaryTile)
    {
        var doors = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)).ToArray();
        var originalFloors = doors.Select(d => d.transform.parent.parent.Find("Ground").GetComponent<Tilemap>()).Distinct()
            .ToDictionary(m => m, m => Snapshot(m));
        foreach (var door in doors)
        {
            var floor = door.transform.parent.parent;
            var ground = floor.Find("Ground").GetComponent<Tilemap>();
            bool front = door.name.StartsWith("Door_Front");
            Vector2 centre;
            if (front) centre = new Vector2(14.5f, -3);
            else if (door.name.StartsWith("Door_Backyard")) centre = new Vector2(34, -24.5f);
            else if (door.name.StartsWith("Door_Bathroom1F")) centre = new Vector2(10, -9.5f);
            else if (door.name.StartsWith("Door_Bathroom2F")) centre = new Vector2(74, -22.5f);
            else if (door.name.StartsWith("Door_ParentsRoom")) centre = new Vector2(74, -9.5f);
            else if (door.name.StartsWith("Door_AliceRoom")) centre = new Vector2(82, -9.5f);
            else continue;
            int x0 = front ? 13 : Mathf.RoundToInt(centre.x) - 2;
            int x1 = front ? 15 : x0 + 3;
            int y0 = front ? -7 : Mathf.FloorToInt(centre.y) - 1;
            int y1 = front ? 1 : y0 + 2;
            TileBase tile = null;
            for (int radius = 0; radius < 8 && tile == null; radius++)
                foreach (var offset in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.down })
                    tile = tile != null ? tile : ground.GetTile(ground.WorldToCell(centre) + offset * radius);
            if (tile == null) throw new InvalidOperationException("No floor tile near " + door.name);
            foreach (var visualName in new[] { "Wall-True", "Wall-Fake" })
            {
                var visual = floor.Find(visualName).GetComponent<Tilemap>();
                for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
                    visual.SetTile(new Vector3Int(x, y, 0), null);
            }
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                if (ground.HasTile(cell)) continue;
                TileBase threshold = tile;
                int best = int.MaxValue;
                foreach (var original in originalFloors[ground])
                {
                    int distance = Mathf.Abs(original.Key.x - x) + Mathf.Abs(original.Key.y - y);
                    if (distance < best) { best = distance; threshold = original.Value; }
                }
                ground.SetTile(cell, threshold);
            }
            ground.CompressBounds();
            var renderer = door.GetComponent<SpriteRenderer>();
            // Match the Level 1 door's opening direction to this doorway.
            door.transform.rotation = Quaternion.Euler(0, 0, front ? 90 : 0);
            bool open = door.isOpen;
            door.isOpen = false; door.ApplyDoorState();
            var spriteSize = door.closedSprite.bounds.size;
            door.transform.localScale = new Vector3(2f, 3f / spriteSize.y, 1f);
            door.transform.position += (Vector3)centre - renderer.bounds.center;
            var solid = (BoxCollider2D)door.solidCollider;
            float scaleX = Mathf.Abs(door.transform.lossyScale.x);
            float scaleY = Mathf.Abs(door.transform.lossyScale.y);
            solid.offset = door.closedSprite.bounds.center;
            solid.size = new Vector2(0.45f / scaleX, 3f / scaleY);
            foreach (var trigger in door.GetComponents<BoxCollider2D>().Where(c => c.isTrigger))
            { trigger.offset = solid.offset; trigger.size = new Vector2(4f / scaleX, 5f / scaleY); }
            door.isOpen = open; door.ApplyDoorState();
            Debug.Log("[L2Passages] Floor connected at " + door.name + " centre=" + centre);
        }
        foreach (var floor in doors.Select(d => d.transform.parent.parent).Distinct())
            L2AirWalls.Build(floor, boundaryTile);
        foreach (var door in doors)
        {
            var map = door.transform.parent.parent.Find("AirWalls").GetComponent<Tilemap>();
            var centre = door.solidCollider.bounds.center;
            bool front = door.name.StartsWith("Door_Front");
            if (front)
            {
                for (int x = 10; x <= 17; x++)
                    if (x < 13 || x > 15) map.SetTile(new Vector3Int(x, -3, 0), boundaryTile);
                for (int x = 13; x <= 15; x++) for (int y = -7; y <= 1; y++) map.SetTile(new Vector3Int(x, y, 0), null);
            }
            else
            {
                int x0 = Mathf.RoundToInt(centre.x) - 2;
                int y0 = Mathf.FloorToInt(centre.y) - 1;
                for (int x = x0; x <= x0 + 3; x++) for (int y = y0; y <= y0 + 2; y++) map.SetTile(new Vector3Int(x, y, 0), null);
                // Three elevated rows must not become a way around a closed door.
                for (int x = x0 + 1; x <= x0 + 2; x++) for (int y = y0 + 3; y <= y0 + 5; y++) map.SetTile(new Vector3Int(x, y, 0), boundaryTile);
            }
            map.GetComponent<WallCollisionRefresh>().Rebuild();
        }
    }
}
