using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Laundry: the guard uniform goes into the prop artist's L4_UniformLocker; the map group's
// wardrobe it was borrowed from goes back to being a hiding wardrobe.
public static class L4UniformLockerSwap
{
    const string LockerPrefab = "Assets/Prefabs/L4/Props/L4_UniformLocker.prefab";
    static readonly Vector3 LockerLocal = new Vector3(16, -21, 0); // the old locker spot beside the ironing board

    [MenuItem("L4 Tools/Use L4_UniformLocker In Laundry")]
    static void Run()
    {
        var room = GameObject.Find("Map/Laundry Room")?.transform;
        var parent = room ? room.Find("Furniture-Dynamic") : null;
        if (!parent) { Debug.LogError("[L4] Laundry Room/Furniture-Dynamic not found"); return; }
        var wardrobe = room.GetComponentsInChildren<L4Point>(true).FirstOrDefault(p => p.name == "Uniform locker");
        if (!wardrobe) { Debug.LogError("[L4] Uniform locker point not found"); return; }
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(LockerPrefab);
        if (!asset) { Debug.LogError("[L4] Missing " + LockerPrefab); return; }

        var locker = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        Undo.RegisterCreatedObjectUndo(locker, "Add uniform locker");
        locker.name = "Uniform locker";
        locker.transform.localPosition = LockerLocal;
        PrefabUtility.RecordPrefabInstancePropertyModifications(locker.transform);

        var srcBox = wardrobe.GetComponent<SearchContainer>();
        var box = Undo.AddComponent<SearchContainer>(locker);
        EditorUtility.CopySerialized(srcBox, box);
        box.enabled = false;
        var point = Undo.AddComponent<L4Point>(locker);
        EditorUtility.CopySerialized(wardrobe, point);
        point.contents = box;
        point.used = false;
        if (!locker.GetComponent<L4DepthSort>()) Undo.AddComponent<L4DepthSort>(locker);

        Physics2D.SyncTransforms();
        var solid = locker.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).ToArray();
        if (solid.Length > 0)
        {
            var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
            point.offset = locker.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y - 0.35f, 0));
        }
        var props = locker.GetComponent<L4PropController>();
        if (props) props.TrySetState(L4PropState.Locked);
        PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        PrefabUtility.RecordPrefabInstancePropertyModifications(box);

        // Give the wardrobe back to the map group: drop what was added, restore the hiding script.
        var go = wardrobe.gameObject;
        Undo.RegisterFullObjectHierarchyUndo(go, "Restore hiding wardrobe");
        Undo.DestroyObjectImmediate(wardrobe);
        if (PrefabUtility.IsAddedComponentOverride(srcBox)) Undo.DestroyObjectImmediate(srcBox);
        else PrefabUtility.RevertObjectOverride(srcBox, InteractionMode.UserAction);
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!mb || mb is L4DepthSort) continue;
            // Its own E search would fight L4Level's E; hiding (F) and the prompt come back.
            bool on = !(mb is L1SearchableCabinet) && !(mb is SearchContainer);
            if (mb.enabled != on) { mb.enabled = on; PrefabUtility.RecordPrefabInstancePropertyModifications(mb); }
        }
        go.name = "L4_HidingSpot_Wardrobe";
        PrefabUtility.RecordPrefabInstancePropertyModifications(go);

        EditorSceneManager.MarkSceneDirty(locker.scene);
        EditorSceneManager.SaveScene(locker.scene);
        Debug.Log($"[L4] Uniform locker now L4_UniformLocker at {locker.transform.position}, anchor {point.Anchor}; wardrobe restored for hiding. Scene saved.");
    }
}
