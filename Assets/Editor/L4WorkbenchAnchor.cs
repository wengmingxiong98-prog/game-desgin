using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// L4Level only offers a point when a line from the player's feet to the point's anchor hits no
// solid collider. The workbench anchor sat in the middle of the desk, inside the desk's collision
// tiles, so the line was always blocked. Move the anchor to the front of the desk, by the chair.
public static class L4WorkbenchAnchor
{
    [MenuItem("L4 Tools/Put Workbench Anchor In Front Of Desk", false, 62)]
    static void Fix()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        var bench = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Point>(true))
            .First(p => p.name == "Workbench");
        // Desk rows are y -33..-31 in world space; the anchor goes just below its front edge.
        var world = new Vector3(bench.transform.position.x, -33.45f, 0f);
        Undo.RecordObject(bench, "Workbench anchor");
        bench.offset = bench.transform.InverseTransformPoint(world);
        bench.reach = Mathf.Max(bench.reach, 2.2f);
        PrefabUtility.RecordPrefabInstancePropertyModifications(bench);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[L4] Workbench anchor now {bench.Anchor} (offset {bench.offset}). Scene saved.");
    }
}
