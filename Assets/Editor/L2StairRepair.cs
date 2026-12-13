using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// Small, separate repair (does not touch the stair art or L2StairCorridorBuilder):
//  1. puts back the 1F garage wall band corner cleared by an early corridor version;
//  2. rebuilds the side collision (StairCorridor/AirWall) around the angled ramp and the
//     corridor floor, leaving both map entrances open.
public static class L2StairRepair
{
    [MenuItem("House Arrest/L2/Repair Stair Walls + 1F Wall Corner")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "L2_House") { Debug.LogError("Open L2_House first."); return; }
        var report = new StringBuilder();
        var gf = GameObject.Find("GF").transform;
        var f1 = GameObject.Find("1F").transform;
        var corridor = GameObject.Find("StairCorridor").transform;
        var grounds = new[] { gf.Find("Ground").GetComponent<Tilemap>(), f1.Find("Ground").GetComponent<Tilemap>() };
        var ramp = corridor.GetComponentsInChildren<Tilemap>(true).First(m => m.transform.parent != null && m.transform.parent.name == "Angled Stair Grid");

        // ---- 1. wall corner (tiles as in commit 7a0f7e0) ----
        var garageWall = f1.GetComponentsInChildren<Tilemap>(true).FirstOrDefault(m => m.name == "Wall" &&
            m.transform.parent != null && m.transform.parent.parent != null && m.transform.parent.parent.name == "Garage");
        if (garageWall != null)
        {
            Undo.RecordObject(garageWall, "Restore wall corner");
            foreach (var (cell, guid) in new[] { (new Vector3Int(24, -8, 0), "11441567c7a6bf64a9c68a5b6e0292c5"), (new Vector3Int(25, -8, 0), "83bc57f9a541bf343824ea44c7abb5e1") })
            {
                var tile = AssetDatabase.LoadAssetAtPath<TileBase>(AssetDatabase.GUIDToAssetPath(guid));
                if (tile != null && !garageWall.HasTile(cell)) { garageWall.SetTile(cell, tile); report.AppendLine($"Restored wall tile {tile.name} at 1F cell {cell}"); }
            }
        }
        else report.AppendLine("Garage wall tilemap not found");

        // ---- 2. side collision ----
        bool InMap(Vector2 w) => grounds.Any(g => g.HasTile(g.WorldToCell(w)));
        var walk = new HashSet<Vector2Int>();
        // Corridor floor tilemaps (any child tilemap named Ground...).
        foreach (var g in corridor.GetComponentsInChildren<Tilemap>(true).Where(m => m.name.StartsWith("Ground")))
            foreach (var c in g.cellBounds.allPositionsWithin)
                if (g.HasTile(c)) { var w = g.GetCellCenterWorld(c); walk.Add(new Vector2Int(Mathf.FloorToInt(w.x), Mathf.FloorToInt(w.y))); }
        // Cells whose centre lies on the ramp art.
        var rb = ramp.GetComponent<TilemapRenderer>().bounds;
        for (int x = Mathf.FloorToInt(rb.min.x); x <= Mathf.CeilToInt(rb.max.x); x++)
            for (int y = Mathf.FloorToInt(rb.min.y); y <= Mathf.CeilToInt(rb.max.y); y++)
                if (ramp.HasTile(ramp.WorldToCell(new Vector3(x + .5f, y + .5f, 0)))) walk.Add(new Vector2Int(x, y));

        var airT = corridor.Find("AirWall");
        Tilemap air = airT != null ? airT.GetComponent<Tilemap>() : null;
        if (air == null)
        {
            air = new GameObject("AirWall").AddComponent<Tilemap>();
            air.transform.SetParent(corridor, false);
            Undo.RegisterCreatedObjectUndo(air.gameObject, "Stair walls");
        }
        Undo.RecordObject(air, "Stair walls");
        var ar = air.GetComponent<TilemapRenderer>();
        if (ar != null) ar.enabled = false;   // collision only (Unity's missing component is not a true null)
        if (air.GetComponent<Rigidbody2D>() == null) air.gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        if (air.GetComponent<TilemapCollider2D>() == null) air.gameObject.AddComponent<TilemapCollider2D>().compositeOperation = Collider2D.CompositeOperation.Merge;
        if (air.GetComponent<CompositeCollider2D>() == null) air.gameObject.AddComponent<CompositeCollider2D>().geometryType = CompositeCollider2D.GeometryType.Polygons;
        if (air.GetComponent<WallCollisionRefresh>() == null) air.gameObject.AddComponent<WallCollisionRefresh>();
        var airTile = gf.Find("AirWall").GetComponent<Tilemap>();
        TileBase solid = null;
        foreach (var c in airTile.cellBounds.allPositionsWithin) if ((solid = airTile.GetTile(c)) != null) break;
        air.ClearAllTiles();
        int count = 0;
        foreach (var c in walk)
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
            {
                var n = new Vector2Int(c.x + dx, c.y + dy);
                if (walk.Contains(n) || InMap(new Vector2(n.x + .5f, n.y + .5f))) continue;
                var cell = new Vector3Int(n.x, n.y, 0);
                if (!air.HasTile(cell)) { air.SetTile(cell, solid); count++; }
            }
        air.GetComponent<WallCollisionRefresh>().Rebuild();
        report.AppendLine($"Walkable stair cells {walk.Count}; side collision cells {count}");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/L2StairRepair.txt")), report.ToString());
        Debug.Log("Stair repair done.\n" + report);
    }
}
