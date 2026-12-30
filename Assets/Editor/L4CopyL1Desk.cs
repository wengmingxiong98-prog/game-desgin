using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Copies the painted desk that Level 1's crafting desk sits on into the L4 common area,
// under the L4 Workbench, so the crafting desk is visible like in Level 1.
// Does not save L4_Main: press Ctrl+S afterwards to keep it.
public static class L4CopyL1Desk
{
    const string Main = "Assets/Scenes/L4_Main.unity";
    const string Level1 = "Assets/Scenes/Level1.unity";
    const string CollisionTile = "Assets/Prefabs/L4/L4CollisionRed.asset";

    [MenuItem("L4 Tools/Copy Level 1 Crafting Desk Here", false, 43)]
    static void Copy()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var l4 = SceneManager.GetActiveScene();
        if (l4.path != Main) throw new InvalidOperationException("Open L4_Main first.");

        var bench = FindIn<L4Point>(l4).FirstOrDefault(p => p.name == "Workbench")
            ?? throw new InvalidOperationException("Workbench not found.");
        var room = bench.transform.parent.parent; // Common Area
        // Furniture-Dynamic is the painted-furniture layer that L4 sorts against characters at runtime;
        // it also draws above the rugs (Decorations-Low) in edit mode. Book, clock and chair go on Decorations-High.
        var furnL4 = room.Find("Furniture-Dynamic")?.GetComponent<Tilemap>() ?? throw new InvalidOperationException("Common Area/Furniture-Dynamic tilemap missing.");
        var decoL4 = room.Find("Decorations-High")?.GetComponent<Tilemap>();
        var collL4 = room.Find("Furniture-Collision")?.GetComponent<Tilemap>();

        var l1 = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Additive);
        try
        {
            var deskL1 = FindIn<Transform>(l1).FirstOrDefault(t => t.name == "L1_CraftingDesk")
                ?? throw new InvalidOperationException("L1_CraftingDesk not found in Level1.");
            var maps = FindIn<Tilemap>(l1).ToArray();
            var furnL1 = maps.Where(m => m.name == "Furnitures-Low" || m.name == "Furniture-Low")
                .FirstOrDefault(m => Around(m.WorldToCell(deskL1.position), 2).Any(m.HasTile))
                ?? throw new InvalidOperationException("No Level1 furniture tiles near L1_CraftingDesk.");
            var decoL1 = maps.Where(m => m.name == "Decorations-Low")
                .FirstOrDefault(m => Around(m.WorldToCell(deskL1.position), 3).Any(m.HasTile));

            // The Level 1 desk: 3 cells wide, 2 rows tall, centred on the cell under L1_CraftingDesk.
            // Its book, clock and chair are decorations just above and below it.
            // (Neighbouring lamp, stool and wardrobes touch the desk, so a flood fill would take them too.)
            var c0 = furnL1.WorldToCell(deskL1.position);
            var piece = new List<Vector3Int>();
            for (int x = -1; x <= 1; x++)
                for (int y = 0; y <= 1; y++)
                {
                    var c = c0 + new Vector3Int(x, y, 0);
                    if (furnL1.HasTile(c)) piece.Add(c);
                }
            if (piece.Count == 0) throw new InvalidOperationException("No desk tiles under L1_CraftingDesk.");

            var offset = furnL4.WorldToCell(bench.transform.position) - c0;
            var blocked = piece.Select(c => c + offset).Where(furnL4.HasTile).ToList();
            if (blocked.Count > 0) throw new InvalidOperationException("Target cells already have furniture: " + string.Join(" ", blocked));

            var decoHigh = room.Find("Decorations-High")?.GetComponent<Tilemap>();
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { furnL4, decoL4, decoHigh, collL4 }.Where(o => o).ToArray(), "Copy L1 desk");
            foreach (var c in piece) CopyCell(furnL1, furnL4, c, offset);

            int deco = 0;
            if (decoL1)
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                    {
                        var c = c0 + new Vector3Int(x, y, 0);
                        if (!decoL1.HasTile(c)) continue;
                        var into = decoL4;
                        if (!into || into.HasTile(c + offset)) continue;
                        CopyCell(decoL1, into, c, offset); deco++;
                    }

            int coll = 0;
            var red = AssetDatabase.LoadAssetAtPath<TileBase>(CollisionTile);
            if (collL4 && red)
                foreach (var c in piece) { collL4.SetTile(c + offset, red); coll++; }

            // Hide the Level 1 placeholder square; the painted desk is the visual now.
            foreach (var sr in bench.GetComponents<SpriteRenderer>())
            {
                Undo.RecordObject(sr, "Hide placeholder");
                sr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }

            EditorSceneManager.MarkSceneDirty(l4);
            Selection.activeGameObject = bench.gameObject;
            Debug.Log($"[L4] Copied Level 1 desk: {piece.Count} furniture cells, {deco} decoration cells, {coll} collision cells at offset {offset}. Save L4_Main to keep.");
        }
        finally
        {
            EditorSceneManager.CloseScene(l1, true);
            SceneManager.SetActiveScene(l4);
        }
    }

    // Same desk, turned 90 degrees clockwise so its back faces east, standing against the
    // common area's right-hand wall. The chair ends up on the west side, where the player stands.
    [MenuItem("L4 Tools/Copy Level 1 Crafting Desk (Sideways, Right Wall)", false, 46)]
    static void CopySideways()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var l4 = SceneManager.GetActiveScene();
        if (l4.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var bench = FindIn<L4Point>(l4).FirstOrDefault(p => p.name == "Workbench") ?? throw new InvalidOperationException("Workbench not found.");
        var room = bench.transform.parent.parent;
        var furn = room.Find("Furniture-Dynamic").GetComponent<Tilemap>();
        var deco = room.Find("Decorations-High")?.GetComponent<Tilemap>();
        var coll = room.Find("Furniture-Collision")?.GetComponent<Tilemap>();
        var mapRoot = GameObject.Find("Map").transform;
        var walls = mapRoot.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == "Wall").ToArray();
        bool IsWall(Vector3Int c) { var w = furn.GetCellCenterWorld(c); return walls.Any(t => t.HasTile(t.WorldToCell(w))); }
        var ground = mapRoot.Find("Ground").GetComponent<Tilemap>();
        var blockers = new[] { "Furniture-Low", "Furniture-High", "Furniture-Dynamic", "Decorations-High", "Furniture-Collision" }
            .Select(n => room.Find(n)?.GetComponent<Tilemap>()).Where(t => t).ToArray();
        var doors = FindIn<L4Door>(l4).Select(d => (Vector2)d.transform.position).ToArray();
        var props = room.Find("Furniture-Dynamic").Cast<Transform>().Where(t => t != bench.transform).Select(t => (Vector2)t.position).ToArray();

        // Rotated footprint, relative to the desk's centre cell: 2 columns (x 0..1, x=1 against the wall) by 3 rows.
        var rel = new List<Vector3Int>();
        for (int x = 0; x <= 1; x++) for (int y = -1; y <= 1; y++) rel.Add(new Vector3Int(x, y, 0));

        // The wall east of the workbench.
        var from = furn.WorldToCell(bench.transform.position);
        int wallX = int.MaxValue;
        for (int x = from.x; x < from.x + 20; x++) if (IsWall(new Vector3Int(x, from.y, 0))) { wallX = x; break; }
        if (wallX == int.MaxValue) throw new InvalidOperationException("No wall to the east of the workbench.");

        bool Free(Vector3Int centre) => rel.All(r =>
        {
            var c = centre + r;
            var w = furn.GetCellCenterWorld(c);
            return ground.HasTile(ground.WorldToCell(w)) && !IsWall(c) &&
                   blockers.All(b => !b.HasTile(c)) &&
                   doors.All(d => (d - (Vector2)w).sqrMagnitude > 2.5f * 2.5f) &&
                   props.All(p => (p - (Vector2)w).sqrMagnitude > 1.2f * 1.2f);
        }) && !IsWall(centre + new Vector3Int(-1, 0, 0));   // room for the chair and the player

        var spots = Enumerable.Range(-12, 25).Select(dy => new Vector3Int(wallX - 2, from.y + dy, 0)).Where(Free)
            .OrderBy(c => Mathf.Abs(c.y - from.y)).ToList();
        if (spots.Count == 0) throw new InvalidOperationException("No free 2x3 spot along the right wall.");
        var target = spots[0];

        var l1 = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Additive);
        try
        {
            var deskL1 = FindIn<Transform>(l1).First(t => t.name == "L1_CraftingDesk");
            var maps = FindIn<Tilemap>(l1).ToArray();
            var furnL1 = maps.Where(m => m.name == "Furnitures-Low" || m.name == "Furniture-Low")
                .First(m => Around(m.WorldToCell(deskL1.position), 2).Any(m.HasTile));
            var decoL1 = maps.Where(m => m.name == "Decorations-Low")
                .FirstOrDefault(m => Around(m.WorldToCell(deskL1.position), 3).Any(m.HasTile));
            var c0 = furnL1.WorldToCell(deskL1.position);
            // Clockwise quarter turn: (dx, dy) -> (dy, -dx). The desk's far (top) row becomes the wall column.
            Vector3Int Turn(Vector3Int d) => new Vector3Int(d.y, -d.x, 0);
            var spin = Matrix4x4.Rotate(Quaternion.Euler(0, 0, -90));

            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { furn, deco, coll }.Where(o => o).ToArray(), "Copy L1 desk sideways");
            int nf = 0, nd = 0;
            var red = AssetDatabase.LoadAssetAtPath<TileBase>(CollisionTile);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var d = new Vector3Int(dx, dy, 0);
                    var src = c0 + d;
                    var dst = target + Turn(d);
                    if (dy >= 0 && furnL1.HasTile(src))
                    {
                        furn.SetTile(new TileChangeData(dst, furnL1.GetTile(src), furnL1.GetColor(src), spin * furnL1.GetTransformMatrix(src)), true);
                        if (coll && red) coll.SetTile(dst, red);
                        nf++;
                    }
                    if (decoL1 && deco && decoL1.HasTile(src) && !deco.HasTile(dst))
                    {
                        deco.SetTile(new TileChangeData(dst, decoL1.GetTile(src), decoL1.GetColor(src), spin * decoL1.GetTransformMatrix(src)), true);
                        nd++;
                    }
                }

            // Move the crafting point onto the new desk and hide the Level 1 placeholder square.
            Undo.RecordObject(bench.transform, "Move workbench");
            var centre = (furn.GetCellCenterWorld(target) + furn.GetCellCenterWorld(target + new Vector3Int(1, 0, 0))) / 2f;
            bench.transform.position = new Vector3(centre.x, centre.y, bench.transform.position.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bench.transform);
            foreach (var sr in bench.GetComponents<SpriteRenderer>())
            {
                Undo.RecordObject(sr, "Hide placeholder");
                sr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
            EditorSceneManager.MarkSceneDirty(l4);
            Selection.activeGameObject = bench.gameObject;
            Debug.Log($"[L4] Sideways desk against the right wall at cell {target} (wall x {wallX}): {nf} desk cells, {nd} decoration cells. Workbench moved to {bench.transform.localPosition}. Save L4_Main to keep.");
        }
        finally
        {
            EditorSceneManager.CloseScene(l1, true);
            SceneManager.SetActiveScene(l4);
        }
    }

    // Left-wall version: the desk turned 90 degrees counter-clockwise so its back faces west,
    // in the free strip between the grandfather clock and the coat closet. The chair faces east.
    [MenuItem("L4 Tools/Copy Level 1 Crafting Desk (Sideways, Left Wall)", false, 48)]
    static void CopyLeftWall()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var l4 = SceneManager.GetActiveScene();
        if (l4.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var bench = FindIn<L4Point>(l4).First(p => p.name == "Workbench");
        var room = bench.transform.parent.parent;
        var furn = room.Find("Furniture-Dynamic").GetComponent<Tilemap>();
        var deco = room.Find("Decorations-High")?.GetComponent<Tilemap>();
        var coll = room.Find("Furniture-Collision")?.GetComponent<Tilemap>();
        var mapRoot = GameObject.Find("Map").transform;
        var walls = mapRoot.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == "Wall").ToArray();
        bool IsWall(Vector3Int c) { var w = furn.GetCellCenterWorld(c); return walls.Any(t => t.HasTile(t.WorldToCell(w))); }
        var blockers = new[] { "Furniture-Low", "Furniture-High", "Furniture-Dynamic", "Decorations-High", "Furniture-Collision" }
            .Select(n => room.Find(n)?.GetComponent<Tilemap>()).Where(t => t).ToArray();

        const int row = -29;                       // middle row of the free strip by the left wall
        int wallX = int.MinValue;
        for (int x = 0; x > -20; x--) if (IsWall(new Vector3Int(x, row, 0))) { wallX = x; break; }
        if (wallX == int.MinValue) throw new InvalidOperationException("No wall to the west.");
        var centre = new Vector3Int(wallX + 2, row, 0);   // columns wallX+1 (against the wall) and wallX+2

        var l1 = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Additive);
        try
        {
            var deskL1 = FindIn<Transform>(l1).First(t => t.name == "L1_CraftingDesk");
            var maps = FindIn<Tilemap>(l1).ToArray();
            var furnL1 = maps.Where(m => m.name == "Furnitures-Low" || m.name == "Furniture-Low")
                .First(m => Around(m.WorldToCell(deskL1.position), 2).Any(m.HasTile));
            var decoL1 = maps.Where(m => m.name == "Decorations-Low")
                .FirstOrDefault(m => Around(m.WorldToCell(deskL1.position), 3).Any(m.HasTile));
            var c0 = furnL1.WorldToCell(deskL1.position);
            // Counter-clockwise quarter turn: (dx, dy) -> (-dy, dx). Desk top row (dy 1) lands on the wall column.
            Vector3Int Turn(Vector3Int d) => new Vector3Int(-d.y, d.x, 0);
            var spin = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));

            var deskCells = new List<(Vector3Int src, Vector3Int dst)>();
            for (int dx = -1; dx <= 1; dx++) for (int dy = 0; dy <= 1; dy++)
            {
                var d = new Vector3Int(dx, dy, 0);
                if (furnL1.HasTile(c0 + d)) deskCells.Add((c0 + d, centre + Turn(d)));
            }
            var bad = deskCells.Where(c => IsWall(c.dst) || blockers.Any(b => b.HasTile(c.dst))).Select(c => c.dst).ToList();
            if (bad.Count > 0) throw new InvalidOperationException("Left-wall cells are taken: " + string.Join(" ", bad));

            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { furn, deco, coll }.Where(o => o).ToArray(), "Copy L1 desk to left wall");
            var red = AssetDatabase.LoadAssetAtPath<TileBase>(CollisionTile);
            foreach (var (src, dst) in deskCells)
            {
                furn.SetTile(new TileChangeData(dst, furnL1.GetTile(src), furnL1.GetColor(src), spin * furnL1.GetTransformMatrix(src)), true);
                if (coll && red) coll.SetTile(dst, red);
            }
            int nd = 0;
            if (decoL1 && deco)
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    var d = new Vector3Int(dx, dy, 0);
                    var dst = centre + Turn(d);
                    if (!decoL1.HasTile(c0 + d) || deco.HasTile(dst)) continue;
                    deco.SetTile(new TileChangeData(dst, decoL1.GetTile(c0 + d), decoL1.GetColor(c0 + d), spin * decoL1.GetTransformMatrix(c0 + d)), true);
                    nd++;
                }

            Undo.RecordObject(bench.transform, "Move workbench");
            var mid = (furn.GetCellCenterWorld(new Vector3Int(wallX + 1, row, 0)) + furn.GetCellCenterWorld(new Vector3Int(wallX + 2, row, 0))) / 2f;
            bench.transform.position = new Vector3(mid.x, mid.y, bench.transform.position.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bench.transform);
            foreach (var sr in bench.GetComponents<SpriteRenderer>())
            {
                Undo.RecordObject(sr, "Hide placeholder");
                sr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
            EditorSceneManager.MarkSceneDirty(l4);
            Selection.activeGameObject = bench.gameObject;
            Debug.Log($"[L4] Sideways desk against the left wall (wall x {wallX}), rows {row - 1}..{row + 1}: {deskCells.Count} desk cells, {nd} decoration cells. Workbench at {bench.transform.localPosition}. Save L4_Main to keep.");
        }
        finally
        {
            EditorSceneManager.CloseScene(l1, true);
            SceneManager.SetActiveScene(l4);
        }
    }

    // Replaces the map group's plain table and stool at the bottom of the common area
    // (Furniture-High x3..5 y-33..-32, stool on Decorations-High) with the Level 1 crafting desk,
    // same size and same spot, and moves the Workbench onto it.
    [MenuItem("L4 Tools/Replace Common Area Table With Crafting Desk", false, 50)]
    static void ReplaceTable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var l4 = SceneManager.GetActiveScene();
        if (l4.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var bench = FindIn<L4Point>(l4).First(p => p.name == "Workbench");
        var room = bench.transform.parent.parent;
        Tilemap Layer(string n) => room.Find(n)?.GetComponent<Tilemap>();
        var furn = Layer("Furniture-Dynamic"); var high = Layer("Furniture-High");
        var deco = Layer("Decorations-High"); var coll = Layer("Furniture-Collision");
        var target = new Vector3Int(4, -33, 0);     // centre of the old table's bottom row

        var table = new List<Vector3Int>();
        for (int x = 3; x <= 5; x++) for (int y = -33; y <= -32; y++) table.Add(new Vector3Int(x, y, 0));
        if (table.Count(c => high.HasTile(c)) < 6) throw new InvalidOperationException("The map table is not where expected (Furniture-High x3..5, y-33..-32).");

        var l1 = EditorSceneManager.OpenScene(Level1, OpenSceneMode.Additive);
        try
        {
            var deskL1 = FindIn<Transform>(l1).First(t => t.name == "L1_CraftingDesk");
            var maps = FindIn<Tilemap>(l1).ToArray();
            var furnL1 = maps.Where(m => m.name == "Furnitures-Low" || m.name == "Furniture-Low")
                .First(m => Around(m.WorldToCell(deskL1.position), 2).Any(m.HasTile));
            var decoL1 = maps.Where(m => m.name == "Decorations-Low")
                .FirstOrDefault(m => Around(m.WorldToCell(deskL1.position), 3).Any(m.HasTile));
            var c0 = furnL1.WorldToCell(deskL1.position);
            var offset = target - c0;

            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { furn, high, deco, coll }.Where(o => o).ToArray(), "Replace table with crafting desk");
            foreach (var c in table) high.SetTile(c, null);                           // old table
            deco.SetTile(new Vector3Int(4, -33, 0), null);                            // old stool
            deco.SetTile(new Vector3Int(4, -34, 0), null);

            var red = AssetDatabase.LoadAssetAtPath<TileBase>(CollisionTile);
            int nf = 0, nd = 0;
            for (int dx = -1; dx <= 1; dx++) for (int dy = 0; dy <= 1; dy++)
            {
                var src = c0 + new Vector3Int(dx, dy, 0);
                if (!furnL1.HasTile(src)) continue;
                CopyCell(furnL1, furn, src, offset);
                if (coll && red) coll.SetTile(src + offset, red);
                nf++;
            }
            if (decoL1)
                for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                {
                    var src = c0 + new Vector3Int(dx, dy, 0);
                    if (!decoL1.HasTile(src) || deco.HasTile(src + offset)) continue;
                    CopyCell(decoL1, deco, src, offset); nd++;
                }

            Undo.RecordObject(bench.transform, "Move workbench");
            var w = furn.GetCellCenterWorld(target);
            bench.transform.position = new Vector3(w.x, w.y, bench.transform.position.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(bench.transform);
            foreach (var sr in bench.GetComponents<SpriteRenderer>())
            {
                Undo.RecordObject(sr, "Hide placeholder");
                sr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
            EditorSceneManager.MarkSceneDirty(l4);
            Selection.activeGameObject = bench.gameObject;
            Debug.Log($"[L4] Replaced the common area table and stool with the Level 1 crafting desk: {nf} desk cells, {nd} decoration cells. Workbench at {bench.transform.localPosition}. Save L4_Main to keep.");
        }
        finally
        {
            EditorSceneManager.CloseScene(l1, true);
            SceneManager.SetActiveScene(l4);
        }
    }

    static IEnumerable<T> FindIn<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true));

    static IEnumerable<Vector3Int> Around(Vector3Int c, int r)
    {
        for (int x = -r; x <= r; x++)
            for (int y = -r; y <= r; y++) yield return c + new Vector3Int(x, y, 0);
    }

    static List<Vector3Int> FloodUnused(Tilemap map, Vector3Int start)
    {
        var seen = new HashSet<Vector3Int> { start };
        var stack = new Stack<Vector3Int>(); stack.Push(start);
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            foreach (var d in new[] { Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down })
            {
                var n = c + d;
                if (map.HasTile(n) && seen.Add(n)) stack.Push(n);
            }
            if (seen.Count > 64) throw new InvalidOperationException("Desk piece too large; furniture is connected to something else.");
        }
        return seen.ToList();
    }

    static void CopyCell(Tilemap from, Tilemap to, Vector3Int c, Vector3Int offset)
    {
        to.SetTile(new TileChangeData(c + offset, from.GetTile(c), from.GetColor(c), from.GetTransformMatrix(c)), true);
    }
}
