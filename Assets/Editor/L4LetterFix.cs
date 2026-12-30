using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = L4Point.Kind;

// One-off fix for an already assembled L4_Main (L4Assembly refuses to rebuild it).
// Plan: letter 1 belongs to the common-area coat closet only; the screwdriver drawer sits in the common area.
public static class L4LetterFix
{
    const string Main = "Assets/Scenes/L4_Main.unity";
    static readonly Vector3 DrawerLocal = new Vector3(-2.4f, -29.6f, 0f);

    [MenuItem("L4 Tools/Fix Letter 1 (Plan)", false, 40)]
    static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != Main)
        {
            if (scene.isDirty) throw new InvalidOperationException("Save the open scene first.");
            scene = EditorSceneManager.OpenScene(Main);
        }

        var points = UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var closet = points.Single(p => p.name == "Coat closet");
        Undo.RecordObject(closet, "Letter 1 closet");
        closet.letter = 0;
        PrefabUtility.RecordPrefabInstancePropertyModifications(closet);

        var drawer = points.SingleOrDefault(p => p.name == "Maintenance drawer" || p.name == "Tool drawer")
            ?? throw new InvalidOperationException("Screwdriver drawer not found.");
        var parent = GameObject.Find("Map").transform.Find("Common Area/Furniture-Dynamic")
            ?? throw new InvalidOperationException("Common Area/Furniture-Dynamic not found.");
        Undo.SetTransformParent(drawer.transform, parent, "Move drawer");
        Undo.RecordObject(drawer.transform, "Move drawer");
        drawer.transform.localPosition = DrawerLocal;
        Undo.RecordObject(drawer.gameObject, "Rename drawer");
        drawer.gameObject.name = "Tool drawer";
        Undo.RecordObject(drawer, "Drawer label");
        drawer.label = "Tool drawer";
        if (drawer.contents)
        {
            var so = new SerializedObject(drawer.contents);
            var n = so.FindProperty("containerName");
            if (n != null) { n.stringValue = "Tool drawer"; so.ApplyModifiedProperties(); }
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer.transform);
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(drawer);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = drawer.gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log("[L4] Letter 1 now only from Coat closet; screwdriver drawer moved to Common Area at " + DrawerLocal);
    }

    // Letter 1 becomes a pick-up item stored in the coat closet next to the two hangers.
    [MenuItem("L4 Tools/Put Letter 1 In Coat Closet", false, 41)]
    static void PutLetter()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play mode first.");
        var scene = SceneManager.GetActiveScene();
        if (scene.path != Main)
        {
            if (scene.isDirty) throw new InvalidOperationException("Save the open scene first.");
            scene = EditorSceneManager.OpenScene(Main);
        }
        var closet = UnityEngine.Object.FindObjectsByType<L4Point>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Single(p => p.name == "Coat closet");
        var so = new SerializedObject(closet.contents);
        var slots = so.FindProperty("slots");
        int at = -1;
        for (int i = 0; i < slots.arraySize; i++)
            if (slots.GetArrayElementAtIndex(i).intValue == (int)SearchItemType.Letter1) at = i;
        if (at < 0)
            for (int i = 0; i < slots.arraySize && at < 0; i++)
                if (slots.GetArrayElementAtIndex(i).intValue == 0) at = i;
        if (at < 0) throw new InvalidOperationException("Coat closet has no empty slot.");
        slots.GetArrayElementAtIndex(at).intValue = (int)SearchItemType.Letter1;
        so.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(closet.contents);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[L4] Old Letter placed in Coat closet slot " + (at + 1));
    }
}
