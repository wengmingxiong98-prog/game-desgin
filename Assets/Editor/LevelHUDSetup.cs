using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the shared HUD (pause, game over, settings) to Level 1 and Level 2, and puts the Settings and Game Over
// scenes in the build list so the pause menu and Game Over can load them in a build.
[InitializeOnLoad]
public static class LevelHUDSetup
{
    const string Request = "Temp/LevelHUDSetup.request";
    const string LogPath = "Logs/LevelHUDSetup.txt";
    const string HudPrefab = "Assets/HUD UI/Prefabs/HUD.prefab";
    static LevelHUDSetup() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (!File.Exists(Request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        File.Delete(Request);
        try { Run(); } catch (System.Exception e) { File.WriteAllText(LogPath, "FAIL " + e); Debug.LogException(e); }
    }

    [MenuItem("House Arrest/HUD/Add Shared HUD To Level 1 And Level 2")]
    public static void Run()
    {
        var log = new System.Text.StringBuilder("PASS\n");
        EditorSceneManager.SaveOpenScenes();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HudPrefab);
        if (prefab == null) throw new System.Exception("missing " + HudPrefab);
        Setup("Assets/Scenes/Level1.unity", typeof(L1HUD), "L1 — The Bedroom Breakout", "Escape the bedroom.", prefab, log);
        Setup("Assets/Scenes/L2_House.unity", typeof(L2HUD), "L2 — House Lockdown", "Escape the house.", prefab, log);

        var scenes = EditorBuildSettings.scenes.ToList();
        foreach (var path in new[] { "Assets/MenuUI/Scenes/Settings.unity", "Assets/HUD UI/Scenes/GameOver.unity" })
            if (File.Exists(path) && !scenes.Any(s => s.path == path)) { scenes.Add(new EditorBuildSettingsScene(path, true)); log.AppendLine("build list + " + path); }
        EditorBuildSettings.scenes = scenes.ToArray();
        EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity");
        File.WriteAllText(LogPath, log.ToString());
    }

    static void Setup(string scenePath, System.Type adapter, string name, string objective, GameObject prefab, System.Text.StringBuilder log)
    {
        var scene = EditorSceneManager.OpenScene(scenePath);
        var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Level HUD");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Level HUD");
        var bridge = go.AddComponent<LevelHUDBridge>();
        go.AddComponent(adapter);
        var so = new SerializedObject(bridge);
        so.FindProperty("hudPrefab").objectReferenceValue = prefab;
        so.FindProperty("levelName").stringValue = name;
        so.FindProperty("objective").stringValue = objective;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        log.AppendLine($"{scenePath}: Level HUD added ({adapter.Name})");
    }
}
