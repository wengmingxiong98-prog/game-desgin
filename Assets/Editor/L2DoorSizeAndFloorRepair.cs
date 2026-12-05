using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class L2DoorSizeAndFloorRepair
{
    [MenuItem("House Arrest/L2/Enlarge Doors and Restore Room Floors")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        var data = (Dictionary<string, int[]>)typeof(L2GroundFloorBuilder).GetField("TileData", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var palette = (string[])typeof(L2GroundFloorBuilder).GetField("Palette", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        var loadTile = typeof(L2GroundFloorBuilder).GetMethod("T", BindingFlags.Static | BindingFlags.NonPublic);
        var doors = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DoorController>(true)).ToArray();
        var originals = new Dictionary<Tilemap, Dictionary<Vector3Int, TileBase>>();
        foreach (var door in doors)
        {
            var floor = door.transform.parent.parent;
            var ground = floor.Find("Ground").GetComponent<Tilemap>();
            if (!originals.TryGetValue(ground, out var cells))
            {
                cells = new Dictionary<Vector3Int, TileBase>();
                var source = data[floor.name == "Floor_1F" ? "1F/floor" : "2F/floor"];
                for (int i = 0; i < source.Length; i += 3)
                    cells[new Vector3Int(source[i], -1 - source[i + 1], 0)] = (TileBase)loadTile.Invoke(null, new object[] { palette[source[i + 2]] });
                originals[ground] = cells;
            }
            var centre = door.solidCollider.bounds.center;
            bool front = door.name.StartsWith("Door_Front");
            int x0 = front ? 13 : Mathf.RoundToInt(centre.x) - 2;
            int x1 = front ? 15 : x0 + 3;
            int y0 = front ? -7 : Mathf.FloorToInt(centre.y) - 1;
            int y1 = front ? 1 : y0 + 2;
            for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++)
            {
                var cell = new Vector3Int(x, y, 0);
                ground.SetTile(cell, cells.TryGetValue(cell, out var original) ? original : null);
            }
        }
        // From here on existing floor tiles must never be overwritten by doorway filling.
        var before = originals.Keys.ToDictionary(m => m, m => L2DoorPassages.Snapshot(m));
        L2DoorPassageSetup.Apply(scene);
        foreach (var map in before)
            foreach (var cell in map.Value)
                if (map.Key.GetTile(cell.Key) != cell.Value) throw new Exception("Room floor overwritten: " + cell.Key);
        foreach (var door in doors)
        {
            var bounds = door.GetComponent<SpriteRenderer>().bounds;
            bool front = door.name.StartsWith("Door_Front");
            if (Mathf.Abs(bounds.size.x - (front ? 3f : 0.5f)) > 0.01f || Mathf.Abs(bounds.size.y - (front ? 0.5f : 3f)) > 0.01f)
                throw new Exception("Door visual size incorrect: " + door.name + " " + bounds.size);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[L2DoorRepair] PASS: six enlarged doors; original room floor tiles preserved; thresholds fill empty cells only.");
    }
}
