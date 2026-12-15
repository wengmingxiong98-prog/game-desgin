using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Garage: remove the green service mats Codex laid over the floor, so the original stone floor shows again.
public static class L2GarageStoneFloor
{
    [MenuItem("House Arrest/L2/Garage: Remove Green Mats (Stone Floor)")]
    public static void Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var dressing = GameObject.Find("1F").transform.Find("Garage/Screenshot Garage Dressing");
        if (dressing == null) { Debug.LogError("Garage dressing not found"); return; }
        var mats = dressing.Cast<Transform>().Where(t => t.name.EndsWith("Service Mat") || t.name.EndsWith("Service Mats")).ToList();
        foreach (var m in mats) Undo.DestroyObjectImmediate(m.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Garage: removed {mats.Count} green mat tilemap(s)");
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/L2GarageStoneFloor.txt")), $"removed {mats.Count}\n");
    }

    // The red tyre changer at the right side of the garage (looks like a forklift): removed by request.
    [MenuItem("House Arrest/L2/Garage: Remove Red Tyre Changer")]
    public static void RemoveTyreChanger()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        var t = GameObject.Find("1F").transform.Find("Garage/Screenshot Garage Dressing/Tyre_Changer");
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/L2GarageStoneFloor.txt")), t != null ? "tyre changer removed\n" : "tyre changer not found\n");
    }
    // Keep only the black car: strip the red lift art and its colliders from the car prefab (scene instance follows).
    [MenuItem("House Arrest/L2/Garage: Remove Lift (Keep Car)")]
    public static void RemoveLift()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || scene.name != "L2_House") { Debug.LogError("Open L2_House (not playing)."); return; }
        const string prefabPath = "Assets/Prefabs/L2Routes/ReferenceCarOnLift.prefab";
        var names = new[] { "Foreground Lift", "Upper Lift Beam", "Lower Lift Base", "Lift Post Base" };
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        var doomed = root.GetComponentsInChildren<Transform>(true).Where(t => names.Contains(t.name)).ToList();
        foreach (var t in doomed) Object.DestroyImmediate(t.gameObject);
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        // also remove any scene-only leftovers with those names
        var st = GameObject.Find("1F").transform.Find("Garage/Screenshot Garage Dressing/BlackCar_On_Lift");
        int extra = 0;
        if (st != null) foreach (var t in st.GetComponentsInChildren<Transform>(true).Where(t => names.Contains(t.name)).ToList())
            { if (!PrefabUtility.IsPartOfPrefabInstance(t.gameObject) || PrefabUtility.IsAddedGameObjectOverride(t.gameObject)) { Undo.DestroyObjectImmediate(t.gameObject); extra++; } }
        AssetDatabase.ImportAsset("Assets/Art/L2/UserProvided/GarageReference/BlackCar_Body.png", ImportAssetOptions.ForceUpdate);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        int left = st == null ? -1 : st.GetComponentsInChildren<Transform>(true).Count(t => names.Contains(t.name));
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "../Logs/L2GarageStoneFloor.txt")), $"lift removed from prefab: {doomed.Count}; scene extras {extra}; remaining lift parts in scene {left}\n");
    }
}
