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
