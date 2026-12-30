using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
static class L4FrameLaundry
{
    [MenuItem("L4 Tools/Diag: Frame Laundry Lockers")]
    static void Frame()
    {
        var v = SceneView.lastActiveSceneView; if (!v) return;
        v.LookAt(new Vector3(14f, -20f, 0), v.rotation, 6.5f);
        var l = GameObject.Find("Map/Laundry Room/Furniture-Dynamic/Uniform locker");
        if (l) Selection.activeGameObject = l;
    }

    // The ironing-board spot overlaps the map's painted lockers; use the free stretch of the east wall.
    [MenuItem("L4 Tools/Move Uniform Locker To East Wall Gap")]
    static void Move()
    {
        var l = GameObject.Find("Map/Laundry Room/Furniture-Dynamic/Uniform locker");
        if (!l) { Debug.LogError("[L4] Uniform locker not found"); return; }
        Undo.RecordObject(l.transform, "Move uniform locker");
        l.transform.localPosition = new Vector3(17.3f, -19.0f, 0);
        l.transform.localScale = new Vector3(1.8f, 1.8f, 1); // same scale the map group gave the other prop-artist pieces
        PrefabUtility.RecordPrefabInstancePropertyModifications(l.transform);
        var p = l.GetComponent<L4Point>();
        Physics2D.SyncTransforms();
        var solid = l.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger).ToArray();
        if (p && solid.Length > 0)
        {
            var b = solid[0].bounds; foreach (var c in solid) b.Encapsulate(c.bounds);
            Undo.RecordObject(p, "Anchor");
            // Painted lockers sit right below it, so the player reaches it from the open floor to the west.
            p.offset = l.transform.InverseTransformPoint(new Vector3(b.min.x - 0.4f, b.center.y, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(p);
        }
        var d = l.GetComponent<L4DepthSort>();
        var sg = l.GetComponent<UnityEngine.Rendering.SortingGroup>();
        if (sg) { Undo.RecordObject(sg, "Sort"); sg.sortingOrder = Mathf.RoundToInt(-l.transform.position.y * 100) * 2 + 1; PrefabUtility.RecordPrefabInstancePropertyModifications(sg); }
        EditorSceneManager.SaveScene(l.scene);
        Debug.Log($"[L4] Uniform locker at {l.transform.position}, anchor {(p ? p.Anchor : Vector2.zero)}. Saved.");
    }
}
