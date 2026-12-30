using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Puts the screwdriver drawer back where L4Assembly (Codex) first placed it:
// Laundry Room/Furniture-Dynamic, local (9.5, -23), named "Maintenance drawer". Does not save.
public static class L4ToolDrawerBack
{
    [MenuItem("L4 Tools/Move Tool Drawer Back To Laundry", false, 53)]
    static void Move()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        var drawer = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<L4Point>(true))
            .FirstOrDefault(p => p.name == "Tool drawer" || p.name == "Maintenance drawer")
            ?? throw new InvalidOperationException("Screwdriver drawer not found.");
        var parent = GameObject.Find("Map").transform.Find("Laundry Room/Furniture-Dynamic")
            ?? throw new InvalidOperationException("Laundry Room/Furniture-Dynamic not found.");

        Undo.SetTransformParent(drawer.transform, parent, "Move drawer back");
        Undo.RecordObject(drawer.transform, "Move drawer back");
        drawer.transform.localPosition = new Vector3(9.5f, -23f, 0f);
        Undo.RecordObject(drawer.gameObject, "Rename drawer");
        drawer.gameObject.name = "Maintenance drawer";
        Undo.RecordObject(drawer, "Drawer label");
        drawer.label = "Drawer";
        if (drawer.contents)
        {
            var so = new SerializedObject(drawer.contents);
            var n = so.FindProperty("containerName");
            if (n != null) { n.stringValue = "Drawer"; so.ApplyModifiedProperties(); }
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = drawer.gameObject;
        Debug.Log("[L4] Screwdriver drawer moved back to Laundry Room (9.5, -23). Save L4_Main to keep.");
    }
}
