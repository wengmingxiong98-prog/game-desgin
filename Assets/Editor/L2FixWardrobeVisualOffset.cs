using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// If a wardrobe's "Visual" child was moved instead of the wardrobe itself, move the whole wardrobe by that offset
// and put Visual back, so the interact point, hide point and ground (Y-sort) point follow the picture.
[InitializeOnLoad]
public static class L2FixWardrobeVisualOffset
{
    const string Request = "Temp/L2FixWardrobeVisualOffset.request";
    static L2FixWardrobeVisualOffset() { EditorApplication.update += Poll; EditorApplication.update += PollRevert; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2FixWardrobeVisualOffset.txt", "FAIL " + e); }
    }
    const string Revert = "Temp/L2FixWardrobeVisualOffset.revertAlice.request";
    static void PollRevert()
    {
        if (!File.Exists(Revert) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying) return;
        File.Delete(Revert);
        foreach (var w in Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (w.name != "Interactable_AliceRoom_Wardrobe") continue;
            var visual = w.transform.Find("Visual"); var offset = new Vector3(-1f, 1f, 0f);
            Undo.RecordObject(w.transform, "Restore"); Undo.RecordObject(visual, "Restore");
            w.transform.position -= offset; visual.localPosition = offset;
            PrefabUtility.RecordPrefabInstancePropertyModifications(w.transform); PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        File.WriteAllText("Logs/L2FixWardrobeVisualOffset.txt", "REVERTED Alice wardrobe");
    }
    // Only the living-room wardrobe the user moved by its picture; other wardrobes keep their own layout.
    [MenuItem("House Arrest/L2/Fix Wardrobes Moved By Their Picture")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder();
        foreach (var w in Object.FindObjectsByType<Wardrobe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var visual = w.transform.Find("Visual");
            if (w.name != "HidingSpot_Wardrobe_LivingRoom" || visual == null || visual.localPosition == Vector3.zero) continue;
            var offset = visual.position - w.transform.position;
            Undo.RecordObject(w.transform, "Move wardrobe"); Undo.RecordObject(visual, "Reset visual");
            w.transform.position += offset; visual.localPosition = Vector3.zero;
            PrefabUtility.RecordPrefabInstancePropertyModifications(w.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(visual);
            log.AppendLine($"{w.name}: moved by {offset}");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        File.WriteAllText("Logs/L2FixWardrobeVisualOffset.txt", "PASS\n" + log);
    }
}
