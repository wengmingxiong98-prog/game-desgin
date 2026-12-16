using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Removes the garden props cut from the user's garden picture (user found them poor): the scene's
// "Garden Dressing" under 1F/yard and the GardenReference art folder.
[InitializeOnLoad]
public static class L2RemoveGardenDressing
{
    const string Request = "Temp/L2RemoveGardenDressing.request";
    static L2RemoveGardenDressing() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return; }
        File.Delete(Request);
        try
        {
            var yard = GameObject.Find("1F").transform.Find("yard");
            var g = yard.Find("Garden Dressing");
            if (g != null) Undo.DestroyObjectImmediate(g.gameObject);
            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            bool deleted = AssetDatabase.DeleteAsset("Assets/Art/L2/UserProvided/GardenReference");
            File.WriteAllText("Logs/L2RemoveGardenDressing.txt", $"PASS removedObject={g != null} deletedFolder={deleted}");
        }
        catch (System.Exception e) { File.WriteAllText("Logs/L2RemoveGardenDressing.txt", "FAIL " + e); }
    }
}
