using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class L2StairCorridorBuilder
{
    [MenuItem("House Arrest/L2/Fix Stair Junctions (Angled Stair Grid)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.name != "L2_House")
            throw new System.InvalidOperationException("Open L2_House first.");

        var corridor = GameObject.Find("StairCorridor").transform;
        var stairs = corridor.Find("Angled Stair Grid").GetComponentInChildren<Tilemap>();
        var gf = GameObject.Find("1F").transform;
        var f1 = GameObject.Find("GF").transform;
        var grounds = new[] { gf.Find("Ground").GetComponent<Tilemap>(), f1.Find("Ground").GetComponent<Tilemap>() };
        var bounds = stairs.cellBounds;
        const float extension = 2f;
        // All queries use the ramp's actual transform, including the child's hand-placed rotation.
        Vector3 Local(Vector3 world) => stairs.transform.InverseTransformPoint(world);
        bool InStrip(Vector3 world, float margin)
        {
            var p = Local(world);
            return p.x >= bounds.xMin + margin && p.x <= bounds.xMax - margin &&
                   p.y >= bounds.yMin - extension && p.y <= bounds.yMax + extension;
        }
        bool InMap(Vector3 world) => grounds.Any(g => g.HasTile(g.WorldToCell(world)));

        int removed = 0;
        foreach (var root in new[] { gf, f1 })
        foreach (var map in root.GetComponentsInChildren<Tilemap>(true))
        {
            if (grounds.Contains(map) || map.GetComponent<TilemapCollider2D>() == null) continue;
            Undo.RecordObject(map, "Open stair entrances");
            foreach (var cell in map.cellBounds.allPositionsWithin)
            {
                if (!map.HasTile(cell)) continue;
                // Test the cell footprint so sub-cell map offsets cannot leave a thin barrier.
                bool intersects = false;
                for (int x = 0; x <= 4 && !intersects; x++)
                for (int y = 0; y <= 4 && !intersects; y++)
                {
                    var corner = map.CellToWorld(cell);
                    var stepX = map.CellToWorld(cell + Vector3Int.right) - corner;
                    var stepY = map.CellToWorld(cell + Vector3Int.up) - corner;
                    intersects = InStrip(corner + stepX * (x / 4f) + stepY * (y / 4f), .1f);
                }
                if (!intersects) continue;
                map.SetTile(cell, null);
                removed++;
            }
        }

        var oldAir = corridor.Find("AirWall").GetComponent<Tilemap>();
        Undo.RecordObject(oldAir, "Replace stair air walls");
        oldAir.ClearAllTiles();
        var oldRails = corridor.Find("Stair Air Walls");
        if (oldRails != null) Undo.DestroyObjectImmediate(oldRails.gameObject);
        var rails = new GameObject("Stair Air Walls");
        rails.transform.SetParent(corridor, false);
        Undo.RegisterCreatedObjectUndo(rails, "Rebuild stair air walls");
        var body = rails.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        int paths = 0;
        foreach (float x in new[] { (float)bounds.xMin, (float)bounds.xMax })
        {
            var points = new List<Vector2>();
            void Finish()
            {
                if (points.Count >= 2)
                {
                    var edge = rails.AddComponent<EdgeCollider2D>();
                    edge.points = points.ToArray();
                    edge.edgeRadius = .03f;
                    paths++;
                }
                points.Clear();
            }
            int samples = Mathf.CeilToInt((bounds.size.y + extension * 2) * 10);
            for (int i = 0; i <= samples; i++)
            {
                float y = Mathf.Lerp(bounds.yMin - extension, bounds.yMax + extension, i / (float)samples);
                var world = stairs.transform.TransformPoint(new Vector3(x, y, 0));
                // Once a side enters a room, that room's perimeter takes over.
                if (InMap(world)) { Finish(); continue; }
                points.Add(rails.transform.InverseTransformPoint(world));
            }
            Finish();
        }

        var hidden = corridor.Find("Ground").GetComponent<Tilemap>();
        var tile = grounds[0].GetTile(new Vector3Int(-2, -8, 0));
        Undo.RecordObject(hidden, "Update stair walkable floor");
        hidden.ClearAllTiles();
        var oldHidden = corridor.Find("Ground (under ramp, hidden)")?.GetComponent<Tilemap>();
        if (oldHidden != null) { Undo.RecordObject(oldHidden, "Update stair walkable floor"); oldHidden.ClearAllTiles(); }
        var corners = new List<Vector3>();
        foreach (float x in new[] { (float)bounds.xMin, (float)bounds.xMax })
        foreach (float y in new[] { bounds.yMin - extension, bounds.yMax + extension })
            corners.Add(stairs.transform.TransformPoint(new Vector3(x, y, 0)));
        int count = 0;
        for (int x = Mathf.FloorToInt(corners.Min(p => p.x)); x <= Mathf.CeilToInt(corners.Max(p => p.x)); x++)
        for (int y = Mathf.FloorToInt(corners.Min(p => p.y)); y <= Mathf.CeilToInt(corners.Max(p => p.y)); y++)
        {
            var world = new Vector3(x + .5f, y + .5f, 0);
            if (!InStrip(world, 0)) continue;
            hidden.SetTile(hidden.WorldToCell(world), tile);
            count++;
        }
        // Guard every exposed floor edge, including recesses between rooms.
        var exits = Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(p => p.Kind == L2RoutePoint.Action.Exit || p.Kind == L2RoutePoint.Action.StudyWindow ||
                        p.Kind == L2RoutePoint.Action.YardExit).ToArray();
        foreach (var ground in grounds)
        {
            var previous = ground.transform.Find("Outer Air Walls");
            if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
            var perimeter = new GameObject("Outer Air Walls");
            perimeter.transform.SetParent(ground.transform, false);
            Undo.RegisterCreatedObjectUndo(perimeter, "Rebuild outer air walls");
            perimeter.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
            var segments = new List<Vector2[]>();
            var neighbours = new[] { Vector3Int.down, Vector3Int.right, Vector3Int.up, Vector3Int.left };
            var offsets = new[] { Vector3Int.zero, Vector3Int.right, Vector3Int.right + Vector3Int.up, Vector3Int.up };
            foreach (var cell in ground.cellBounds.allPositionsWithin)
            {
                if (!ground.HasTile(cell)) continue;
                for (int side = 0; side < 4; side++)
                {
                    if (ground.HasTile(cell + neighbours[side])) continue;
                    var a = ground.CellToWorld(cell + offsets[side]);
                    var b = ground.CellToWorld(cell + offsets[(side + 1) % 4]);
                    var points = new List<Vector2>();
                    void FinishEdge()
                    {
                        if (points.Count >= 2) segments.Add(points.ToArray());
                        points.Clear();
                    }
                    for (int step = 0; step <= 10; step++)
                    {
                        var world = Vector3.Lerp(a, b, step / 10f);
                        bool gateway = InStrip(world, -.15f) ||
                            exits.Any(p => Vector2.Distance(p.transform.position, world) < 1.5f);
                        if (gateway) { FinishEdge(); continue; }
                        points.Add(perimeter.transform.InverseTransformPoint(world));
                    }
                    FinishEdge();
                }
            }
            // Join adjacent runs into longer collider paths.
            while (segments.Count > 0)
            {
                var chain = new List<Vector2>(segments[segments.Count - 1]);
                segments.RemoveAt(segments.Count - 1);
                bool joined;
                do
                {
                    joined = false;
                    for (int n = segments.Count - 1; n >= 0; n--)
                    {
                        var run = segments[n];
                        if (Vector2.Distance(chain[chain.Count - 1], run[0]) < .001f)
                            chain.AddRange(run.Skip(1));
                        else if (Vector2.Distance(chain[chain.Count - 1], run[run.Length - 1]) < .001f)
                            chain.AddRange(run.Reverse().Skip(1));
                        else continue;
                        segments.RemoveAt(n);
                        joined = true;
                        break;
                    }
                } while (joined);
                var collider = perimeter.AddComponent<EdgeCollider2D>();
                collider.points = chain.ToArray();
                collider.edgeRadius = .02f;
            }
            Debug.Log("[OuterWalls] " + ground.transform.parent.name + " paths=" +
                perimeter.GetComponents<EdgeCollider2D>().Length);
        }

        // The current ramp enters through the bottom of the nook. Close the
        // obsolete left-hand entrance inside the border tile's transparent margin.
        var oldSideOpening = gf.Find("Closed Old Stair Opening");
        if (oldSideOpening != null) Undo.DestroyObjectImmediate(oldSideOpening.gameObject);
        var sideWall = new GameObject("Closed Old Stair Opening");
        sideWall.transform.SetParent(gf, false);
        Undo.RegisterCreatedObjectUndo(sideWall, "Close old stair side opening");
        sideWall.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        var sideCollider = sideWall.AddComponent<BoxCollider2D>();
        sideCollider.offset = new Vector2(-5.5f, -8.5f);
        sideCollider.size = new Vector2(1, 5);

        foreach (var map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            map.RefreshAllTiles();
            var collider = map.GetComponent<TilemapCollider2D>();
            if (collider != null && collider.hasTilemapChanges) collider.ProcessTilemapChanges();
            var refresh = map.GetComponent<WallCollisionRefresh>();
            if (refresh != null) refresh.Rebuild();
        }
        Physics2D.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        var message = "Removed entrance collision tiles " + removed + ", continuous stair rails " + paths + ", walkable cells " + count;
        File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/L2Corridor.txt"), message);
        Debug.Log("[StairWalls] " + message);
    }
}
