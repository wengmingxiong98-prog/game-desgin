using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Common Area: the coat closet's job (hangers + Letter 1) moves onto the map group's
// wardrobe in the top-right corner; the old left-wall closet is removed.
public static class L4MoveCoatCloset
{
    [MenuItem("L4 Tools/Move Coat Closet To Top-Right Wardrobe")]
    static void Run() => Move("Common Area", "Coat closet", "HidingSpot_Wardrobe");

    // Laundry: the guard uniform moves from the old locker beside the ironing board to the map group's wardrobe above it.
    [MenuItem("L4 Tools/Move Uniform Locker To Upper Laundry Wardrobe")]
    static void Laundry() => Move("Laundry Room", "Uniform locker", "L4_HidingSpot_Wardrobe");

    static void Move(string room, string pointName, string targetName)
    {
        var area = GameObject.Find("Map/" + room)?.transform;
        if (!area) { Debug.LogError("[L4] Map/" + room + " not found"); return; }
        var all = area.GetComponentsInChildren<Transform>(true);
        var oldCloset = all.FirstOrDefault(t => t.name == pointName && t.GetComponent<L4Point>());
        var target = all.FirstOrDefault(t => t.name == targetName);
        if (!oldCloset || !target) { Debug.LogError($"[L4] closet {oldCloset} / wardrobe {target} missing"); return; }

        var go = target.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(go, "Move coat closet");

        // L4Level owns E/F. The wardrobe's own hide/search scripts would fight it, so switch them off.
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
            if (mb && !(mb is L4DepthSort) && !(mb is L4Point) && !(mb is SearchContainer) && mb.enabled)
            {
                mb.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
            }

        var srcBox = oldCloset.GetComponent<SearchContainer>();
        var box = go.GetComponent<SearchContainer>() ?? Undo.AddComponent<SearchContainer>(go);
        EditorUtility.CopySerialized(srcBox, box);
        box.enabled = false;

        var srcPoint = oldCloset.GetComponent<L4Point>();
        var point = go.GetComponent<L4Point>() ?? Undo.AddComponent<L4Point>(go);
        EditorUtility.CopySerialized(srcPoint, point);
        point.contents = srcPoint.contents == srcBox ? box : srcPoint.contents;

        // Anchor just in front of (below) the wardrobe's solid collider, so the feet linecast is clear.
        Physics2D.SyncTransforms();
        var solid = go.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger && c.enabled).ToArray();
        if (solid.Length > 0)
        {
            var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
            point.offset = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y - 0.35f, 0));
        }
        if (!go.GetComponent<L4DepthSort>()) Undo.AddComponent<L4DepthSort>(go);

        Undo.RecordObject(go, "Rename");
        go.name = pointName;
        PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        PrefabUtility.RecordPrefabInstancePropertyModifications(box);

        var oldPos = oldCloset.position;
        Undo.DestroyObjectImmediate(oldCloset.gameObject);
        EditorSceneManager.MarkSceneDirty(go.scene);
        EditorSceneManager.SaveScene(go.scene);
        Debug.Log($"[L4] {pointName} moved from {oldPos} to {go.transform.position}, anchor {point.Anchor}, letter {point.letter}, contents {box.name}. Old closet deleted, scene saved.");
    }
}
