using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Raise the study window picture (window + curtains, sill, sill shadow) and the StudyWindow route point's bar art
// by the same amount. The route point's own position / trigger (where the player stands and presses E) is unchanged,
// so the escape interaction keeps working from the floor under the window.
[InitializeOnLoad]
public static class L2RaiseStudyWindow
{
    const string Request = "Temp/L2RaiseStudyWindow.request";
    const float Up = 0.5f;
    static L2RaiseStudyWindow() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText("Logs/L2RaiseStudyWindow.txt", "FAIL " + e); }
    }
    [MenuItem("House Arrest/L2/Study Window: Raise Picture 0.5")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        var dressing = GameObject.Find("1F").transform.Find("StudyRoom/Study Dressing");
        foreach (var n in new[] { "Glazed window and curtains", "Window sill top", "Window sill shadow" })
        {
            var t = dressing.Find(n);
            if (t == null) { log.AppendLine("missing " + n); continue; }
            Undo.RecordObject(t, "Raise window"); t.position += Vector3.up * Up; log.AppendLine($"{n} -> {t.localPosition}");
        }
        foreach (var p in Object.FindObjectsByType<L2RoutePoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (p.Kind != L2RoutePoint.Action.StudyWindow) continue;
            var v = p.transform.Find("Visual");
            if (v == null) { log.AppendLine("StudyWindow has no Visual"); continue; }
            Undo.RecordObject(v, "Raise window bars"); v.position += Vector3.up * Up;
            PrefabUtility.RecordPrefabInstancePropertyModifications(v);
            log.AppendLine($"StudyWindow bars -> {v.localPosition}; interaction point unchanged at {p.transform.position}");
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        File.WriteAllText("Logs/L2RaiseStudyWindow.txt", log.ToString());
    }
}
