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

// Brings the map group's latest L4_Base into L4_Main without rebuilding L4_Main.
// Step 1 (Report) writes Logs/L4SyncReport.txt: per room and tile layer, how many cells differ,
// and which prefabs Base has that Main does not. Nothing is changed.
// Step 2 (Apply) copies every tile layer under Map from Base (Base wins), and copies Base's new
// furniture prefabs (with their transforms) into the same room/layer in Main. Gameplay objects
// (L4 Gameplay, NPCs, players, L4Point markers) stay as they are. Does not save.
public static class L4SyncBase
{
    const string Base = "Assets/Scenes/L4_Base.unity";
    const string Main = "Assets/Scenes/L4_Main.unity";

    // The Level 1 crafting desk replaced the map table in L4_Main (user's choice); keep those cells.
    static readonly string[] DeskLayers = { "Furniture-High", "Furniture-Dynamic", "Decorations-High", "Furniture-Collision" };

    // Base prefab -> existing L4_Main gameplay object to move onto it instead of copying a duplicate.
    // "proxy:" means: copy Base's prefab as the visual, move the L4_Main point there and hide its old look.
    static readonly Dictionary<string, string> Rebind = new Dictionary<string, string>
    {
        { "Boiler Room/Furniture-Low/L4_PowerBox", "Power box" },
        { "Isolation Cell/L4_ConfinementDoor", "Cell latch" },
        { "Boiler Room/Furniture-Low/L4_Boiler", "Boiler" },
        { "Boiler Room/Furniture-Low/L4_ToolCabinet", "proxy:Tool cabinet" },
        { "Common Area/Furniture-Dynamic/L4_ToolDrawer", "proxy:Maintenance drawer" },
        { "Common Area/Furniture-Low/L4_CraftingDesk", "skip" },   // L4_Main's Workbench sits on the Level 1 desk
    };

    static readonly string[] NewPrefabs =
    {
        "L4_ToolDrawer", "L4_ToolCabinet", "L4_CraftingDesk", "L4_Boiler", "L4_PowerBox",
        "L4_ConfinementDoor", "HidingSpot_Wardrobe", "L4_HidingSpot_Wardrobe",
    };

    [MenuItem("L4 Tools/Sync From L4_Base: Report", false, 70)]
    static void Report() => Run(false);

    [MenuItem("L4 Tools/Sync From L4_Base: Apply", false, 71)]
    static void Apply() => Run(true);

    static void Run(bool apply)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var main = SceneManager.GetActiveScene();
        if (main.path != Main) throw new InvalidOperationException("Open L4_Main first.");
        var mainMap = main.GetRootGameObjects().First(g => g.name == "Map").transform;
        var baseScene = EditorSceneManager.OpenScene(Base, OpenSceneMode.Additive);
        var sb = new StringBuilder();
        try
        {
            var baseMap = baseScene.GetRootGameObjects().First(g => g.name == "Map").transform;
            var undo = new List<UnityEngine.Object>();

            foreach (var src in baseMap.GetComponentsInChildren<Tilemap>(true))
            {
                var rel = RelPath(baseMap, src.transform);
                var dstT = mainMap.Find(rel);
                var dst = dstT ? dstT.GetComponent<Tilemap>() : null;
                if (!dst) { sb.AppendLine($"MISSING in Main: {rel}"); continue; }
                src.CompressBounds(); dst.CompressBounds();
                var cells = new HashSet<Vector3Int>();
                foreach (var c in src.cellBounds.allPositionsWithin) if (src.HasTile(c)) cells.Add(c);
                foreach (var c in dst.cellBounds.allPositionsWithin) if (dst.HasTile(c)) cells.Add(c);
                bool deskLayer = rel.StartsWith("Common Area/") && DeskLayers.Contains(src.name);
                var diff = cells.Where(c => !(deskLayer && c.x >= 3 && c.x <= 5 && c.y >= -34 && c.y <= -32))
                                .Where(c => src.GetTile(c) != dst.GetTile(c) ||
                                            src.GetTransformMatrix(c) != dst.GetTransformMatrix(c)).ToList();
                if (diff.Count == 0) continue;
                sb.AppendLine($"{rel}: {diff.Count} cells differ (Base {src.GetUsedTilesCount()} used tile types, Main {dst.GetUsedTilesCount()})" +
                              (diff.Count <= 12 ? "  " + string.Join(" ", diff.Select(c => $"({c.x},{c.y}){(src.HasTile(c) ? "B" : "")}{(dst.HasTile(c) ? "M" : "")}")) : ""));
                if (!apply) continue;
                Undo.RegisterCompleteObjectUndo(dst, "Sync tiles from L4_Base");
                foreach (var c in diff)
                    dst.SetTile(new TileChangeData(c, src.GetTile(c), src.GetColor(c), src.GetTransformMatrix(c)), true);
            }

            foreach (var root in baseMap.GetComponentsInChildren<Transform>(true)
                         .Where(t => NewPrefabs.Contains(t.name) && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)))
            {
                var rel = RelPath(baseMap, root);
                var parentRel = RelPath(baseMap, root.parent);
                var exists = mainMap.Find(rel);
                Rebind.TryGetValue(rel, out var rule);
                sb.AppendLine($"PREFAB {rel} at local {root.localPosition} -> {(exists ? "already in Main" : rule ?? "copy")}");
                if (!apply || exists || rule == "skip") continue;
                var parent = mainMap.Find(parentRel);
                if (!parent) { sb.AppendLine($"  parent {parentRel} missing in Main"); continue; }
                var world = root.position;
                GameObject visual = null;
                bool proxy = rule != null && rule.StartsWith("proxy:");
                string target = rule == null ? null : proxy ? rule.Substring(6) : rule;
                if (target == null || proxy)
                {
                    var asset = PrefabUtility.GetCorrespondingObjectFromSource(root.gameObject);
                    var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
                    var mods = PrefabUtility.GetPropertyModifications(root.gameObject);
                    if (mods != null) PrefabUtility.SetPropertyModifications(copy, mods);
                    copy.name = root.name;
                    copy.transform.localPosition = root.localPosition;
                    copy.transform.localRotation = root.localRotation;
                    copy.transform.localScale = root.localScale;
                    Undo.RegisterCreatedObjectUndo(copy, "Copy prefab from L4_Base");
                    PrefabUtility.RecordPrefabInstancePropertyModifications(copy.transform);
                    world = copy.transform.position;
                    visual = copy;
                }
                if (target == null) continue;
                var point = mainMap.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == target);
                if (!point) { sb.AppendLine($"  {target} not found in Main"); continue; }
                Undo.SetTransformParent(point, parent, "Rebind to L4_Base prop");
                Undo.RecordObject(point, "Rebind to L4_Base prop");
                point.position = proxy ? world : root.position;
                if (!proxy) { point.localRotation = root.localRotation; point.localScale = root.localScale; }
                PrefabUtility.RecordPrefabInstancePropertyModifications(point);
                if (proxy)
                {
                    foreach (var r in point.GetComponentsInChildren<SpriteRenderer>(true)) { Undo.RecordObject(r, "Hide old look"); r.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
                    foreach (var c in point.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger)) { Undo.RecordObject(c, "Remove old collider"); c.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(c); }
                }
                // L4Level needs a clear line from the player's feet to the anchor; the new prop's own
                // collider is not part of the point, so put the anchor just in front of (below) it.
                var lp = point.GetComponent<L4Point>();
                if (proxy && lp && visual)
                {
                    var solid = visual.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).ToArray();
                    if (solid.Length > 0)
                    {
                        Physics2D.SyncTransforms();
                        var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
                        Undo.RecordObject(lp, "Anchor in front of prop");
                        lp.offset = point.InverseTransformPoint(new Vector3(b.center.x, b.min.y - 0.35f, 0));
                        PrefabUtility.RecordPrefabInstancePropertyModifications(lp);
                    }
                }
                sb.AppendLine($"  moved {target} {(proxy ? "(old look hidden) " : "")}to {point.position}" + (lp ? $", anchor {lp.Anchor}" : ""));
            }
            if (apply) EditorSceneManager.MarkSceneDirty(main);
        }
        finally
        {
            EditorSceneManager.CloseScene(baseScene, true);
            SceneManager.SetActiveScene(main);
        }
        File.WriteAllText("Logs/L4SyncReport.txt", sb.ToString());
        Debug.Log($"[L4] Sync from L4_Base {(apply ? "applied" : "report")} -> Logs/L4SyncReport.txt");
    }

    static string RelPath(Transform root, Transform t)
    {
        var parts = new List<string>();
        for (var x = t; x && x != root; x = x.parent) parts.Add(x.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}
