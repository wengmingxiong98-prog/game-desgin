using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The two "Bedside safe" containers (Bed + Safe Box) were toolboxes on the dorm rugs.
// This moves each one onto the nightstand between the two beds of its dorm and hides the
// toolbox look, so the nightstand painted by the map group is what the player opens.
// Does not save L4_Main.
public static class L4BedsideSafes
{
    [MenuItem("L4 Tools/Move Bedside Safes To Nightstands", false, 52)]
    static void Move()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        var safes = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Point>(true))
            .Where(p => p.kind == L4Point.Kind.Safe).ToArray();
        if (safes.Length == 0) throw new InvalidOperationException("No bedside safes found.");

        foreach (var safe in safes)
        {
            // Nightstand cells: x -4..-3 (boys) and 3..4 (girls), rows -18..-17. Its front edge is y = -18.
            float x = safe.transform.position.x < 0 ? -3f : 4f;   // centre of the 2-cell nightstand
            var target = new Vector3(x, -18.25f, safe.transform.position.z);

            Undo.RecordObject(safe.transform, "Move bedside safe");
            safe.transform.position = target;
            PrefabUtility.RecordPrefabInstancePropertyModifications(safe.transform);

            foreach (var sr in safe.GetComponentsInChildren<SpriteRenderer>(true))
            {
                Undo.RecordObject(sr, "Hide toolbox");
                sr.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(sr);
            }
            foreach (var col in safe.GetComponentsInChildren<Collider2D>(true).Where(c => !c.isTrigger))
            {
                Undo.RecordObject(col, "Remove toolbox collider");
                col.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(col);
            }
            Debug.Log($"[L4] {safe.name} in {safe.transform.parent.parent.name} moved onto the nightstand at {target}.");
        }
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.objects = safes.Select(s => (UnityEngine.Object)s.gameObject).ToArray();
    }
}
