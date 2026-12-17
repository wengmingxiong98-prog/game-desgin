using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

// Request files: Temp/L2Smoke.level1.request / Temp/L2Smoke.menu.request -> open the scene and enter Play.
[InitializeOnLoad]
public static class L2SmokeTestRunner
{
    static L2SmokeTestRunner() { EditorApplication.update += Poll; }
    static void Poll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        if (File.Exists("Temp/L2Smoke.mainmenu.request")) { File.Delete("Temp/L2Smoke.mainmenu.request"); EditorSceneManager.SaveOpenScenes(); EditorSceneManager.OpenScene("Assets/MenuUI/Scenes/MainMenu.unity"); return; }
        if (File.Exists("Temp/L2Smoke.open.request")) { File.Delete("Temp/L2Smoke.open.request"); EditorSceneManager.OpenScene("Assets/Scenes/L2_House.unity"); return; }
        foreach (var (phase, scene) in new[] { ("level1", "Assets/Scenes/Level1.unity"), ("menu", "Assets/MenuUI/Scenes/LevelSelection.unity"), ("l1hud", "Assets/Scenes/Level1.unity"), ("l2hud", "Assets/Scenes/L2_House.unity"), ("l2win", "Assets/Scenes/L2_House.unity") })
        {
            string req = $"Temp/L2Smoke.{phase}.request";
            if (!File.Exists(req)) continue;
            File.Delete(req);
            EditorSceneManager.SaveOpenScenes();
            EditorSceneManager.OpenScene(scene);
            EditorPrefs.SetString(L2SmokeTest.PrefKey, phase);
            EditorApplication.isPlaying = true;
            return;
        }
    }
}
