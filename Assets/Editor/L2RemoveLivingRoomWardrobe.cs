using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Removes the living-room hiding wardrobe (HidingSpot_Wardrobe_LivingRoom), then re-runs the living-room dressing.
[InitializeOnLoad]
public static class L2RemoveLivingRoomWardrobe
{
    const string Request = "Temp/L2RemoveLivingRoomWardrobe.request";
    static L2RemoveLivingRoomWardrobe() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2RemoveLivingRoomWardrobe.txt", "FAIL " + e); }
    }
    [MenuItem("House Arrest/L2/Living Room: Remove Wardrobe")]
    public static void Run()
    {
        int n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.name == "HidingSpot_Wardrobe_LivingRoom") { Undo.DestroyObjectImmediate(t.gameObject); n++; }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L2RemoveLivingRoomWardrobe.txt", "PASS removed " + n);
    }
}
