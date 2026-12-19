#if UNITY_EDITOR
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

namespace HouseArrest.L3.Editor
{
    /// <summary>Reads the saved L2 and L3 scenes without replacing the editor's working scene.</summary>
    public static class L3_MapAudit
    {
        private const string L2Scene = "Assets/Scenes/L2_House.unity";
        private const string L3Scene = "Assets/Scenes/L3_Countermeasures.unity";
        private static readonly string[] MapRoots = { "1F", "GF", "ZStairs" };

        [MenuItem("HouseArrest/L3/Audit Map, Rooms and Interactions", priority = 20)]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("Exit Play Mode before auditing the saved L2 and L3 scenes.");
                return;
            }

            Scene l2 = default;
            Scene l3 = default;
            try
            {
                l2 = EditorSceneManager.OpenPreviewScene(L2Scene);
                l3 = EditorSceneManager.OpenPreviewScene(L3Scene);
                var report = new StringBuilder();
                report.AppendLine($"# L3 map audit {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                report.AppendLine($"Compared saved scenes {l2.path} and {l3.path}");
                report.AppendLine("Static inventory and parity checks. Walkability and E-key behaviour require a Play Mode pass.");
                CompareMap(l2, l3, report);
                InspectAreas(l3, report);

                string logFolder = Path.Combine(Application.dataPath, "..", "Logs");
                Directory.CreateDirectory(logFolder);
                string reportPath = Path.Combine(logFolder, "L3_MapAudit.txt");
                File.WriteAllText(reportPath, report.ToString(), Encoding.UTF8);
                Debug.Log($"L3 map audit written to {Path.GetFullPath(reportPath)}");
            }
            finally
            {
                if (l3.IsValid()) EditorSceneManager.ClosePreviewScene(l3);
                if (l2.IsValid()) EditorSceneManager.ClosePreviewScene(l2);
            }
        }

        private static void CompareMap(Scene l2, Scene l3, StringBuilder report)
        {
            report.AppendLine("\n## Shared map parity");
            foreach (string rootName in MapRoots)
            {
                Transform source = FindRoot(l2, rootName);
                Transform target = FindRoot(l3, rootName);
                if (source == null || target == null)
                {
                    report.AppendLine($"[REVIEW] {rootName}: absent in one of the scenes");
                    continue;
                }

                report.AppendLine($"\n### {rootName}");
                var original = InheritedTilemaps(source);
                var current = InheritedTilemaps(target);
                int identical = 0;
                foreach (var item in original)
                {
                    if (!current.TryGetValue(item.Key, out var other))
                    {
                        report.AppendLine($"[REVIEW] Missing tilemap {item.Key}");
                        continue;
                    }

                    int changed = CountCellDifferences(item.Value, other);
                    bool moved = item.Value.transform.localToWorldMatrix != other.transform.localToWorldMatrix;
                    if (changed == 0 && !moved) identical++;
                    else report.AppendLine($"[REVIEW] {item.Key}: {changed} changed cells, transform changed={moved}");

                    if (item.Value.GetComponent<TilemapCollider2D>() != null &&
                        other.GetComponent<TilemapCollider2D>() == null)
                        report.AppendLine($"[REVIEW] Missing tile collider {item.Key}");
                }

                foreach (var item in current)
                    if (!original.ContainsKey(item.Key)) report.AppendLine($"L3-only tilemap {item.Key}");
                report.AppendLine($"Identical inherited tilemaps {identical}/{original.Count}");
                CompareProps(source, target, report);
            }
        }

        private static Dictionary<string, Tilemap> InheritedTilemaps(Transform root)
        {
            return root.GetComponentsInChildren<Tilemap>(true)
                .Where(item => !InLevelContent(item.transform))
                .ToDictionary(item => HierarchyPath(item.transform), item => item);
        }

        private static bool InLevelContent(Transform transform)
        {
            for (Transform current = transform; current != null; current = current.parent)
                if (current.name is "L2_Content" or "L3_Rooms" or "Dad Public Patrol") return true;
            return false;
        }

        private static void CompareProps(Transform source, Transform target, StringBuilder report)
        {
            var originals = source.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(item => item.sprite != null && !InLevelContent(item.transform));
            var current = target.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(item => item.sprite != null && !InLevelContent(item.transform))
                .ToDictionary(item => HierarchyPath(item.transform, matchDoorNames: true), item => item);
            int total = 0;
            int identical = 0;
            foreach (var prop in originals)
            {
                if (prop.GetComponentInParent<L2RoutePoint>(true)?.Kind == L2RoutePoint.Action.Snack)
                {
                    report.AppendLine($"L2-only snack {HierarchyPath(prop.transform)}");
                    continue;
                }
                total++;
                string path = HierarchyPath(prop.transform, matchDoorNames: true);
                if (!current.TryGetValue(path, out var other))
                {
                    report.AppendLine($"[REVIEW] Missing inherited sprite {path}");
                    continue;
                }

                bool samePlacement = prop.transform.localToWorldMatrix == other.transform.localToWorldMatrix;
                bool sameSprite = prop.sprite == other.sprite;
                bool sameSorting = prop.sortingLayerID == other.sortingLayerID && prop.sortingOrder == other.sortingOrder;
                if (samePlacement && sameSprite && sameSorting) identical++;
                else report.AppendLine($"[REVIEW] {path}: placement={samePlacement}, sprite={sameSprite}, sorting={sameSorting}");
            }
            report.AppendLine($"Identical inherited sprite placements/art/order {identical}/{total}");
        }

        private static int CountCellDifferences(Tilemap first, Tilemap second)
        {
            BoundsInt a = first.cellBounds;
            BoundsInt b = second.cellBounds;
            var min = Vector3Int.Min(a.min, b.min);
            var max = Vector3Int.Max(a.max, b.max);
            int changed = 0;
            foreach (var cell in new BoundsInt(min, max - min).allPositionsWithin)
            {
                var tile = first.GetTile(cell);
                if (tile != second.GetTile(cell) || (tile != null &&
                    (first.GetColliderType(cell) != second.GetColliderType(cell) ||
                     first.GetTransformMatrix(cell) != second.GetTransformMatrix(cell))))
                    changed++;
            }
            return changed;
        }

        private static void InspectAreas(Scene scene, StringBuilder report)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            var sorting = roots.SelectMany(root => root.GetComponentsInChildren<RoomSlotSortingManager>(true)).FirstOrDefault();
            var solids = roots.SelectMany(root => root.GetComponentsInChildren<Collider2D>(true))
                .Where(collider => collider.enabled && collider.gameObject.activeInHierarchy && !collider.isTrigger).ToArray();
            var props = roots.SelectMany(root => root.GetComponentsInChildren<SpriteRenderer>(true))
                .Where(renderer => renderer.enabled && renderer.gameObject.activeInHierarchy).ToArray();
            var interactions = roots.SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true))
                .Where(component => component != null && component.isActiveAndEnabled && IsInteraction(component)).ToArray();
            var sparkles = roots.SelectMany(root => root.GetComponentsInChildren<InteractablePromptEffect>(true))
                .Where(effect => effect.isActiveAndEnabled).ToArray();
            var assignedInteractions = new HashSet<MonoBehaviour>();
            var assignedSparkles = new HashSet<InteractablePromptEffect>();

            report.AppendLine("\n## Area inventory");
            if (sorting == null) report.AppendLine("[REVIEW] Missing room sorting zones");
            else foreach (var room in sorting.Rooms)
            {
                Collider2D[] zones = room.zones.Where(zone => zone != null).ToArray();
                bool InArea(Transform candidate, Vector3 anchor)
                {
                    return zones.Any(zone =>
                        FloorOf(candidate) == FloorOf(zone.transform) && zone.OverlapPoint(anchor));
                }

                report.AppendLine($"\n### {room.roomName}");
                foreach (var zone in zones)
                    report.AppendLine($"Zone {HierarchyPath(zone.transform)} at {zone.bounds.center} size={zone.bounds.size}");
                var roomSolids = solids.Where(collider => collider is not TilemapCollider2D &&
                    collider is not CompositeCollider2D && InArea(collider.transform, collider.bounds.center)).ToArray();
                var roomProps = props.Where(prop => InArea(prop.transform, prop.bounds.center)).ToArray();
                report.AppendLine($"Local solids {roomSolids.Length}, visible sprites {roomProps.Length}");
                foreach (var solid in roomSolids)
                    report.AppendLine($"Solid {HierarchyPath(solid.transform)} at {solid.bounds.center}, size={solid.bounds.size}");
                foreach (var prop in roomProps)
                    report.AppendLine($"Prop {HierarchyPath(prop.transform)} at {prop.bounds.center}");
                foreach (string floor in zones.Select(zone => FloorOf(zone.transform)).Distinct())
                {
                    var air = FindRoot(scene, floor)?.Find("AirWall")?.GetComponent<Tilemap>();
                    if (air == null) continue;
                    int cells = 0;
                    foreach (var cell in air.cellBounds.allPositionsWithin)
                        if (air.HasTile(cell) && InArea(air.transform, air.GetCellCenterWorld(cell))) cells++;
                    report.AppendLine($"{floor} air-wall cells inside zone {cells}");
                }

                foreach (var item in interactions.Where(item => InArea(item.transform, item.transform.position)))
                {
                    assignedInteractions.Add(item);
                    DescribeInteraction(item, report);
                }
                foreach (var effect in sparkles.Where(effect => InArea(effect.transform, effect.WorldRangePosition)))
                {
                    assignedSparkles.Add(effect);
                    DescribeSparkle(effect, props, report);
                }
            }

            report.AppendLine("\n### Remaining areas and stairs");
            var stairs = FindRoot(scene, "ZStairs");
            if (stairs == null) report.AppendLine("[REVIEW] Missing Z-shaped stairs");
            else foreach (var collider in stairs.GetComponentsInChildren<Collider2D>(true))
                report.AppendLine($"{(collider.isTrigger ? "Stair trigger" : "Stair boundary")} {HierarchyPath(collider.transform)} at {collider.bounds.center} size={collider.bounds.size}");
            foreach (var item in interactions.Where(item => !assignedInteractions.Contains(item)))
                DescribeInteraction(item, report);
            foreach (var effect in sparkles.Where(effect => !assignedSparkles.Contains(effect)))
                DescribeSparkle(effect, props, report);
            report.AppendLine($"\nInspected {interactions.Length} active interactions and {sparkles.Length} active sparkles.");
        }

        private static bool IsInteraction(MonoBehaviour component)
            => component is IL3_Interactable or SearchContainer or DoorController or L3_FloorTrigger;

        private static void DescribeInteraction(MonoBehaviour item, StringBuilder report)
        {
            int colliders = item.GetComponentsInChildren<Collider2D>(true).Count(collider => collider.enabled);
            report.AppendLine($"Interaction {HierarchyPath(item.transform)} ({item.GetType().Name}) at {item.transform.position}, colliders={colliders}");
            if (item is IL3_Interactable && colliders == 0)
                report.AppendLine("[REVIEW] L3 interaction has no enabled collider");
        }

        private static void DescribeSparkle(InteractablePromptEffect effect, SpriteRenderer[] props, StringBuilder report)
        {
            bool hasTarget = effect.GetComponentsInParent<MonoBehaviour>(true)
                .Any(component => component != null && component.isActiveAndEnabled && IsInteraction(component));
            Vector3 focus = effect.WorldFocusPosition;
            var closest = props.Where(prop => FloorOf(prop.transform) == FloorOf(effect.transform))
                .OrderBy(prop => DistanceToBounds(focus, prop.bounds)).FirstOrDefault();
            string art = closest == null ? "none" : $"{closest.name} ({DistanceToBounds(focus, closest.bounds):0.##}u)";
            report.AppendLine($"Sparkle {HierarchyPath(effect.transform)} at {focus}, range anchor={effect.WorldRangePosition}, radius={effect.DetectRange:0.##}, closest sprite={art}");
            if (!hasTarget) report.AppendLine("[REVIEW] Sparkle has no active interaction on its hierarchy");
        }

        private static float DistanceToBounds(Vector3 point, Bounds bounds)
        {
            point.z = bounds.center.z;
            return Mathf.Sqrt(bounds.SqrDistance(point));
        }

        private static string FloorOf(Transform transform)
        {
            string root = transform.root.name;
            if (root.Contains("UPSTAIRS")) return "1F";
            if (root.Contains("DOWNSTAIRS")) return "GF";
            return root;
        }

        private static Transform FindRoot(Scene scene, string name)
            => scene.GetRootGameObjects().FirstOrDefault(root => root.name == name)?.transform;

        private static string HierarchyPath(Transform transform, bool matchDoorNames = false)
        {
            Transform parent = transform.parent;
            if (parent == null) return transform.name;
            string segment = transform.name;
            if (matchDoorNames && transform.GetComponent<DoorController>() != null)
            {
                // The same door prefab can carry a level-specific lock label in its scene name.
                int suffix = segment.IndexOf(" (", StringComparison.Ordinal);
                if (suffix >= 0) segment = segment.Substring(0, suffix);
            }
            int occurrences = 0;
            foreach (Transform sibling in parent)
            {
                if (sibling == transform) break;
                if (sibling.name == transform.name) occurrences++;
            }
            if (occurrences != 0) segment += $"[{occurrences + 1}]";
            return $"{HierarchyPath(parent, matchDoorNames)}/{segment}";
        }
    }
}
#endif
