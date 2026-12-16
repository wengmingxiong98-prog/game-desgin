using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Level 2 player keeps the prefab's own size: drop the x/y scale override added by the post-merge fix.
[InitializeOnLoad]
public static class L2RevertPlayerScale
{
    const string Request = "Temp/L2RevertPlayerScale.request";
    static L2RevertPlayerScale() { EditorApplication.update += () => {
        if (!File.Exists(Request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlaying) return;
        File.Delete(Request);
        var t = GameObject.Find("L2_Player_Alex").transform;
        var so = new SerializedObject(t);
        foreach (var path in new[] { "m_LocalScale.x", "m_LocalScale.y" })
        {
            var prop = so.FindProperty(path);
            if (prop != null && prop.prefabOverride) PrefabUtility.RevertPropertyOverride(prop, InteractionMode.UserAction);
        }
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Logs/L2RevertPlayerScale.txt", "PASS player scale " + t.localScale);
    }; }
}
