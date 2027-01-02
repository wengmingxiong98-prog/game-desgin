using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Second pass of the L4_Base -> L4_Main sync (Kcin's 12-31 .. 01-02 map work).
// Tiles: Base wins, except the Level 1 crafting desk cells in the Common Area.
// New map objects (fence layers, the Public Area room, trash cans): copied over with Ctrl+C/Ctrl+V,
// so nested prefab links stay. Props that L4_Main already has in that room (same prefab nearby, or
// the wardrobes/desk L4_Main re-used for gameplay) are not copied again.
// Kcin's bush/bin hide and loot scripts are switched off on anything copied; L4Level owns E/F.
public static class L4SyncBase2
{
    const string Base = "Assets/Scenes/L4_Base.unity";
    const string Main = "Assets/Scenes/L4_Main.unity";
    static readonly string[] DeskLayers = { "Furniture-High", "Furniture-Dynamic", "Decorations-High", "Furniture-Collision" };
    static readonly string[] NeverCopy = { "L4_CraftingDesk", "HidingSpot_Wardrobe", "L4_HidingSpot_Wardrobe", "L4_UniformLocker" };

    // Kcin's furniture that stands where an L4_Main gameplay object should be.
    // proxy: copy Kcin's prop, put the L4_Main point on it and hide the point's placeholder look.
    // move: L4_Main already uses the same prefab; move it to Kcin's spot instead of copying.
    static readonly Dictionary<string, string> Rebind = new Dictionary<string, string>
    {
        { "Canteen/Furniture-Dynamic/L4_SnackShelf", "proxy:Snack box" },
        { "Storage Room/Furniture-Dynamic/L4_StorageShelf", "proxy:Delivery kit" },
        { "Kitchen/Furniture-Dynamic/L4_CargoCrate", "move:Delivery crate" },
    };

    [MenuItem("L4 Tools/Sync From L4_Base v2: Report", false, 72)]
    static void Report() => Run(false);

    [MenuItem("L4 Tools/Sync From L4_Base v2: Apply + Save", false, 73)]
    static void Apply() => Run(true);

    static void Run(bool apply)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var main = SceneManager.GetActiveScene();
        if (main.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var mainMap = main.GetRootGameObjects().First(g => g.name == "Map").transform;
        var baseScene = EditorSceneManager.OpenScene(Base, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(main);
        var sb = new StringBuilder();
        try
        {
            var baseMap = baseScene.GetRootGameObjects().First(g => g.name == "Map").transform;

            // 1. Tiles on layers both scenes have.
            foreach (var src in baseMap.GetComponentsInChildren<Tilemap>(true))
            {
                var rel = RelPath(baseMap, src.transform);
                var dst = mainMap.Find(rel)?.GetComponent<Tilemap>();
                if (!dst) continue;
                src.CompressBounds(); dst.CompressBounds();
                var cells = new HashSet<Vector3Int>();
                foreach (var c in src.cellBounds.allPositionsWithin) if (src.HasTile(c)) cells.Add(c);
                foreach (var c in dst.cellBounds.allPositionsWithin) if (dst.HasTile(c)) cells.Add(c);
                bool deskLayer = rel.StartsWith("Common Area/") && DeskLayers.Contains(src.name);
                var diff = cells.Where(c => !(deskLayer && c.x >= 3 && c.x <= 5 && c.y >= -34 && c.y <= -32))
                                .Where(c => src.GetTile(c) != dst.GetTile(c) || src.GetTransformMatrix(c) != dst.GetTransformMatrix(c)).ToList();
                if (diff.Count == 0) continue;
                sb.AppendLine($"TILES {rel}: {diff.Count} cells from Base");
                if (!apply) continue;
                Undo.RegisterCompleteObjectUndo(dst, "Sync tiles from L4_Base");
                foreach (var c in diff)
                    dst.SetTile(new TileChangeData(c, src.GetTile(c), src.GetColor(c), src.GetTransformMatrix(c)), true);
            }

            // 2. Objects Base has and Main lacks (top-most only).
            var queue = new Queue<Transform>();
            foreach (Transform c in baseMap) queue.Enqueue(c);
            while (queue.Count > 0)
            {
                var t = queue.Dequeue();
                var rel = RelPath(baseMap, t);
                if (mainMap.Find(rel)) { foreach (Transform c in t) queue.Enqueue(c); continue; }
                var parent = mainMap.Find(RelPath(baseMap, t.parent)) ?? (t.parent == baseMap ? mainMap : null);
                if (!parent) continue;
                Rebind.TryGetValue(rel, out var rule);
                string why = rule == null ? Skip(t, mainMap, baseMap) : null;
                sb.AppendLine($"NEW {rel}: {why ?? rule ?? "copy"}");
                if (!apply || why != null) continue;
                var point = rule == null ? null : mainMap.GetComponentsInChildren<L4Point>(true).FirstOrDefault(p => p.name == rule.Split(':')[1]);
                if (rule != null && !point) { sb.AppendLine("  gameplay object not found"); continue; }
                if (rule != null && rule.StartsWith("move:"))
                {
                    Undo.RecordObject(point.transform, "Move to Kcin's spot");
                    point.transform.position = t.position;
                    point.transform.localScale = t.localScale;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(point.transform);
                    sb.AppendLine($"  moved {point.name} to {point.transform.position}, scale {t.localScale.x:0.##}");
                    continue;
                }
                var copy = Paste(t.gameObject, parent);
                if (!copy) { sb.AppendLine("  paste failed"); continue; }
                int off = 0;
                foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb && mb.enabled && (mb is L4BushHiding || mb is L4BushLoot || mb is SearchContainer || mb is InteractablePromptEffect))
                    { mb.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(mb); off++; }
                sb.AppendLine($"  copied ({copy.GetComponentsInChildren<Transform>(true).Length} objects, {off} own-input scripts off)");
                if (point == null) continue;
                Undo.RecordObject(point.transform, "Rebind to Kcin's prop");
                point.transform.position = copy.transform.position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(point.transform);
                foreach (var r in point.GetComponentsInChildren<SpriteRenderer>(true)) { Undo.RecordObject(r, "Hide placeholder"); r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
                foreach (var c in point.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger)) { Undo.RecordObject(c, "Hide placeholder"); c.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
                Physics2D.SyncTransforms();
                var solid = copy.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger && c.enabled).ToArray();
                if (solid.Length > 0)
                {
                    var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
                    Undo.RecordObject(point, "Anchor in front of prop");
                    point.offset = point.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y - 0.35f, 0));
                    PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                }
                sb.AppendLine($"  {point.name} now on it at {point.transform.position}, anchor {point.Anchor}");
            }

            if (apply) { EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main); }
        }
        finally
        {
            EditorSceneManager.CloseScene(baseScene, true);
            SceneManager.SetActiveScene(main);
        }
        File.WriteAllText("Logs/L4SyncReport2.txt", sb.ToString());
        Debug.Log($"[L4] Sync v2 {(apply ? "applied + saved" : "report")} -> Logs/L4SyncReport2.txt");
    }

    static string Skip(Transform t, Transform mainMap, Transform baseMap)
    {
        if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) return null;
        if (NeverCopy.Contains(t.name)) return "skip (L4_Main keeps its own one)";
        if (t.name.StartsWith("L4_Bush")) return "skip (L4_Main keeps its 12 gameplay bushes)";
        var asset = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
        var room = mainMap.Find(RelPath(baseMap, t).Split('/')[0]);
        if (!room) return null;
        foreach (var m in room.GetComponentsInChildren<Transform>(true))
            if (PrefabUtility.IsOutermostPrefabInstanceRoot(m.gameObject) &&
                PrefabUtility.GetCorrespondingObjectFromSource(m.gameObject) == asset &&
                Vector2.Distance(m.position, t.position) < 0.8f)
                return $"skip (Main already has it as '{m.name}')";
        return null;
    }

    static GameObject Paste(GameObject src, Transform parent)
    {
        Selection.objects = new UnityEngine.Object[] { src };
        Unsupported.CopyGameObjectsToPasteboard();
        Selection.objects = new UnityEngine.Object[0];
        Unsupported.PasteGameObjectsFromPasteboard();
        var copy = Selection.activeGameObject;
        if (!copy || copy == src) return null;
        if (copy.scene != parent.gameObject.scene) SceneManager.MoveGameObjectToScene(copy, parent.gameObject.scene);
        Undo.SetTransformParent(copy.transform, parent, "Sync from L4_Base");
        copy.name = src.name;
        copy.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation);
        copy.transform.localScale = src.transform.localScale;
        copy.transform.SetSiblingIndex(Mathf.Min(src.transform.GetSiblingIndex(), parent.childCount - 1));
        return copy;
    }

    static string RelPath(Transform root, Transform t)
    {
        var parts = new List<string>();
        for (var x = t; x && x != root; x = x.parent) parts.Add(x.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}

// "Map follows Kcin": L4_Base decides tiles and where furniture stands; L4_Main keeps its gameplay
// points (contents, locks, letters) and moves them onto Kcin's furniture.
public static class L4FollowKcinMap
{
    const string Base = "Assets/Scenes/L4_Base.unity";
    const string Main = "Assets/Scenes/L4_Main.unity";

    [MenuItem("L4 Tools/Follow Kcin Map: Tiles, Desk, Locker, Bins")]
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var main = SceneManager.GetActiveScene();
        if (main.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var mainMap = main.GetRootGameObjects().First(g => g.name == "Map").transform;
        var baseScene = EditorSceneManager.OpenScene(Base, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(main);
        var sb = new StringBuilder();
        try
        {
            var baseMap = baseScene.GetRootGameObjects().First(g => g.name == "Map").transform;

            // 1. Every tile layer: Base wins, the Common Area desk cells included.
            foreach (var src in baseMap.GetComponentsInChildren<Tilemap>(true))
            {
                var rel = Rel(baseMap, src.transform);
                var dst = mainMap.Find(rel)?.GetComponent<Tilemap>();
                if (!dst) continue;
                src.CompressBounds(); dst.CompressBounds();
                var cells = new System.Collections.Generic.HashSet<Vector3Int>();
                foreach (var c in src.cellBounds.allPositionsWithin) if (src.HasTile(c)) cells.Add(c);
                foreach (var c in dst.cellBounds.allPositionsWithin) if (dst.HasTile(c)) cells.Add(c);
                var diff = cells.Where(c => src.GetTile(c) != dst.GetTile(c) || src.GetTransformMatrix(c) != dst.GetTransformMatrix(c)).ToList();
                if (diff.Count == 0) continue;
                Undo.RegisterCompleteObjectUndo(dst, "Tiles from L4_Base");
                foreach (var c in diff) dst.SetTile(new TileChangeData(c, src.GetTile(c), src.GetColor(c), src.GetTransformMatrix(c)), true);
                sb.AppendLine($"TILES {rel}: {diff.Count}");
            }

            // 2. Workbench -> Kcin's crafting desk (copy his desk as the look, hide the old one).
            var desk = baseMap.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "L4_CraftingDesk");
            var bench = Point(mainMap, "Workbench");
            if (desk && bench)
            {
                var look = Paste(desk.gameObject, mainMap.Find(Rel(baseMap, desk.parent)));
                foreach (var mb in look.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb && !(mb is L4DepthSort) && !(mb is L4PropController)) mb.enabled = false;
                Hide(bench.gameObject);
                Place(bench, look.transform.position, look);
                sb.AppendLine($"Workbench -> Kcin's desk at {look.transform.position}, anchor {bench.Anchor}");
            }

            // 3. Uniform locker -> where Kcin put L4_UniformLocker (same prefab, so just move it).
            var locker = baseMap.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "L4_UniformLocker");
            var uni = Point(mainMap, "Uniform locker");
            if (locker && uni)
            {
                Undo.RecordObject(uni.transform, "Follow Kcin");
                uni.transform.position = locker.position;
                uni.transform.localScale = locker.localScale;
                PrefabUtility.RecordPrefabInstancePropertyModifications(uni.transform);
                Place(uni, uni.transform.position, uni.gameObject);
                sb.AppendLine($"Uniform locker -> {uni.transform.position} scale {uni.transform.localScale.x}, anchor {uni.Anchor}");
            }

            // 4. Kcin's bins work as he built them: F hides, E searches, random pebble/stick.
            int on = 0;
            var area = mainMap.Find("Public Area");
            if (area)
                foreach (var mb in area.GetComponentsInChildren<MonoBehaviour>(true))
                    if (mb && !mb.enabled && (mb is L4BushHiding || mb is L4BushLoot || mb is SearchContainer || mb is InteractablePromptEffect))
                    { Undo.RecordObject(mb, "Bins on"); mb.enabled = true; PrefabUtility.RecordPrefabInstancePropertyModifications(mb); on++; }
            sb.AppendLine($"Public Area bins: {on} scripts back on");

            EditorSceneManager.MarkSceneDirty(main);
            EditorSceneManager.SaveScene(main);
        }
        finally
        {
            EditorSceneManager.CloseScene(baseScene, true);
            SceneManager.SetActiveScene(main);
        }
        File.WriteAllText("Logs/L4FollowKcin.txt", sb.ToString());
        Debug.Log("[L4] Follow Kcin map done + saved -> Logs/L4FollowKcin.txt\n" + sb);
    }

    static L4Point Point(Transform map, string name) => map.GetComponentsInChildren<L4Point>(true).FirstOrDefault(p => p.name == name);

    static void Hide(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true)) { Undo.RecordObject(r, "Hide"); r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        foreach (var c in go.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger)) { Undo.RecordObject(c, "Hide"); c.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
    }

    // Move the point and put its anchor just in front of (below) the furniture's solid collider.
    static void Place(L4Point p, Vector3 at, GameObject furniture)
    {
        Undo.RecordObject(p.transform, "Follow Kcin");
        p.transform.position = at;
        PrefabUtility.RecordPrefabInstancePropertyModifications(p.transform);
        Physics2D.SyncTransforms();
        var solid = furniture.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger && c.enabled).ToArray();
        if (solid.Length == 0) return;
        var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
        Undo.RecordObject(p, "Anchor");
        p.offset = p.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y - 0.35f, 0));
        PrefabUtility.RecordPrefabInstancePropertyModifications(p);
    }

    static GameObject Paste(GameObject src, Transform parent)
    {
        Selection.objects = new UnityEngine.Object[] { src };
        Unsupported.CopyGameObjectsToPasteboard();
        Selection.objects = new UnityEngine.Object[0];
        Unsupported.PasteGameObjectsFromPasteboard();
        var copy = Selection.activeGameObject;
        if (copy.scene != parent.gameObject.scene) SceneManager.MoveGameObjectToScene(copy, parent.gameObject.scene);
        Undo.SetTransformParent(copy.transform, parent, "From L4_Base");
        copy.name = src.name;
        copy.transform.SetLocalPositionAndRotation(src.transform.localPosition, src.transform.localRotation);
        copy.transform.localScale = src.transform.localScale;
        return copy;
    }

    static string Rel(Transform root, Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (var x = t; x && x != root; x = x.parent) parts.Add(x.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}

// Kcin rebuilt L4_Bush.prefab (new internal IDs), so the 12 gameplay bushes in L4_Main lost their
// markers and positions. Re-create them on his new bush, same grid and loot as L4Assembly.
public static class L4RebuildBushes
{
    [MenuItem("L4 Tools/Rebuild 12 Gameplay Bushes On Kcin's Bush")]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var level = UnityEngine.Object.FindFirstObjectByType<L4Level>(FindObjectsInactive.Include);
        var parent = map.Find("Yard/Furniture-Dynamic");
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/L4/Props/L4_Bush.prefab");
        foreach (var old in parent.Cast<Transform>().Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"^Bush \d+$")).ToList())
            Undo.DestroyObjectImmediate(old.gameObject);
        var so = new SerializedObject(level);
        var arr = so.FindProperty("bushes");
        arr.arraySize = 12;
        for (int i = 0; i < 12; i++)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            Undo.RegisterCreatedObjectUndo(go, "Bush");
            go.name = "Bush " + (i + 1);
            go.transform.localPosition = new Vector3(25 + 5 * (i % 4), -8 - 6 * (i / 4), 0);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb is L4BushHiding || mb is L4BushLoot || mb is InteractablePromptEffect || mb is SearchContainer) mb.enabled = false;
            var box = go.GetComponent<SearchContainer>() ?? go.AddComponent<SearchContainer>();
            box.enabled = false;
            var bs = new SerializedObject(box);
            bs.FindProperty("containerName").stringValue = "Bush";
            bs.FindProperty("initializeWithHangers").boolValue = false;
            bs.FindProperty("sections").arraySize = 0;
            var slots = bs.FindProperty("slots");
            slots.arraySize = 4;
            for (int j = 0; j < 4; j++) slots.GetArrayElementAtIndex(j).intValue = j == 0 ? (int)(i % 2 == 0 ? SearchItemType.Stone : SearchItemType.Twig) : 0;
            bs.ApplyModifiedPropertiesWithoutUndo();
            var p = go.AddComponent<L4Point>();
            p.kind = L4Point.Kind.Bush; p.label = "Bush"; p.reach = 1.55f; p.contents = box;
            if (!go.GetComponent<L4DepthSort>()) go.AddComponent<L4DepthSort>();
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            arr.GetArrayElementAtIndex(i).objectReferenceValue = p;
        }
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[L4] Rebuilt 12 gameplay bushes on Kcin's L4_Bush (his F-hide/loot/prompt off). Saved.");
    }
}

// Props from earlier levels bring their own E/Q input (L1 desk, L1 cabinet, L2 toolbox...).
// In L4_Main only L4Level reads E, so switch those off everywhere except Kcin's bins
// (Public Area) and the laundry hiding wardrobe, which keep their own hide/search.
public static class L4OwnInputOff
{
    [MenuItem("L4 Tools/Turn Off Old-Level Input Scripts In L4_Main")]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        foreach (var mb in map.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!mb || !mb.enabled) continue;
            var path = mb.transform.GetHierarchyPath();
            if (path.Contains("/Public Area/") || path.EndsWith("L4_HidingSpot_Wardrobe") || path.Contains("L4_HidingSpot_Wardrobe/")) continue;
            var type = mb.GetType().Name;
            bool off = type == "L1CraftingDesk" || type == "L1SearchableCabinet" || type == "KitchenToolbox" ||
                       type == "L2RoutePoint" || mb is L4BushHiding || mb is L4BushLoot || mb is SearchContainer ||
                       (mb is InteractablePromptEffect && (mb.GetComponent<L4Point>() || mb.GetComponent("L1CraftingDesk")));
            if (!off) continue;
            Undo.RecordObject(mb, "Old input off");
            mb.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
            sb.AppendLine(type + "  " + path);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4OwnInputOff.txt", sb.ToString());
        Debug.Log("[L4] Old-level input scripts off in L4_Main (list in Logs/L4OwnInputOff.txt). Saved.\n" + sb);
    }

    static string GetHierarchyPath(this Transform t)
    {
        var s = t.name;
        for (var x = t.parent; x; x = x.parent) s = x.name + "/" + s;
        return s;
    }
}

public static class L4DiagCommonNorth
{
    [MenuItem("L4 Tools/Diag: Boiler Room North Colliders")]
    static void Run()
    {
        var v = SceneView.lastActiveSceneView;
        if (v) v.LookAt(new Vector3(0f, -36.5f, 0), v.rotation, 4.5f);
        Physics2D.SyncTransforms();
        var area = new Rect(-7f, -39.5f, 16f, 6f);
        var sb = new StringBuilder();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (!c.enabled || !c.gameObject.activeInHierarchy) continue;
            var b = c.bounds;
            if (!area.Overlaps(new Rect(b.min.x, b.min.y, b.size.x, b.size.y))) continue;
            var path = c.transform.name; for (var x = c.transform.parent; x; x = x.parent) path = x.name + "/" + path;
            sb.AppendLine($"{(c.isTrigger ? "trigger" : "SOLID  ")} {c.GetType().Name,-22} layer={LayerMask.LayerToName(c.gameObject.layer),-10} {path}  bounds=({b.min.x:0.00},{b.min.y:0.00})-({b.max.x:0.00},{b.max.y:0.00})");
        }
        var main = SceneManager.GetActiveScene();
        var map = main.GetRootGameObjects().First(g => g.name == "Map").transform;
        foreach (var tm in map.GetComponentsInChildren<Tilemap>(true))
        {
            var cells = new List<string>();
            for (int y = -40; y <= -33; y++) for (int x = -7; x <= 8; x++)
                if (tm.HasTile(new Vector3Int(x, y, 0))) cells.Add($"({x},{y})");
            if (cells.Count == 0) continue;
            var path = tm.transform.name; for (var x = tm.transform.parent; x && x != map; x = x.parent) path = x.name + "/" + path;
            sb.AppendLine($"TILES {path} [{(tm.GetComponent<TilemapCollider2D>() ? "collider" : "no collider")}]: {string.Join(" ", cells)}");
        }
        File.WriteAllText("Logs/L4DiagCommonNorth.txt", sb.ToString());
        Debug.Log("[L4] Common Area north diag -> Logs/L4DiagCommonNorth.txt");
    }
}

// Furniture painted against a wall (bookshelf, clock...) has its top tile in the wall-face rows.
// Furniture-Low carries a collider, so that top tile sticks out into the corridor on the other
// side of the wall and blocks walking. Move only those wall-row tiles to Furniture-High (no
// collider, same look); the furniture still blocks at its base.
public static class L4FurnitureTopsOffCorridor
{
    [MenuItem("L4 Tools/Fix Furniture Tops Blocking Corridors")]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        foreach (Transform room in map)
        {
            var wall = room.Find("Wall")?.GetComponent<Tilemap>();
            var low = room.Find("Furniture-Low")?.GetComponent<Tilemap>();
            var high = room.Find("Furniture-High")?.GetComponent<Tilemap>();
            if (!wall || !low || !high) continue;
            low.CompressBounds();
            var moved = new List<Vector3Int>();
            foreach (var c in low.cellBounds.allPositionsWithin)
            {
                if (!low.HasTile(c) || !wall.HasTile(c) || high.HasTile(c)) continue;
                moved.Add(c);
            }
            if (moved.Count == 0) continue;
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { low, high }, "Furniture tops off corridor");
            foreach (var c in moved)
            {
                high.SetTile(new TileChangeData(c, low.GetTile(c), low.GetColor(c), low.GetTransformMatrix(c)), true);
                low.SetTile(c, null);
            }
            sb.AppendLine($"{room.name}: {moved.Count} tiles -> Furniture-High  {string.Join(" ", moved.Select(c => $"({c.x},{c.y})"))}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4FurnitureTops.txt", sb.ToString());
        Debug.Log("[L4] Furniture tops moved off wall rows (saved):\n" + sb);
    }
}

// Second try for the furniture tops: moving them to Furniture-High changed their draw order
// (that layer is drawn above doors/characters), which split the bookshelf around an open door.
// Put them back on Furniture-Low (same look and order as the rest of the furniture) and only
// switch off those cells' collision.
public static class L4FurnitureTopsNoCollision
{
    [MenuItem("L4 Tools/Fix Furniture Tops: Back To Low, No Collision")]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        foreach (Transform room in map)
        {
            var wall = room.Find("Wall")?.GetComponent<Tilemap>();
            var low = room.Find("Furniture-Low")?.GetComponent<Tilemap>();
            var high = room.Find("Furniture-High")?.GetComponent<Tilemap>();
            if (!wall || !low || !high) continue;
            var cells = new List<Vector3Int>();
            // tops moved earlier: on Furniture-High inside the wall rows, nothing on Furniture-Low there
            foreach (var line in File.Exists("Logs/L4FurnitureTops.txt") ? File.ReadAllLines("Logs/L4FurnitureTops.txt") : new string[0])
                if (line.StartsWith(room.name + ":"))
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(line, @"\((-?\d+),(-?\d+)\)"))
                        cells.Add(new Vector3Int(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), 0));
            // plus any top still on Furniture-Low inside the wall rows
            low.CompressBounds();
            foreach (var c in low.cellBounds.allPositionsWithin) if (low.HasTile(c) && wall.HasTile(c) && !cells.Contains(c)) cells.Add(c);
            if (cells.Count == 0) continue;
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { low, high }, "Furniture tops no collision");
            foreach (var c in cells)
            {
                if (!low.HasTile(c) && high.HasTile(c))
                {
                    low.SetTile(new TileChangeData(c, high.GetTile(c), high.GetColor(c), high.GetTransformMatrix(c)), true);
                    high.SetTile(c, null);
                }
                low.SetColliderType(c, Tile.ColliderType.None);
            }
            low.GetComponent<TilemapCollider2D>()?.ProcessTilemapChanges();
            sb.AppendLine($"{room.name}: {cells.Count} top tiles on Furniture-Low, collision off  {string.Join(" ", cells.Select(c => $"({c.x},{c.y})"))}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4FurnitureTops2.txt", sb.ToString());
        Debug.Log("[L4] Furniture tops back on Furniture-Low without collision (saved):\n" + sb);
    }
}

public static class L4DiagWorkbench
{
    [MenuItem("L4 Tools/Diag: Workbench")]
    static void Run()
    {
        var sb = new StringBuilder();
        foreach (var p in UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(p => p.kind == L4Point.Kind.Desk))
        {
            sb.AppendLine($"Desk point '{p.name}' active={p.isActiveAndEnabled} pos={p.transform.position} anchor={p.Anchor} reach={p.reach}");
            foreach (var h in Physics2D.OverlapPointAll(p.Anchor)) sb.AppendLine($"   at anchor: {h.name} trigger={h.isTrigger}");
            foreach (var from in new[] { p.Anchor + Vector2.down * 0.8f, p.Anchor + Vector2.down * 1.5f, p.Anchor + Vector2.left * 1.2f, p.Anchor + Vector2.right * 1.2f })
            {
                var hits = Physics2D.LinecastAll(from, p.Anchor).Where(h => !h.collider.isTrigger).Select(h => h.collider.name);
                var stand = Physics2D.OverlapPointAll(from).Where(h => !h.isTrigger).Select(h => h.name);
                sb.AppendLine($"   from {from}: blocked by [{string.Join(",", hits)}], standing spot solid [{string.Join(",", stand)}]");
            }
        }
        var desk = GameObject.Find("Map/Common Area/Furniture-Low/L4_CraftingDesk");
        if (desk) foreach (var r in desk.GetComponentsInChildren<SpriteRenderer>(true)) sb.AppendLine($"Kcin desk sprite {r.name} enabled={r.enabled} bounds={r.bounds.min}-{r.bounds.max}");
        File.WriteAllText("Logs/L4DiagWorkbench.txt", sb.ToString());
        Debug.Log("[L4] Workbench diag:\n" + sb);
    }
}

public static class L4WorkbenchAnchorKcin
{
    // Kcin's desk (the Level 1 desk tiles) has its collision on row y=-33 and a stool in front.
    // The old anchor sat inside that collision row, so the line check always failed.
    // Put it on the desk top row just above the collision: reachable from the north and sides.
    [MenuItem("L4 Tools/Fix Workbench Anchor On Kcin Desk")]
    static void Run()
    {
        var p = UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(x => x.kind == L4Point.Kind.Desk);
        Undo.RecordObject(p, "Workbench anchor");
        p.offset = p.transform.InverseTransformPoint(new Vector3(4.5f, -31.85f, 0));
        p.reach = 2.2f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(p);
        EditorSceneManager.MarkSceneDirty(p.gameObject.scene);
        EditorSceneManager.SaveScene(p.gameObject.scene);
        Debug.Log($"[L4] Workbench anchor now {p.Anchor} (saved)");
    }
}

// Occlusion pass (plan from Logs/L4OcclusionPlan.json, worked out from the tile layers):
// 1) floor furniture painted on Furniture-High (always drawn over the player) -> Furniture-Dynamic,
//    which sorts by the furniture's base row, so standing in front shows the player in front;
// 2) walkable cells inside a furniture footprint (all but each column's top row) get a collision
//    cell, so the player can no longer walk into sofas/tables and vanish inside them.
public static class L4OcclusionFix
{
    [Serializable] class Plan { public List<Conv> convert; public List<Blk> block; }
    [Serializable] class Conv { public string room, layer; public List<int> cells; }
    [Serializable] class Blk { public string room; public int x, y; }

    [MenuItem("L4 Tools/Fix Occlusion (furniture layers + footprints)")]
    static void Run()
    {
        var raw = MiniJSON(File.ReadAllText("Logs/L4OcclusionPlan.json"));
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var red = map.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == "Furniture-Collision")
                     .SelectMany(t => { t.CompressBounds(); var l = new List<TileBase>(); foreach (var c in t.cellBounds.allPositionsWithin) if (t.HasTile(c)) { l.Add(t.GetTile(c)); break; } return l; }).FirstOrDefault();
        var sb = new StringBuilder();
        foreach (var (room, layer, cells) in raw.Item1)
        {
            var src = map.Find(room + "/" + layer)?.GetComponent<Tilemap>();
            var dst = map.Find(room + "/Furniture-Dynamic")?.GetComponent<Tilemap>();
            if (!src || !dst) { sb.AppendLine($"skip {room}/{layer}: layer missing"); continue; }
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { src, dst }, "Occlusion fix");
            int n = 0;
            foreach (var c in cells)
            {
                if (dst.HasTile(c) || !src.HasTile(c)) continue;
                dst.SetTile(new TileChangeData(c, src.GetTile(c), src.GetColor(c), src.GetTransformMatrix(c)), true);
                src.SetTile(c, null); n++;
            }
            sb.AppendLine($"{room}: {n} tiles {layer} -> Furniture-Dynamic");
        }
        foreach (var g in raw.Item2.GroupBy(b => b.Item1))
        {
            var col = map.Find(g.Key + "/Furniture-Collision")?.GetComponent<Tilemap>();
            if (!col || !red) { sb.AppendLine($"skip blocks in {g.Key}: no Furniture-Collision"); continue; }
            Undo.RegisterCompleteObjectUndo(col, "Occlusion fix");
            foreach (var b in g) col.SetTile(b.Item2, red);
            sb.AppendLine($"{g.Key}: {g.Count()} footprint cells now solid");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4OcclusionFix.txt", sb.ToString());
        Debug.Log("[L4] Occlusion fix applied (saved):\n" + sb);
    }

    [MenuItem("L4 Tools/Undo Occlusion Fix", false, -100)]
    static void Undo_()
    {
        var raw = MiniJSON(File.ReadAllText("Logs/L4OcclusionPlan.json"));
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        foreach (var (room, layer, cells) in raw.Item1)
        {
            var src = map.Find(room + "/" + layer)?.GetComponent<Tilemap>();
            var dst = map.Find(room + "/Furniture-Dynamic")?.GetComponent<Tilemap>();
            if (!src || !dst) continue;
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { src, dst }, "Undo occlusion fix");
            int n = 0;
            foreach (var c in cells)
            {
                if (!dst.HasTile(c) || src.HasTile(c)) continue;
                src.SetTile(new TileChangeData(c, dst.GetTile(c), dst.GetColor(c), dst.GetTransformMatrix(c)), true);
                dst.SetTile(c, null); n++;
            }
            sb.AppendLine($"{room}: {n} tiles back to {layer}");
        }
        foreach (var g in raw.Item2.GroupBy(b => b.Item1))
        {
            var col = map.Find(g.Key + "/Furniture-Collision")?.GetComponent<Tilemap>();
            if (!col) continue;
            Undo.RegisterCompleteObjectUndo(col, "Undo occlusion fix");
            foreach (var b in g) col.SetTile(b.Item2, null);
            sb.AppendLine($"{g.Key}: {g.Count()} added collision cells removed");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4OcclusionUndo.txt", sb.ToString());
        Debug.Log("[L4] Occlusion fix undone (saved):\n" + sb);
    }

    // Tiny parser for the fixed plan format (Unity's JsonUtility cannot read nested arrays).
    static (List<(string, string, List<Vector3Int>)>, List<(string, Vector3Int)>) MiniJSON(string json)
    {
        var conv = new List<(string, string, List<Vector3Int>)>();
        var blk = new List<(string, Vector3Int)>();
        int ci = json.IndexOf("\"convert\""), bi = json.IndexOf("\"block\"");
        string convPart = json.Substring(ci, bi - ci), blkPart = json.Substring(bi);
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(convPart, "\\[\"([^\"]+)\", \"([^\"]+)\", \\[((?:\\[-?\\d+, -?\\d+\\](?:, )?)+)\\]\\]"))
        {
            var cells = System.Text.RegularExpressions.Regex.Matches(m.Groups[3].Value, "\\[(-?\\d+), (-?\\d+)\\]").Cast<System.Text.RegularExpressions.Match>()
                .Select(c => new Vector3Int(int.Parse(c.Groups[1].Value), int.Parse(c.Groups[2].Value), 0)).ToList();
            conv.Add((m.Groups[1].Value, m.Groups[2].Value, cells));
        }
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(blkPart, "\\[\"([^\"]+)\", \\[(-?\\d+), (-?\\d+)\\]\\]"))
            blk.Add((m.Groups[1].Value, new Vector3Int(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), 0)));
        return (conv, blk);
    }
}

public static class L4DiagBoiler
{
    // Read-only: works in Play mode too. Reachability of the boiler-room points and what their looks are bound to.
    [MenuItem("L4 Tools/Diag: Boiler Room Points", false, -99)]
    static void Run()
    {
        var sb = new StringBuilder();
        var l = UnityEngine.Object.FindFirstObjectByType<L4Level>();
        foreach (var p in UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsSortMode.None)
                     .Where(p => p.kind == L4Point.Kind.Tools || p.kind == L4Point.Kind.Panel))
        {
            sb.AppendLine($"{p.name} kind={p.kind} pos={p.transform.position} anchor={p.Anchor} used={p.used} contents={(p.contents ? string.Join(",", Enumerable.Range(0, 4).Select(i => p.contents.GetSlot(i))) : "none")}");
            var pc = p.GetComponent<L4PropController>();
            sb.AppendLine($"   own L4PropController: {(pc ? pc.CurrentState.ToString() : "none")}, visible renderers: {p.GetComponentsInChildren<SpriteRenderer>(true).Count(r => r.enabled && r.gameObject.activeInHierarchy)}");
        }
        foreach (var name in new[] { "L4_ToolCabinet", "L4_PowerBox", "Boiler", "Power box", "Tool cabinet" })
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == name))
            {
                var pc = t.GetComponent<L4PropController>();
                sb.AppendLine($"object {name} at {t.position}: prop state={(pc ? pc.CurrentState.ToString() : "-")}, children active=[{string.Join(",", t.Cast<Transform>().Where(c => c.gameObject.activeSelf).Select(c => c.name))}]");
            }
        if (l) sb.AppendLine($"level: PanelOpen={l.PanelOpen} PowerOff={l.PowerOff}");
        File.WriteAllText("Logs/L4DiagBoiler.txt", sb.ToString());
        Debug.Log("[L4] Boiler diag:\n" + sb);
    }
}

public static class L4BoilerFix
{
    // Power box: Kcin hangs it on the north wall, so its old anchor sat inside the wall rows (out of
    // reach, line blocked by the wall). Put the anchor on the first floor row under it.
    // Tool cabinet: the point lived on a hidden placeholder, so the cabinet never showed "Open".
    // Move the point and its contents onto Kcin's L4_ToolCabinet and remove the placeholder.
    [MenuItem("L4 Tools/Fix Boiler Room Points", false, -98)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var room = scene.GetRootGameObjects().First(g => g.name == "Map").transform.Find("Boiler Room");
        var sb = new StringBuilder();
        var points = room.GetComponentsInChildren<L4Point>(true);
        var panel = points.FirstOrDefault(p => p.kind == L4Point.Kind.Panel);
        if (panel)
        {
            Undo.RecordObject(panel, "Power box anchor");
            panel.offset = panel.transform.InverseTransformPoint(new Vector3(panel.transform.position.x, -40.6f, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
            sb.AppendLine($"Power box anchor -> {panel.Anchor}");
        }
        var tools = points.FirstOrDefault(p => p.kind == L4Point.Kind.Tools);
        var cab = room.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "L4_ToolCabinet" && !t.GetComponent<L4Point>());
        if (tools && cab)
        {
            var go = cab.gameObject;
            var box = go.GetComponent<SearchContainer>() ?? Undo.AddComponent<SearchContainer>(go);
            EditorUtility.CopySerialized(tools.contents, box);
            box.enabled = false;
            var p = Undo.AddComponent<L4Point>(go);
            EditorUtility.CopySerialized(tools, p);
            p.contents = box;
            Physics2D.SyncTransforms();
            var solid = go.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger && c.enabled).ToArray();
            float bottom = solid.Length > 0 ? solid.Min(c => c.bounds.min.y) : go.transform.position.y - 0.6f;
            float x = solid.Length > 0 ? solid.Average(c => c.bounds.center.x) : go.transform.position.x;
            p.offset = go.transform.InverseTransformPoint(new Vector3(x, Mathf.Min(bottom - 0.35f, -40.6f), 0));
            var pc = go.GetComponent<L4PropController>();
            if (pc) pc.TrySetState(L4PropState.Closed);
            PrefabUtility.RecordPrefabInstancePropertyModifications(p);
            PrefabUtility.RecordPrefabInstancePropertyModifications(box);
            var old = tools.gameObject;
            Undo.RecordObject(go, "Rename"); go.name = "Tool cabinet";
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            Undo.DestroyObjectImmediate(old);
            sb.AppendLine($"Tool cabinet point now on Kcin's cabinet at {go.transform.position}, anchor {p.Anchor}; placeholder removed");
        }
        else sb.AppendLine($"tool cabinet: point={(tools ? "ok" : "missing")} kcin cabinet={(cab ? "ok" : "missing")}");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4BoilerFix.txt", sb.ToString());
        Debug.Log("[L4] Boiler room fix (saved):\n" + sb);
    }
}

public static class L4DiagDoors
{
    [MenuItem("L4 Tools/Diag: Doors", false, -97)]
    static void Run()
    {
        var sb = new StringBuilder();
        var map = SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "Map").transform;
        var wall = map.Find("Wall").GetComponent<Tilemap>();
        var ground = map.Find("Ground").GetComponent<Tilemap>();
        foreach (var d in UnityEngine.Object.FindObjectsByType<L4Door>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var c = wall.WorldToCell(d.transform.position);
            var path = d.name; for (var x = d.transform.parent; x && x != map; x = x.parent) path = x.name + "/" + path;
            sb.AppendLine($"{path} world={d.transform.position} cell={c} wall={wall.HasTile(c)} ground={ground.HasTile(c)} locked={d.IsLocked}");
        }
        var baseScene = EditorSceneManager.OpenScene("Assets/Scenes/L4_Base.unity", OpenSceneMode.Additive);
        try
        {
            foreach (var d in baseScene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Door>(true)))
                sb.AppendLine($"BASE {d.transform.parent.name}/{d.name} world={d.transform.position}");
        }
        finally { EditorSceneManager.CloseScene(baseScene, true); }
        File.WriteAllText("Logs/L4DiagDoors.txt", sb.ToString());
        Debug.Log("[L4] Doors:\n" + sb);
    }
}

public static class L4DiagRuntimeSort
{
    // Read-only, meant for Play mode: actual sorting orders and the bookshelf-top collision state.
    [MenuItem("L4 Tools/Diag: Runtime Sorting + Tops", false, -96)]
    static void Run()
    {
        var sb = new StringBuilder();
        var map = SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "Map").transform;
        foreach (var room in new[] { "Common Area", "Boys’ Dorm", "Girls’ Dorm", "Boiler Room" })
            foreach (var layer in new[] { "Wall", "Furniture-Low", "Decorations-Low", "Furniture-High", "Decorations-High" })
            {
                var r = map.Find(room + "/" + layer)?.GetComponent<TilemapRenderer>();
                if (r) sb.AppendLine($"{room}/{layer}: layer={r.sortingLayerName} order={r.sortingOrder}");
            }
        foreach (var d in UnityEngine.Object.FindObjectsByType<L4Door>(FindObjectsSortMode.None))
        {
            var g = d.GetComponent<UnityEngine.Rendering.SortingGroup>();
            var sr = d.GetComponentInChildren<SpriteRenderer>();
            sb.AppendLine($"door {d.transform.parent.name}/{d.name} at {d.transform.position}: group={(g ? g.sortingLayerName + " " + g.sortingOrder : "none")} sprite={(sr ? sr.sortingLayerName + " " + sr.sortingOrder : "-")} open={d.IsOpen}");
        }
        foreach (var pl in UnityEngine.Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
        {
            var g = pl.GetComponent<UnityEngine.Rendering.SortingGroup>();
            sb.AppendLine($"player {pl.name} at {pl.transform.position}: group={(g ? g.sortingLayerName + " " + g.sortingOrder : "none")}");
        }
        foreach (var room in new[] { "Common Area", "Boiler Room", "Kitchen", "Office" })
        {
            var tm = map.Find(room + "/Furniture-Low")?.GetComponent<Tilemap>();
            var wall = map.Find(room + "/Wall")?.GetComponent<Tilemap>();
            if (!tm || !wall) continue;
            tm.CompressBounds();
            foreach (var c in tm.cellBounds.allPositionsWithin)
                if (tm.HasTile(c) && wall.HasTile(c))
                {
                    var hit = Physics2D.OverlapPointAll(tm.GetCellCenterWorld(c)).Where(h => !h.isTrigger).Select(h => h.name);
                    sb.AppendLine($"top {room} {c}: colliderType={tm.GetColliderType(c)} solid here=[{string.Join(",", hit)}]");
                }
        }
        File.WriteAllText("Logs/L4DiagRuntime.txt", sb.ToString());
        Debug.Log("[L4] runtime sort diag written");
    }
}

// Third and lasting fix for furniture tops in the wall rows: per-cell collider overrides are reset
// when the tilemap refreshes in Play, so move those cells to a sibling tilemap without a collider.
// Its name still contains "Furniture-Low", so room sorting gives it exactly Furniture-Low's order.
public static class L4FurnitureTopsOwnLayer
{
    public const string Name = "Furniture-Low (wall tops, no collision)";

    [MenuItem("L4 Tools/Fix Furniture Tops: Own Layer Without Collision", false, -95)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        foreach (Transform room in map)
        {
            var wall = room.Find("Wall")?.GetComponent<Tilemap>();
            var low = room.Find("Furniture-Low")?.GetComponent<Tilemap>();
            if (!wall || !low) continue;
            low.CompressBounds();
            var cells = new List<Vector3Int>();
            foreach (var c in low.cellBounds.allPositionsWithin) if (low.HasTile(c) && wall.HasTile(c)) cells.Add(c);
            if (cells.Count == 0) continue;
            var tops = room.Find(Name)?.GetComponent<Tilemap>();
            if (!tops)
            {
                var go = new GameObject(Name, typeof(Tilemap), typeof(TilemapRenderer));
                Undo.RegisterCreatedObjectUndo(go, "Furniture tops layer");
                go.layer = low.gameObject.layer;
                go.transform.SetParent(room, false);
                go.transform.SetSiblingIndex(low.transform.GetSiblingIndex() + 1);
                go.transform.localPosition = low.transform.localPosition;
                tops = go.GetComponent<Tilemap>();
                tops.tileAnchor = low.tileAnchor;
                tops.orientation = low.orientation;
                var src = low.GetComponent<TilemapRenderer>();
                var dst = go.GetComponent<TilemapRenderer>();
                dst.sharedMaterial = src.sharedMaterial;
                dst.sortingLayerID = src.sortingLayerID;
                dst.sortingOrder = src.sortingOrder;
                dst.mode = src.mode;
                dst.sortOrder = src.sortOrder;
            }
            Undo.RegisterCompleteObjectUndo(new UnityEngine.Object[] { low, tops }, "Furniture tops layer");
            foreach (var c in cells)
            {
                tops.SetTile(new TileChangeData(c, low.GetTile(c), low.GetColor(c), low.GetTransformMatrix(c)), true);
                low.SetTile(c, null);
            }
            sb.AppendLine($"{room.name}: {cells.Count} wall-row furniture tiles -> '{Name}'");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4FurnitureTops3.txt", sb.ToString());
        Debug.Log("[L4] Furniture tops moved to their own layer (saved):\n" + sb);
    }
}

// Depth rule asked for: player further down (south) than a piece of furniture -> player drawn on top;
// player further up (north, behind it) -> furniture drawn on top. Furniture-Low is always under the
// player and Furniture-High always over it, so pieces where the wrong case can happen (plan in
// Logs/L4SortPlan.txt) move to Furniture-Dynamic, which sorts each piece by its base row.
// Collision stays exactly as it was: cells that were on the (colliding) Furniture-Low layer get a
// Furniture-Collision cell; wall-row tops and Furniture-High pieces had none and get none.
public static class L4DepthSortFurniture
{
    [MenuItem("L4 Tools/Sort Furniture By Depth (person below shows on top)", false, -94)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var red = map.GetComponentsInChildren<Tilemap>(true).Where(t => t.name == "Furniture-Collision")
                     .Select(t => { t.CompressBounds(); foreach (var c in t.cellBounds.allPositionsWithin) if (t.HasTile(c)) return t.GetTile(c); return null; })
                     .FirstOrDefault(t => t != null);
        var sb = new StringBuilder();
        foreach (var line in File.ReadAllLines("Logs/L4SortPlan.txt", Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split('|');
            var room = map.Find(parts[0]);
            if (!room) { sb.AppendLine("room missing: " + parts[0]); continue; }
            var dyn = room.Find("Furniture-Dynamic")?.GetComponent<Tilemap>();
            var col = room.Find("Furniture-Collision")?.GetComponent<Tilemap>();
            var sources = new[] { "Furniture-Low", L4FurnitureTopsOwnLayer.Name, "Furniture-High", "Decorations-High" }
                .Select(n => room.Find(n)?.GetComponent<Tilemap>()).Where(t => t).ToArray();
            if (!dyn) { sb.AppendLine("no Furniture-Dynamic in " + parts[0]); continue; }
            Undo.RegisterCompleteObjectUndo(sources.Cast<UnityEngine.Object>().Append(dyn).Append(col).Where(o => o).ToArray(), "Depth sort furniture");
            int moved = 0, solid = 0;
            foreach (var xy in parts[2].Split(';'))
            {
                var v = xy.Split(',');
                var c = new Vector3Int(int.Parse(v[0]), int.Parse(v[1]), 0);
                var src = sources.FirstOrDefault(t => t.HasTile(c));
                if (!src || dyn.HasTile(c)) continue;
                dyn.SetTile(new TileChangeData(c, src.GetTile(c), src.GetColor(c), src.GetTransformMatrix(c)), true);
                bool collided = src.name == "Furniture-Low";
                src.SetTile(c, null); moved++;
                if (collided && col && red && !col.HasTile(c)) { col.SetTile(c, red); solid++; }
            }
            sb.AppendLine($"{parts[0]} {parts[1]} piece: {moved} tiles -> Furniture-Dynamic, {solid} collision cells kept");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4SortFix.txt", sb.ToString());
        Debug.Log("[L4] Furniture depth sorting (saved):\n" + sb);
    }
}

// Props standing against a wall (power box, cabinets, boiler...) can carry solid colliders that
// reach up into the wall-face rows, which are walkable from the corridor on the other side of the
// wall. Trim those colliders to stop at the bottom of the wall face; a collider that lies entirely
// in the wall rows (wall-mounted box) is switched off - the wall base already blocks from the room.
public static class L4TrimWallPropColliders
{
    [MenuItem("L4 Tools/Trim Prop Colliders Poking Into Walls", false, -93)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var faces = map.Cast<Transform>().Select(r => r.Find("Wall")?.GetComponent<Tilemap>()).Where(t => t).ToArray();
        var sb = new StringBuilder();
        foreach (var box in map.GetComponentsInChildren<BoxCollider2D>(true))
        {
            if (!box.enabled || box.isTrigger || box.GetComponentInParent<L4Door>() || box.GetComponent<L4Point>() && false) continue;
            var b = box.bounds;
            float faceBottom = float.PositiveInfinity;
            foreach (var f in faces)
            {
                var lo = f.WorldToCell(b.min); var hi = f.WorldToCell(b.max);
                for (int x = lo.x; x <= hi.x; x++) for (int y = lo.y; y <= hi.y; y++)
                {
                    var c = new Vector3Int(x, y, 0);
                    if (!f.HasTile(c)) continue;
                    float cb = f.CellToWorld(c).y;
                    if (cb < b.max.y - 0.01f) faceBottom = Mathf.Min(faceBottom, cb);
                }
            }
            if (float.IsPositiveInfinity(faceBottom)) continue;
            var path = box.name; for (var x = box.transform.parent; x && x != map; x = x.parent) path = x.name + "/" + path;
            Undo.RecordObject(box, "Trim wall prop collider");
            if (b.min.y >= faceBottom - 0.05f)
            {
                box.enabled = false;
                sb.AppendLine($"OFF   {path}: collider {b.min.y:0.00}..{b.max.y:0.00} lies in the wall rows");
            }
            else
            {
                float sy = Mathf.Abs(box.transform.lossyScale.y);
                float newH = (faceBottom - b.min.y) / sy;
                float bottomLocal = box.offset.y - box.size.y * .5f;
                box.size = new Vector2(box.size.x, newH);
                box.offset = new Vector2(box.offset.x, bottomLocal + newH * .5f);
                sb.AppendLine($"TRIM  {path}: top {b.max.y:0.00} -> {faceBottom:0.00}");
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(box);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4TrimColliders.txt", sb.ToString());
        Debug.Log("[L4] Wall prop colliders trimmed (saved):\n" + sb);
    }
}

// L4DynamicFurniture sorts every group of edge-connected cells by the group's lowest row. A moved
// piece that touches other dynamic furniture (bookshelf next to an armchair) was merged with it and
// sorted by the armchair's row, hiding a player who stands in front of the bookshelf. Give each such
// piece its own dynamic layer so it sorts by its own base row.
public static class L4SeparateDynamicPieces
{
    [MenuItem("L4 Tools/Separate Touching Dynamic Pieces", false, -92)]
    static void Run()
    {
        var scene = SceneManager.GetActiveScene();
        var map = scene.GetRootGameObjects().First(g => g.name == "Map").transform;
        var sb = new StringBuilder();
        int n = 0;
        foreach (var line in File.ReadAllLines("Logs/L4SortPlan.txt", Encoding.UTF8))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var parts = line.Split('|');
            var room = map.Find(parts[0]);
            var dyn = room ? room.Find("Furniture-Dynamic")?.GetComponent<Tilemap>() : null;
            if (!dyn) continue;
            var cells = new HashSet<Vector3Int>(parts[2].Split(';').Select(s => { var v = s.Split(','); return new Vector3Int(int.Parse(v[0]), int.Parse(v[1]), 0); }));
            cells.RemoveWhere(c => !dyn.HasTile(c));
            if (cells.Count == 0) continue;
            var dirs = new[] { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
            bool touches = cells.Any(c => dirs.Any(d => !cells.Contains(c + d) && dyn.HasTile(c + d)));
            if (!touches) continue;
            n++;
            var go = new GameObject($"Furniture-Dynamic (separate {n})", typeof(Tilemap), typeof(TilemapRenderer));
            Undo.RegisterCreatedObjectUndo(go, "Separate dynamic piece");
            go.layer = dyn.gameObject.layer;
            go.transform.SetParent(room, false);
            go.transform.SetSiblingIndex(dyn.transform.GetSiblingIndex() + 1);
            go.transform.localPosition = dyn.transform.localPosition;
            var tm = go.GetComponent<Tilemap>();
            tm.tileAnchor = dyn.tileAnchor; tm.orientation = dyn.orientation;
            var src = dyn.GetComponent<TilemapRenderer>(); var dst = go.GetComponent<TilemapRenderer>();
            dst.sharedMaterial = src.sharedMaterial; dst.sortingLayerID = src.sortingLayerID; dst.sortingOrder = src.sortingOrder;
            dst.mode = src.mode; dst.sortOrder = src.sortOrder;
            go.AddComponent<L4DynamicFurniture>();
            Undo.RegisterCompleteObjectUndo(dyn, "Separate dynamic piece");
            foreach (var c in cells)
            {
                tm.SetTile(new TileChangeData(c, dyn.GetTile(c), dyn.GetColor(c), dyn.GetTransformMatrix(c)), true);
                dyn.SetTile(c, null);
            }
            sb.AppendLine($"{parts[0]} {parts[1]} piece ({cells.Count} tiles) touched other furniture -> {go.name}");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L4SeparatePieces.txt", sb.ToString());
        Debug.Log("[L4] Touching dynamic pieces separated (saved):\n" + sb);
    }
}

public static class L4DiagOpenDormDoors
{
    // Play mode only: opens the two dorm doors onto the common area and moves the Scene view there.
    [MenuItem("L4 Tools/Diag: Open Dorm Doors (Play)", false, -91)]
    static void Run()
    {
        var sb = new StringBuilder();
        foreach (var d in UnityEngine.Object.FindObjectsByType<L4Door>(FindObjectsSortMode.None).Where(d => d.transform.parent.name.Contains("Dorm")))
        {
            d.TrySetOpen(true);
            sb.AppendLine($"{d.transform.parent.name} door open={d.IsOpen}");
        }
        var v = SceneView.lastActiveSceneView;
        if (v) v.LookAt(new Vector3(0.5f, -26f, 0), v.rotation, 3.2f);
        Debug.Log("[L4] dorm doors opened:\n" + sb);
    }
}

public static class L4DiagDoorLayers
{
    // Play mode only: opens every unlocked door and checks who is drawn on top around it.
    [MenuItem("L4 Tools/Diag: Door vs Person Layers (Play)", false, -90)]
    static void Run()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[L4] Enter Play mode first."); return; }
        var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        var update = typeof(L4DepthSort).GetMethod("UpdateOrder", flags);
        var player = UnityEngine.Object.FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None).First(p => p.isActiveAndEnabled);
        var sorter = player.GetComponentInChildren<L4DepthSort>();
        var group = sorter.GetComponent<UnityEngine.Rendering.SortingGroup>();
        var foot = (Transform)typeof(L4DepthSort).GetField("groundPoint", flags).GetValue(sorter);
        Vector3 home = player.transform.position;
        var sb = new StringBuilder();
        int bad = 0;
        foreach (var d in UnityEngine.Object.FindObjectsByType<L4Door>(FindObjectsSortMode.None).OrderByDescending(d => d.transform.position.y))
        {
            if (!d.TrySetOpen(true)) { sb.AppendLine($"{d.transform.parent.name}/{d.name} locked, skipped"); continue; }
            var ds = d.GetComponent<L4DepthSort>();
            update.Invoke(ds, null);
            int door = d.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder;
            var leaf = d.GetComponentInChildren<SpriteRenderer>().bounds;
            sb.AppendLine($"{d.transform.parent.name}/{d.name} {(Vector2)d.transform.position} door={door} raised={ds.depthBias:F2} leaf x {leaf.min.x:F1}..{leaf.max.x:F1}");
            foreach (float dx in new[] { -0.7f, 0f, 0.9f })
                foreach (float dy in new[] { -1.5f, -0.9f, -0.5f, -0.2f, 0.5f, 1.2f })
                {
                    Vector3 want = d.transform.position + new Vector3(dx, dy);
                    player.transform.position += new Vector3(want.x - foot.position.x, want.y - foot.position.y);
                    update.Invoke(sorter, null);
                    bool onTop = group.sortingOrder > door;
                    if (onTop != dy < 0) { bad++; sb.AppendLine($"   WRONG at dx={dx} dy={dy}: person={group.sortingOrder}"); }
                }
        }
        // Leave the player at the right edge of the left dorm door, where the leaf used to cover the head.
        player.transform.position = home;
        var spot = new Vector3(-1.9f, -26.4f);
        player.transform.position += new Vector3(spot.x - foot.position.x, spot.y - foot.position.y);
        sb.AppendLine($"wrong: {bad}");
        File.WriteAllText("Logs/L4DoorLayers.txt", sb.ToString());
        Debug.Log("[L4] door layers:\n" + sb);
    }
}
